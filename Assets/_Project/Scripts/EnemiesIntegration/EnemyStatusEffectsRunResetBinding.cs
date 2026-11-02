using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 새 런 시작(GameFlow.RunResetRequested)에 적의 상태이상을 정리한다.
    /// Enemies 어셈블리는 Core를 참조하지 않으므로 Integration 계층에서 연결한다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyStatusEffects))]
    public sealed class EnemyStatusEffectsRunResetBinding : MonoBehaviour
    {
        private EnemyStatusEffects effects;
        private GameFlow subscribedFlow;

        private void Awake() => effects = GetComponent<EnemyStatusEffects>();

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
            if (flow == null || flow == subscribedFlow)
            {
                return;
            }

            if (subscribedFlow != null)
            {
                subscribedFlow.RunResetRequested -= OnRunResetRequested;
            }

            subscribedFlow = flow;
            subscribedFlow.RunResetRequested += OnRunResetRequested;
        }

        private void OnRunResetRequested() => effects.ClearAll();
    }
}
