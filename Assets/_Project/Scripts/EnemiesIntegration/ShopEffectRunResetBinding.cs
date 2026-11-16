using SoulShift.Core;
using SoulShift.ShopEffects;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 새 런 시작(GameFlow.RunResetRequested)에 진행 중인 상점 효과(#417 메테오)를 정리한다.
    /// ShopEffects 어셈블리는 Core를 참조하지 않으므로 Integration 계층에서 연결한다.
    /// 얼리기(#418) 상태는 EnemyStatusEffects.ClearAll이 이미 정리하므로 여기서 다루지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ShopMeteorEffect))]
    public sealed class ShopEffectRunResetBinding : MonoBehaviour
    {
        private ShopMeteorEffect meteor;
        private GameFlow subscribedFlow;

        private void Awake() => meteor = GetComponent<ShopMeteorEffect>();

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

        private void OnRunResetRequested() => meteor.CancelAll();
    }
}
