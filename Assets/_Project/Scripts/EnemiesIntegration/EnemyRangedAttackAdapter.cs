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
    /// 새 런 시작 때의 투사체 정리는 발사자 수명과 무관하게 투사체의 EnemyProjectileRunResetCleanup이 맡는다.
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
        private MapBounds mapBounds;
        private bool mapBoundsSearched;

        private void Awake()
        {
            brain = GetComponent<EnemyBrain2D>();
            lifecycle = GetComponent<EnemyLifecycle2D>();
        }

        private void OnEnable() => brain.AttackRequested += OnAttackRequested;

        private void OnDisable() => brain.AttackRequested -= OnAttackRequested;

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
            // 발사 컴포넌트가 먼저 파괴되어도 콜백은 발사 당시 공격자만 참조한다.
            var attacker = gameObject;
            var projectile = Instantiate(projectilePrefab, origin, Quaternion.identity);
            projectile.gameObject.AddComponent<EnemyProjectileRunResetCleanup>();
            ResolveMapBounds();
            if (mapBounds != null)
            {
                projectile.SetBounds(mapBounds.PlayableArea);
            }

            // 발사 순간 아군이면 그 투사체는 플레이어를 통과하고 비아군 적만 맞힌다(제안, 팀 합의 대기). 이후 전환이 풀려도 발사 때 값을 유지한다.
            var self = lifecycle;
            System.Func<Collider2D, bool> hitHandler = brain.IsAlly
                ? collider => TryDamageEnemy(collider, damage, self)
                : collider => TryDamagePlayerOrAlly(collider, damage, self, attacker);
            if (!projectile.Launch(direction, projectileSpeed, projectileLifetime, hitRadius, hitHandler, transform))
            {
                Destroy(projectile.gameObject);
            }
        }

        /// <summary>Scene의 MapBounds를 한 번 찾는다(PlayerProjectileLauncher와 같은 방식). 없으면 경계 검사 없이 수명으로만 제거한다.</summary>
        private void ResolveMapBounds()
        {
            if (mapBounds != null || mapBoundsSearched)
            {
                return;
            }

            mapBoundsSearched = true;
            mapBounds = FindFirstObjectByType<MapBounds>();
        }

        /// <summary>아군 투사체: 자기 자신·아군·사망한 적과 플레이어는 통과하고, 살아 있는 비아군 적에게만 피해를 준다.</summary>
        private static bool TryDamageEnemy(Collider2D collider, float damage, EnemyLifecycle2D owner)
        {
            var victim = collider.GetComponentInParent<EnemyLifecycle2D>(true);
            if (victim == null || victim == owner || victim.Brain == null || victim.Brain.IsAlly
                || victim.Health == null || !victim.Health.IsAlive)
            {
                return false;
            }

            victim.ApplyDamage(damage, owner != null ? owner.gameObject : null);
            return true;
        }

        /// <summary>
        /// 비아군 투사체: 플레이어 또는 살아 있는 아군에게 피해를 준다(#365, 제안). 같은 편 적·사망한 적은 통과한다.
        /// </summary>
        private static bool TryDamagePlayerOrAlly(Collider2D collider, float damage, EnemyLifecycle2D owner, GameObject attacker)
        {
            var victim = collider.GetComponentInParent<EnemyLifecycle2D>(true);
            if (victim == null) return TryDamagePlayer(collider, damage, attacker);

            if (victim == owner || victim.Brain == null || !victim.Brain.IsAlly
                || victim.Health == null || !victim.Health.IsAlive)
            {
                return false;
            }

            victim.ApplyDamage(damage, owner != null ? owner.gameObject : null);
            return true;
        }

        /// <summary>플레이어에게만 피해를 준다. 플레이어가 아닌 collider는 무시하고 통과한다.</summary>
        private static bool TryDamagePlayer(Collider2D collider, float damage, GameObject attacker)
        {
            var player = collider.GetComponentInParent<PlayerStateController>(true);
            if (player == null)
            {
                return false;
            }

            player.TakeDamage(damage, attacker);
            return true;
        }
    }
}
