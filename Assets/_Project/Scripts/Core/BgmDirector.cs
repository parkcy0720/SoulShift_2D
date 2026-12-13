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
        [Tooltip("곡별 음량 보정(#614). 원본 음량이 곡마다 달라(ffmpeg ebur128 측정) 기본 숲 곡 수준에 맞추고 효과음이 묻히지 않게 약 3dB 여유를 둔 임시값이다. 순서는 clips와 같다: 숲, 강화1, 강화2, 최종보스, 타이틀, 등장, 스토리")]
        [SerializeField] private float[] trackGains = { 0.7f, 0.33f, 0.17f, 0.21f, 1f, 0.7f, 1f };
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

        public BgmStage? CurrentStage { get; private set; }

        /// <summary>곡 크기(Inspector) × 사용자 배경음 크기(#518). 설정을 바꾸면 다음 프레임부터 크로스페이드 속도로 따라간다.</summary>
        public float EffectiveVolume => volume * GameSettings.BgmVolume;

        /// <summary>곡별 음량 보정 배수(#614). 값이 없거나 0 이하면 1.</summary>
        public float TrackGain(BgmStage stage)
        {
            var index = (int)stage;
            return trackGains != null && index >= 0 && index < trackGains.Length && trackGains[index] > 0f ? trackGains[index] : 1f;
        }

        // 마지막으로 반영한 사용자 배경음 크기. 바뀌면 재생 중인 소리를 같은 비율로 바로 맞춘다(슬라이더 반응이 크로스페이드를 기다리지 않게).
        private float appliedUserVolume = 1f;

        private void OnSettingsChanged()
        {
            var user = GameSettings.BgmVolume;
            if (Mathf.Approximately(user, appliedUserVolume)) return;
            for (var i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                if (source == null) continue;
                source.volume = appliedUserVolume > 0.0001f
                    ? Mathf.Clamp01(source.volume * user / appliedUserVolume)
                    : (i == active && source.isPlaying && CurrentStage.HasValue ? volume * user * TrackGain(CurrentStage.Value) * (CurrentStage.Value == BgmStage.BossArrival ? arrivalVolumeMultiplier : 1f) : 0f);
            }

            appliedUserVolume = user;
        }

        private void Awake()
        {
            for (var i = 0; i < sources.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0f;
                source.volume = 0f;
                // 효과음 크기(AudioListener.volume)를 무시하고 배경음 크기(GameSettings.BgmVolume)만 따른다(#518).
                source.ignoreListenerVolume = true;
                sources[i] = source;
            }

            if (arrival == null && bossDirector != null)
                arrival = bossDirector.GetComponent<BossArrivalSequence>();

            if (gameFlow == null || runClock == null)
                Debug.LogError("[BgmDirector] GameFlow and RunClock references are required.", this);
        }

        private void OnEnable()
        {
            appliedUserVolume = GameSettings.BgmVolume;
            GameSettings.Changed += OnSettingsChanged;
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
            GameSettings.Changed -= OnSettingsChanged;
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
            var level = EffectiveVolume;
            var step = duration > 0f ? Time.unscaledDeltaTime * volume / duration : volume;
            for (var i = 0; i < sources.Length; i++)
            {
                var source = sources[i];
                var isCurrent = stage.HasValue && i == active && source.clip != null;
                var wanted = isCurrent
                    ? level * TrackGain(stage.Value) * (stage == BgmStage.BossArrival ? arrivalVolumeMultiplier : 1f)
                    : 0f;
                source.volume = Mathf.MoveTowards(source.volume, wanted, step);
                // 지금 곡은 배경음 0%여도 멈추지 않고 소리만 0으로 둔다. 멈추면 다시 올려도 같은 곡이 재생되지 않았다(#521 리뷰).
                // 멈추는 것은 지금 곡이 아닌 소스(크로스페이드로 나가는 곡, 결과 화면 페이드 아웃)뿐이다.
                if (!isCurrent && source.volume == 0f && source.isPlaying) source.Stop();
                else if (isCurrent && !source.isPlaying) source.Play();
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

            // 보스 곡은 그 보스가 살아 있는 동안만 튼다(#396). 살아 있는 보스 중 가장 뒤 단계의 곡을 쓰고,
            // 모두 처치되면 숲 곡으로 돌아온다. 보스 시각에 맞춰 나온 보스는 바로, 시각보다 앞당겨 나온 보스는
            // 등장 연출(포탈)이 끝난 뒤 곡을 바꾼다.
            for (var index = liveBosses.Length - 1; index >= 0; index--)
            {
                if (IsBossMusicActive(index)) return (BgmStage)(index + 1);
            }

            return BgmStage.Forest;
        }

        private bool IsBossMusicActive(int index)
        {
            if (liveBosses[index] == null) return false;
            if (entrances[index] == null || !entrances[index].IsPlaying) return true;
            return runClock != null && index < runClock.BossCount && runClock.Elapsed >= runClock.GetBossTime(index);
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
                next.volume = EffectiveVolume * TrackGain(BgmStage.BossArrival) * arrivalVolumeMultiplier;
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
