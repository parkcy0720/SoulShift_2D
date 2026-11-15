using System;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 런 진행 시간과 보스 등장 시각을 관리한다(FR-G03, FR-B01).
    /// 시간은 PLAY 중에만 흐르고, 등장 시각에 도달하면 <see cref="BossTimeReached"/>로 알린다.
    /// 보스 생성은 B 담당이 이 이벤트를 구독해 처리한다.
    /// </summary>
    public class RunClock : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        [Tooltip("보스 등장 시각(초)을 오름차순으로 적는다. 0: 1차 중간, 1: 2차 중간, 2: 최종 보스.")]
        [SerializeField] private float[] bossTimes = { 300f, 600f, 900f };

        [Tooltip("테스트 Scene에서 보스 시각을 빨리 확인하기 위한 배율. 실제 게임에서는 1로 둔다.")]
        [SerializeField, Min(0f)] private float debugTimeScale = 1f;

        private bool subscribed;

        /// <summary>이번 런에서 PLAY로 보낸 시간(초).</summary>
        public float Elapsed { get; private set; }

        /// <summary>아직 알리지 않은 첫 보스의 번호. 모두 알렸으면 BossCount와 같다.</summary>
        public int NextBossIndex { get; private set; }

        public int BossCount => bossTimes.Length;
        public bool HasNextBoss => NextBossIndex < bossTimes.Length;

        /// <summary>다음 보스까지 남은 시간(초). 다음 보스가 없으면 0.</summary>
        public float TimeUntilNextBoss => HasNextBoss ? Mathf.Max(0f, bossTimes[NextBossIndex] - Elapsed) : 0f;

        /// <summary>보스 번호(0부터). 각 시각마다 런당 한 번만 호출된다.</summary>
        public event Action<int> BossTimeReached;

        public float GetBossTime(int index) => bossTimes[index];

        // 초기화 요청은 컴포넌트가 꺼져 있어도 받아야 한다. 꺼진 동안 새 런이 시작되면 다시 켰을 때 이전 런 시간이 이어지기 때문이다.
        // 그래서 OnEnable/OnDisable이 아니라 생성~파괴 동안 구독을 유지한다. 같은 런에서 껐다 켜는 것만으로는 시간이 유지된다.
        private void Awake()
        {
            if (gameFlow == null)
            {
                Debug.LogError("[RunClock] Inspector 참조가 없습니다: gameFlow", this);
                return;
            }

            gameFlow.RunResetRequested += ResetRun;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (!subscribed)
            {
                return;
            }

            subscribed = false;
            if (gameFlow != null)
            {
                gameFlow.RunResetRequested -= ResetRun;
            }
        }

        private void Update()
        {
            // timeScale이 0이면 deltaTime도 0이지만, 정지 방식이 늘어나도 PLAY에서만 흐르도록 상태로 한 번 더 막는다.
            if (!subscribed || !gameFlow.IsPlaying)
            {
                return;
            }

            Elapsed += Time.deltaTime * debugTimeScale;

            // 한 프레임에 여러 시각을 넘어도(가속·프레임 지연) 빠짐없이 순서대로 알린다.
            while (isActiveAndEnabled && gameFlow.IsPlaying && HasNextBoss && Elapsed >= bossTimes[NextBossIndex])
            {
                var index = NextBossIndex;
                NextBossIndex++;
                Debug.Log($"[RunClock] 보스 {index} 등장 시각 도달 ({FormatTime(bossTimes[index])})", this);
                BossTimeReached?.Invoke(index);
            }
        }

        /// <summary>
        /// 새 런 시작 시 0으로 되돌린다. GameFlow.RunResetRequested(START·GAME_OVER → PLAY)에서 호출되며,
        /// 계속하기(PAUSE → PLAY)에서는 호출되지 않아 시간이 유지된다.
        /// </summary>
        public void ResetRun()
        {
            Elapsed = 0f;
            NextBossIndex = 0;
        }

        /// <summary>
        /// QA용 개발자 창(#393) 전용. 런 시간을 seconds로 바꾸고, 이 시각과 같거나 뒤인 첫 보스부터 다시 알리도록 다음 보스 번호를 맞춘다.
        /// 이 시각보다 앞선 보스는 알리지 않고 건너뛴다. 실제 알림은 다음 PLAY 프레임의 Update에서 기존 BossTimeReached 경로로 나간다.
        /// HUD 시간·적 생성 구간처럼 Elapsed를 읽는 쪽은 별도 처리 없이 새 시간을 쓴다.
        /// 에디터·개발 빌드 전용이며 릴리스 빌드에는 컴파일되지 않는다.
        /// </summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void JumpTo(float seconds)
        {
            Elapsed = Mathf.Max(0f, seconds);
            var next = 0;
            while (next < bossTimes.Length && bossTimes[next] < Elapsed) next++;
            NextBossIndex = next;
            Debug.Log($"[RunClock] 런 시간 이동: {FormatTime(Elapsed)} (다음 보스 {NextBossIndex})", this);
        }
#endif

        /// <summary>초를 m:ss로 표시한다. HUD와 로그가 같은 형식을 쓴다.</summary>
        public static string FormatTime(float seconds)
        {
            var total = Mathf.FloorToInt(seconds);
            return $"{total / 60}:{total % 60:00}";
        }

        // 순서가 뒤섞이면 앞 보스가 뒤 보스를 막으므로 Inspector에서 바로 알린다.
        private void OnValidate()
        {
            for (var i = 1; i < bossTimes.Length; i++)
            {
                if (bossTimes[i] < bossTimes[i - 1])
                {
                    Debug.LogWarning($"[RunClock] 보스 등장 시각은 오름차순이어야 합니다: [{i - 1}]={bossTimes[i - 1]}, [{i}]={bossTimes[i]}", this);
                    return;
                }
            }
        }
    }
}
