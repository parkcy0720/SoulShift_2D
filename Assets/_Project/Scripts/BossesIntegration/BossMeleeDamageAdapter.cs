using SoulShift.Bosses;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 보스 공격 모션의 타격 순간(BossAttackSequence.HitReached)에 플레이어 육체 피해를 한 번 준다.
    /// 일반 적의 EnemyMeleeDamageAdapter와 같은 사거리 검사·난이도 배율을 쓰지만 요청 즉시가 아니라 타격 프레임 시각에 적용한다.
    /// 그래서 보스 프리팹에서는 EnemyMeleeDamageAdapter를 빼고 이 컴포넌트를 쓴다(둘이 함께 있으면 피해가 두 번 들어간다).
    /// 사거리는 타격 순간의 위치로 다시 확인한다(TBD: 모션 중 플레이어가 사거리 밖으로 나가면 피하는 것으로 본다).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossAttackSequence), typeof(EnemyLifecycle2D))]
    public sealed class BossMeleeDamageAdapter : MonoBehaviour
    {
        private BossAttackSequence sequence;
        private EnemyLifecycle2D lifecycle;
        private bool subscribed;

        /// <summary>실제로 플레이어에게 피해를 준 횟수(테스트·표시용).</summary>
        public int DamageCount { get; private set; }

        private void Awake()
        {
            Resolve();
        }

        private void OnEnable()
        {
            Resolve();
            // 보스는 아군이 가까이 있어도 계속 플레이어를 노린다(#365, 제안, 팀 합의 대기).
            if (lifecycle != null && lifecycle.Brain != null) lifecycle.Brain.TargetsAllies = false;
            if (!subscribed)
            {
                sequence.HitReached += OnHit;
                subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (subscribed)
            {
                sequence.HitReached -= OnHit;
                subscribed = false;
            }
        }

        private void OnHit(EnemyAttackRequest request)
        {
            var definition = lifecycle.Definition;
            if (request.Target == null || definition == null)
            {
                return;
            }

            var offset = (Vector2)(request.Target.position - transform.position);
            if (offset.sqrMagnitude > definition.AttackRange * definition.AttackRange)
            {
                return;
            }

            var player = request.Target.GetComponentInParent<PlayerStateController>(true);
            if (player == null)
            {
                return;
            }

            // 영혼 상태·빙의 직후 무적·일시정지에서는 TakeDamage가 false라 HP가 그대로다. 실제로 들어간 피해만 센다.
            if (player.TakeDamage(definition.AttackDamage * lifecycle.DamageMultiplier, gameObject))
            {
                DamageCount++;
            }
        }

        private void Resolve()
        {
            if (sequence == null) sequence = GetComponent<BossAttackSequence>();
            if (lifecycle == null) lifecycle = GetComponent<EnemyLifecycle2D>();
        }
    }
}
