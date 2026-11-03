using SoulShift.Bosses;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>BGM 구간. 숲 → 5분 이후 → 10분 이후 → 최종 보스 순서다.</summary>
    public enum BgmStage { Forest, Intensified1, Intensified2, FinalBoss }

    /// <summary>
    /// 진행 구간에 맞춰 BGM을 재생하고 크로스페이드로 전환한다(FR-W05).
    /// 구간은 RunClock의 보스 시각을 몇 개 지났는지로 정하고, 최종 보스가 실제로 등장하면 최종 보스 테마로 올린다.
    /// 최종 음원·음량은 TBD-12라 클립은 Inspector 슬롯이고, 비어 있으면 무음으로 두고 경고를 한 번만 낸다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BgmDirector : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private RunClock runClock;

        [Tooltip("선택 사항. 최종 보스가 실제로 등장하면 최종 보스 테마로 바꾼다.")]
        [SerializeField] private BossDirector bossDirector;

        [Header("클립 (TBD-12, 순서는 Forest·Intensified1·Intensified2·FinalBoss)")]
        [SerializeField] private AudioClip[] clips = new AudioClip[4];

        [Header("설정 (TBD-12 임시값)")]
        [Tooltip("BGM 기본 음량. 믹서·설정 화면 연결 전 임시값.")]
        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;

        [Tooltip("구간이 바뀔 때 섞이는 시간(초).")]
        [SerializeField] private float crossfadeSeconds = 2f;

        [Tooltip("게임 오버·클리어에서 사라지는 시간(초).")]
        [SerializeField] private float fadeOutSeconds = 1f;

        private AudioSource[] sources;
        private int active;
        private BgmStage? current;
        private bool finalBossSpawned;
        private bool warnedMissing;
        private bool subscribed;

        public BgmStage? CurrentStage => current;

        /// <summary>RunClock 보스 시각을 지난 개수로 구하는 구간. 최종 보스가 등장했으면 항상 최종 보스.</summary>
        public static BgmStage StageFor(float elapsed, float[] bossTimes, bool finalBossSpawned)
        {
            if (finalBossSpawned) return BgmStage.FinalBoss;
            var passed = 0;
            if (bossTimes != null)
            {
                foreach (var time in bossTimes)
                {
                    if (elapsed >= time) passed++;
                }
            }

            return (BgmStage)Mathf.Clamp(passed, 0, (int)BgmStage.FinalBoss);
        }

        private void Awake()
        {
            sources = new AudioSource[2];
            for (var i = 0; i < sources.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.volume = 0f;
                sources[i] = source;
            }

            if (gameFlow == null || runClock == null)
            {
                Debug.LogError("[BgmDirector] Inspector 참조가 없습니다: gameFlow, runClock", this);
                return;
            }

            gameFlow.StateChanged += OnStateChanged;
            gameFlow.RunResetRequested += OnRunReset;
            subscribed = true;
        }

        private void OnEnable()
        {
            if (bossDirector != null) bossDirector.BossSpawned += OnBossSpawned;
        }

        private void OnDisable()
        {
            if (bossDirector != null) bossDirector.BossSpawned -= OnBossSpawned;
        }

        private void OnDestroy()
        {
            if (!subscribed) return;
            subscribed = false;
            if (gameFlow != null)
            {
                gameFlow.StateChanged -= OnStateChanged;
                gameFlow.RunResetRequested -= OnRunReset;
            }
        }

        private void Update()
        {
            if (gameFlow == null || runClock == null) return;

            // 전환은 실제 시간 기준이라 timeScale 0(클리어 등)에서도 페이드가 끝난다.
            var dt = Time.unscaledDeltaTime;
            var playing = gameFlow.State == GameState.Play;
            var fadeSeconds = playing ? crossfadeSeconds : fadeOutSeconds;
            var step = fadeSeconds > 0f ? dt / fadeSeconds * volume : volume;

            if (playing)
            {
                var stage = StageFor(runClock.Elapsed, BossTimes(), finalBossSpawned);
                if (current != stage) SwitchTo(stage);
            }

            for (var i = 0; i < sources.Length; i++)
            {
                var wanted = playing && i == active && sources[i].clip != null ? volume : 0f;
                // PAUSE는 소리를 그대로 두고 멈추기만 하므로 페이드 대상이 아니다.
                if (gameFlow.State == GameState.Pause) continue;
                sources[i].volume = Mathf.MoveTowards(sources[i].volume, wanted, step);
                if (wanted == 0f && sources[i].volume <= 0f && sources[i].isPlaying) sources[i].Stop();
            }
        }

        private float[] BossTimes()
        {
            var times = new float[runClock.BossCount];
            for (var i = 0; i < times.Length; i++) times[i] = runClock.GetBossTime(i);
            return times;
        }

        private void SwitchTo(BgmStage stage)
        {
            current = stage;
            var clip = (int)stage < clips.Length ? clips[(int)stage] : null;
            if (clip == null)
            {
                if (!warnedMissing)
                {
                    warnedMissing = true;
                    Debug.LogWarning($"[BgmDirector] BGM 클립이 비어 있어 무음입니다: {stage} (TBD-12)", this);
                }

                // 앞 구간 소리는 페이드 아웃되도록 다음 원본을 비운다.
                active = 1 - active;
                sources[active].clip = null;
                return;
            }

            active = 1 - active;
            var next = sources[active];
            next.clip = clip;
            next.volume = 0f;
            next.Play();
        }

        private void OnBossSpawned(int index, GameObject boss)
        {
            if (index == runClock.BossCount - 1) finalBossSpawned = true;
        }

        private void OnRunReset()
        {
            finalBossSpawned = false;
            current = null;
        }

        private void OnStateChanged(GameState from, GameState to)
        {
            if (sources == null) return;
            foreach (var source in sources)
            {
                if (to == GameState.Pause) source.Pause();
                else if (from == GameState.Pause) source.UnPause();
            }
        }
    }
}
