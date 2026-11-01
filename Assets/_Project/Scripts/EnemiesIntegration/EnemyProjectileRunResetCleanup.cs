using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 적 투사체가 새 런 시작(GameFlow.RunResetRequested)에 스스로 사라지게 한다.
    /// 발사한 적이 이미 파괴됐어도 남은 투사체가 정리되도록, 정리 책임을 발사자가 아니라 투사체에 둔다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyProjectileRunResetCleanup : MonoBehaviour
    {
        private GameFlow subscribedFlow;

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

        private void OnRunResetRequested() => Destroy(gameObject);
    }
}
