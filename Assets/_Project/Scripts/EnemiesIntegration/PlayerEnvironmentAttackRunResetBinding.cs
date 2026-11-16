using SoulShift.Core;
using SoulShift.EnvironmentAttacks;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 새 런 시작(GameFlow.RunResetRequested)에 진행 중인 플레이어 환경 공격 예고(#423)를 폭발 없이 지운다.
    /// EnvironmentAttacks 어셈블리는 Core를 참조하지 않으므로 Integration 계층에서 연결한다.
    /// 보유 수량 초기화(새 판)는 슬롯 풀을 가진 C(#414)가 EnvironmentAttackHoldings.Clear()를 호출한다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerEnvironmentAttack))]
    public sealed class PlayerEnvironmentAttackRunResetBinding : MonoBehaviour
    {
        private PlayerEnvironmentAttack attack;
        private GameFlow subscribedFlow;

        private void Awake() => attack = GetComponent<PlayerEnvironmentAttack>();

        private void OnEnable() => Subscribe();

        private void Start() => Subscribe(); // GameFlow가 더 늦게 Awake된 Scene 대응

        private void OnDisable()
        {
            if (subscribedFlow != null)
            {
                subscribedFlow.RunResetRequested -= OnRunResetRequested;
                subscribedFlow = null;
            }
        }

        private void Subscribe()
        {
            var flow = GameFlow.Instance;
            if (flow == null || flow == subscribedFlow) return;

            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= OnRunResetRequested;
            subscribedFlow = flow;
            subscribedFlow.RunResetRequested += OnRunResetRequested;
        }

        private void OnRunResetRequested() => attack.CancelAll();
    }
}
