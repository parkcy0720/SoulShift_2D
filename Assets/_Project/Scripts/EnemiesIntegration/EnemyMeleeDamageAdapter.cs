using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 적의 공격 요청을 플레이어 육체 피해로 연결한다.
    /// Enemy 어셈블리가 Player 구현에 직접 의존하지 않도록 Integration 계층에 둔다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyBrain2D), typeof(EnemyLifecycle2D))]
    public sealed class EnemyMeleeDamageAdapter : MonoBehaviour
    {
        private EnemyBrain2D brain;
        private EnemyLifecycle2D lifecycle;
        private bool subscribed;

        private void Awake()
        {
            ResolveComponents();
        }

        private void OnEnable()
        {
            ResolveComponents();
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void ResolveComponents()
        {
            if (brain == null) brain = GetComponent<EnemyBrain2D>();
            if (lifecycle == null) lifecycle = GetComponent<EnemyLifecycle2D>();
        }

        private void Subscribe()
        {
            if (brain == null || subscribed)
            {
                return;
            }

            brain.AttackRequested += OnAttackRequested;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (brain == null || !subscribed)
            {
                return;
            }

            brain.AttackRequested -= OnAttackRequested;
            subscribed = false;
        }

        private void OnAttackRequested(EnemyAttackRequest request)
        {
            var definition = lifecycle == null ? null : lifecycle.Definition;
            if (request.Attacker != brain || request.Target == null || definition == null)
            {
                return;
            }

            var offset = (Vector2)(request.Target.position - transform.position);
            if (offset.sqrMagnitude > definition.AttackRange * definition.AttackRange)
            {
                return;
            }

            // 대상이 적 개체면(#365, 제안, 팀 합의 대기) 아군과 비아군 사이에서만 피해를 주고 플레이어 피해로는 가지 않는다.
            // 아군 -> 비아군 적, 비아군 적 -> 아군. 같은 편끼리와 자기 자신은 무시한다.
            var victim = request.Target.GetComponentInParent<EnemyLifecycle2D>(true);
            if (victim != null)
            {
                if (victim != lifecycle && victim.Brain != null && victim.Brain.IsAlly != brain.IsAlly)
                {
                    victim.ApplyDamage(definition.AttackDamage * lifecycle.DamageMultiplier, gameObject);
                }

                return;
            }

            if (brain.IsAlly)
            {
                return;
            }

            var player = request.Target.GetComponentInParent<PlayerStateController>(true);
            if (player == null)
            {
                return;
            }

            player.TakeDamage(definition.AttackDamage * lifecycle.DamageMultiplier, gameObject);
        }
    }
}
