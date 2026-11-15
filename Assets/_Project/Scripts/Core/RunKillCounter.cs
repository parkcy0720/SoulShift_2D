using System;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 이번 런의 처치 수를 센다(HUD 처치 수, AD-U02). 적 담당 코드는 고치지 않고 공개 사망 이벤트만 구독한다.
    /// 새 런(START·GAME_OVER → PLAY)에서 0으로 돌아가고, 계속하기(PAUSE → PLAY)에서는 유지된다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunKillCounter : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        private bool subscribed;

        /// <summary>이번 런에서 센 처치 수.</summary>
        public int Count { get; private set; }

        /// <summary>처치 수가 바뀐 뒤 호출된다. 인자는 새 값.</summary>
        public event Action<int> Changed;

        /// <summary>
        /// 처치로 셀지 정하는 정책. 무엇을 세는지는 팀에서 정하지 않아 임시로
        /// "PLAY 중에 죽은 모든 적(일반 적 4종·잡몹·보스), 누가 죽였는지는 구분하지 않음"으로 둔다.
        /// 보스를 빼거나 플레이어가 죽인 것만 세려면 여기만 고친다.
        /// </summary>
        public static bool CountsAsKill(EnemyDeathInfo info, bool isPlaying) => isPlaying;

        // 초기화 요청은 꺼져 있는 동안에도 받아야 이전 런 값이 남지 않는다(RunClock과 같은 방식).
        private void Awake()
        {
            if (gameFlow == null)
            {
                Debug.LogError("[RunKillCounter] Inspector 참조가 없습니다: gameFlow", this);
                return;
            }

            gameFlow.RunResetRequested += ResetRun;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (!subscribed) return;
            subscribed = false;
            if (gameFlow != null) gameFlow.RunResetRequested -= ResetRun;
        }

        private void OnEnable() => EnemyDeathEvents.Died += OnEnemyDied;

        private void OnDisable() => EnemyDeathEvents.Died -= OnEnemyDied;

        private void OnEnemyDied(EnemyDeathInfo info)
        {
            if (!subscribed || !CountsAsKill(info, gameFlow.IsPlaying)) return;
            Count++;
            Changed?.Invoke(Count);
        }

        public void ResetRun()
        {
            if (Count == 0) return;
            Count = 0;
            Changed?.Invoke(Count);
        }
    }
}
