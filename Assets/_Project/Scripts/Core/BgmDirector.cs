using SoulShift.Bosses;
using SoulShift.Integration;
using UnityEngine;

namespace SoulShift.Core
{
    // The first four values match the existing Inspector clip slots.
    public enum BgmStage { Forest, Intensified1, Intensified2, FinalBoss, Title, BossArrival, Story }

    [DisallowMultipleComponent]
    public sealed class BgmDirector : MonoBehaviour
    {
        private static readonly string[] TrackNames =
        {
            "Myst on the Moor", "The Descent", "Volatile Reaction", "Darkling",
            "Mysterioso March", "Chase Pulse", "Comfortable Mystery"
        };

        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private RunClock runClock;
        [SerializeField] private BossDirector bossDirector;
        [Tooltip("보스 등장 연출이 별도 오브젝트에 있으면 지정한다. 비워 두면 BossDirector와 같은 오브젝트에서 찾는다.")]
        [SerializeField] private BossArrivalSequence arrival;
        [Tooltip("Inspector 클립이 우선이며 빈 슬롯만 Resources 음원으로 대체한다. 순서: 숲, 강화1, 강화2, 최종보스, 타이틀, 등장, 스토리")]
        [SerializeField] private AudioClip[] clips = new AudioClip[4];
        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float arrivalVolumeMultiplier = 0.35f;
        [SerializeField, Min(0f)] private float crossfadeSeconds = 2f;
        [SerializeField, Min(0f)] private float fadeOutSeconds = 1f;

        private readonly AudioSource[] sources = new AudioSource[2];
        private readonly AudioClip[] resolvedClips = new AudioClip[TrackNames.Length];
        private readonly GameObject[] liveBosses = new GameObject[3];
        private readonly BossEntrance[] entrances = new BossEntrance[3];
        private int active;
        private bool finalDefeated;
        private bool storyPlaying;
        private bool musicPaused;
        private BgmStage progressedStage;

        public BgmStage? CurrentStage { get; private set; }

        private void Awake()
        {
            for (var i = 0; i < sources.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.volume = 0f;
                sources[i] = source;
            }

            if (arrival == null && bossDirector != null)
                arrival = bossDirector.GetComponent<BossArrivalSequence>();

            if (gameFlow == null || runClock == null)
                Debug.LogError("[BgmDirector] GameFlow and RunClock references are required.", this);
        }

        private void OnEnable()
        {
            if (gameFlow != null)
            {
                gameFlow.StateChanged += OnStateChanged;
                gameFlow.PauseReasonsChanged += RefreshMusicPause;
                gameFlow.RunResetRequested += ResetRun;
                RefreshMusicPause();
            }

            if (bossDirector != null)
            {
                bossDirector.BossSpawned += OnBossSpawned;
                bossDirector.BossDefeated += OnBossDefeated;
            }
        }

        private void OnDisable()
        {
            if (gameFlow != null)
            {
                gameFlow.StateChanged -= OnStateChanged;
                gameFlow.PauseReasonsChanged -= RefreshMusicPause;
                gameFlow.RunResetRequested -= ResetRun;
            }

            if (bossDirector != null)
            {
                bossDirector.BossSpawned -= OnBossSpawned;
                bossDirector.BossDefeated -= OnBossDefeated;
            }

            StopTracks();
        }

        // Integration API only: no story controller or scene event currently calls these.
        // D's intro/ending controller must call Begin on playback start and End on finish/skip.
        public void BeginStoryCutscene() => storyPlaying = true;
        public void EndStoryCutscene() => storyPlaying = false;

        private void LateUpdate()
        {
            if (gameFlow == null || musicPaused) return;

            var stage = SelectStage();
            if (stage != CurrentStage) SwitchTo(stage);

            var duration = stage.HasValue ? crossfadeSeconds : fadeOutSeconds;
            var step = duration > 0f ? Time.unscaledDeltaTime * volume / duration : volume;
            for (var i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                var wanted = stage.HasValue && i == active && source.clip != null
                    ? volume * (stage == BgmStage.BossArrival ? arrivalVolumeMultiplier : 1f)
                    : 0f;
                source.volume = Mathf.MoveTowards(source.volume, wanted, step);
                if (wanted == 0f && source.volume == 0f && source.isPlaying) source.Stop();
            }
        }

        private BgmStage? SelectStage()
        {
            if (storyPlaying) return BgmStage.Story;
            if (gameFlow.State == GameState.Start || gameFlow.State == GameState.Shop)
                return BgmStage.Title;
            if ((!gameFlow.IsPlaying && gameFlow.State != GameState.Pause) || finalDefeated) return null;
            if (arrival != null && arrival.isActiveAndEnabled && arrival.IsCinematic)
                return BgmStage.BossArrival;

            // Progression music never falls back after a boss dies (FR-W05).
            if (runClock != null)
            {
                for (var index = 0; index < Mathf.Min(3, runClock.BossCount); index++)
                    if (runClock.Elapsed >= runClock.GetBossTime(index))
                        AdvanceStage((BgmStage)(index + 1));
            }

            // A boss spawned ahead of the clock advances music after its entrance.
            for (var index = liveBosses.Length - 1; index >= 0; index--)
            {
                if (liveBosses[index] != null && (entrances[index] == null || !entrances[index].IsPlaying))
                    AdvanceStage((BgmStage)(index + 1));
            }

            return progressedStage;
        }

        private void AdvanceStage(BgmStage stage)
        {
            if ((int)stage > (int)progressedStage) progressedStage = stage;
        }

        private void SwitchTo(BgmStage? stage)
        {
            CurrentStage = stage;
            if (!stage.HasValue) return;

            var index = (int)stage.Value;
            var clip = index < clips.Length ? clips[index] : null;
            if (clip == null)
            {
                if (resolvedClips[index] == null)
                    resolvedClips[index] = Resources.Load<AudioClip>("SoulShiftBgm/" + TrackNames[index]);
                clip = resolvedClips[index];
            }

            active = 1 - active;
            var next = sources[active];
            next.Stop();
            next.clip = clip;
            next.volume = 0f;
            if (clip == null)
            {
                Debug.LogWarning($"[BgmDirector] Missing BGM clip: {TrackNames[index]}", this);
                return;
            }

            next.Play();
            if (stage == BgmStage.BossArrival)
                next.volume = volume * arrivalVolumeMultiplier;
        }

        private void OnBossSpawned(int index, GameObject boss)
        {
            if (index < 0 || index >= liveBosses.Length || boss == null) return;
            liveBosses[index] = boss;
            entrances[index] = boss.GetComponent<BossEntrance>();
        }

        private void OnBossDefeated(int index, int rewardCoin, int rewardHp)
        {
            if (index < 0 || index >= liveBosses.Length) return;
            liveBosses[index] = null;
            entrances[index] = null;
            AdvanceStage((BgmStage)(index + 1));
            if (index == liveBosses.Length - 1)
            {
                finalDefeated = true;
            }
        }

        private void ResetRun()
        {
            System.Array.Clear(liveBosses, 0, liveBosses.Length);
            System.Array.Clear(entrances, 0, entrances.Length);
            finalDefeated = false;
            progressedStage = BgmStage.Forest;
            storyPlaying = false;
            StopTracks();
        }

        private void OnStateChanged(GameState from, GameState to)
        {
            if (to == GameState.Pause || (to == GameState.Play && from == GameState.Pause)) return;

            storyPlaying = false;
            // LateUpdate fades result screens using unscaled time, including timeScale == 0.
        }

        private void RefreshMusicPause()
        {
            var paused = gameFlow.IsPausedFor(PauseReason.Menu);
            if (paused == musicPaused) return;

            musicPaused = paused;
            foreach (var source in sources)
            {
                if (paused) source.Pause();
                else source.UnPause();
            }
        }

        private void StopTracks()
        {
            CurrentStage = null;
            foreach (var source in sources)
            {
                source.Stop();
                source.clip = null;
                source.volume = 0f;
            }
        }
    }
}
