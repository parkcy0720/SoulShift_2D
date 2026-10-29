using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 적의 공격 요청을 투사체 발사로 바꾸고, 투사체가 맞으면 플레이어 육체 피해로 연결한다.
    /// 피해는 근접 어댑터와 같은 PlayerStateController.TakeDamage 경로를 쓰므로
    /// 영혼 상태·일시정지·무적·게임 오버 후 무시 규칙이 그대로 적용된다.
    /// 새 런 시작(GameFlow.RunResetRequested)에는 남은 적 투사체를 모두 정리한다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyBrain2D), typeof(EnemyLifecycle2D))]
    public sealed class EnemyRangedAttackAdapter : MonoBehaviour
    {
        [SerializeField] private EnemyProjectile2D projectilePrefab;

        [Header("투사체 (기획서 수치 없음: 팀 합의 전 임시값, TBD)")]
        [SerializeField, Min(0.01f), Tooltip("초당 이동 거리(유닛)")] private float projectileSpeed = 8f;
        [SerializeField, Min(0.01f), Tooltip("발사 후 이 시간(초)이 지나면 명중하지 않아도 제거한다")] private float projectileLifetime = 2f;
        [SerializeField, Min(0.01f), Tooltip("명중 판정 반지름(유닛)")] private float hitRadius = 0.15f;

        private EnemyBrain2D brain;
        private EnemyLifecycle2D lifecycle;
        private GameFlow subscribedFlow;

        private void Awake()
        {
            brain = GetComponent<EnemyBrain2D>();
            lifecycle = GetComponent<EnemyLifecycle2D>();
            SubscribeRunReset();
        }

        private void OnEnable()
        {
            brain.AttackRequested += OnAttackRequested;
            SubscribeRunReset();
        }

        private void Start()
        {
            // GameFlow가 이 적보다 늦게 Awake된 Scene에서도 구독되게 한다.
            SubscribeRunReset();
        }

        private void OnDisable()
        {
            brain.AttackRequested -= OnAttackRequested;
        }

        private void OnDestroy()
        {
            if (subscribedFlow != null)
            {
                subscribedFlow.RunResetRequested -= OnRunResetRequested;
                subscribedFlow = null;
            }
        }

        private void SubscribeRunReset()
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

        private static void OnRunResetRequested() => EnemyProjectile2D.DestroyAll();

        private void OnAttackRequested(EnemyAttackRequest request)
        {
            var definition = lifecycle.Definition;
            if (request.Attacker != brain || request.Target == null || definition == null
                || projectilePrefab == null || lifecycle.Health == null || !lifecycle.Health.IsAlive)
            {
                return;
            }

            // 발사 순간의 대상 위치를 향해 직선으로 날린다(추적하지 않는다).
            var origin = (Vector2)transform.position;
            var direction = (Vector2)request.Target.position - origin;
            if (direction.sqrMagnitude < 0.0001f)
            {
                return;
            }

            float damage = definition.AttackDamage * lifecycle.DamageMultiplier;
            var projectile = Instantiate(projectilePrefab, origin, Quaternion.identity);
            if (!projectile.Launch(direction, projectileSpeed, projectileLifetime, hitRadius,
                    collider => TryDamagePlayer(collider, damage), transform))
            {
                Destroy(projectile.gameObject);
            }
        }

        /// <summary>플레이어에게만 피해를 준다. 플레이어가 아닌 collider는 무시하고 통과한다.</summary>
        private static bool TryDamagePlayer(Collider2D collider, float damage)
        {
            var player = collider.GetComponentInParent<PlayerStateController>(true);
            if (player == null)
            {
                return false;
            }

            player.TakeDamage(damage);
            return true;
        }
    }
}
