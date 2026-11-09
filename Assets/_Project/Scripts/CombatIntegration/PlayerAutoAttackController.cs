using System;
using System.Collections.Generic;
using SoulShift.Combat;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    public readonly struct PlayerBasicAttackInfo
    {
        public PlayerBasicAttackInfo(BodyDefinition body, Vector2 direction, int hitCount)
        {
            Body = body;
            Direction = direction;
            HitCount = hitCount;
        }

        public BodyDefinition Body { get; }
        public Vector2 Direction { get; }
        public int HitCount { get; }
    }

    /// <summary>
    /// 현재 육체 데이터로 주변 적을 자동 선택하고 기본 공격을 실행한다.
    /// 부채꼴 근접(기사), 원형 범위(골렘), 단일 찌르기(암살자) 공격을 처리하며 다른 공격 방식은 후속 구현이 확장한다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController))]
    public sealed partial class PlayerAutoAttackController : MonoBehaviour
    {
        [SerializeField] private PlayerStateController player;
        [SerializeField] private LayerMask targetLayers = ~0;

        [Header("암살자 표창 (임시값, TBD)")]
        [Tooltip("표창 1발 피해의 상한 = 영혼 기본 공격 피해(Player/SoulAutoAttack.damage, 현재 10). 값이 Player 쪽 private 필드라 읽을 수 없어 같은 숫자를 둔다(A에게 공개 요청). 실제 피해는 Min(암살자 기본 공격 피해, 이 값).")]
        [SerializeField, Min(0f)] private float shurikenDamageLimit = 10f;

        private readonly List<Collider2D> overlaps = new List<Collider2D>(32);
        private readonly List<MonoBehaviour> parentBehaviours = new List<MonoBehaviour>(8);
        private readonly List<TargetCandidate> candidates = new List<TargetCandidate>(16);
        private readonly HashSet<IDamageable> uniqueTargets = new HashSet<IDamageable>();

        private float nextAttackAt;
        private bool subscribed;

        public Vector2 LastAttackDirection { get; private set; } = Vector2.down;
        public int LastHitCount { get; private set; }

        public event Action<PlayerBasicAttackInfo> AttackPerformed;

        private void Awake()
        {
            ResolvePlayer();
        }

        private void OnEnable()
        {
            ResolvePlayer();
            Subscribe();
        }

        private void OnDisable()
        {
            Unsubscribe();
            ClearQueryState();
        }

        private void Update()
        {
            TryAttack();
        }

        /// <summary>현재 시점에 공격 가능하면 한 번 실행한다. 대상이나 유효 육체가 없으면 false.</summary>
        public bool TryAttack()
        {
            LastHitCount = 0;
            if (player == null || player.Form != PlayerForm.Body || player.IsGameOverRequested || player.IsAttackSuspended
                || PlayerPauseRule.IsGamePaused())
            {
                return false;
            }

            var body = player.CurrentBody;
            if (body == null || !body.HasUsableBasicAttack || Time.time < nextAttackAt)
            {
                return false;
            }

            switch (body.BasicAttackKind)
            {
                case BodyBasicAttackKind.MeleeCone:
                    return TryMeleeCone(body);
                case BodyBasicAttackKind.CircleArea:
                    return TryCircleArea(body);
                case BodyBasicAttackKind.Stab:
                    return TryStab(body);
                case BodyBasicAttackKind.RandomProjectile:
                    return TryRandomProjectile(body);
                default:
                    return false;
            }
        }

        private bool TryMeleeCone(BodyDefinition body)
        {
            CollectCandidates(body.AttackRange);
            if (candidates.Count == 0)
            {
                return false;
            }

            var origin = (Vector2)transform.position;
            AimAtNearestCandidate(origin);

            float minimumDot = Mathf.Cos(body.AttackArcDegrees * 0.5f * Mathf.Deg2Rad);
            int hitCount = 0;
            var damage = new DamageInfo(body.AttackDamage, gameObject, ImpactStyle.Slash);
            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (!candidate.Damageable.IsAlive)
                {
                    continue;
                }

                var offset = candidate.Position - origin;
                var direction = offset.sqrMagnitude > 0.0001f ? offset.normalized : LastAttackDirection;
                if (Vector2.Dot(LastAttackDirection, direction) + 0.0001f < minimumDot)
                {
                    continue;
                }

                if (candidate.Damageable.TryTakeDamage(damage))
                {
                    hitCount++;
                }
            }

            return CompleteAttack(body, hitCount);
        }

        /// <summary>사거리 원 안의 모든 적에게 한 번씩 피해를 준다. 방향은 표시용으로 가장 가까운 적을 바라본다.</summary>
        private bool TryCircleArea(BodyDefinition body)
        {
            CollectCandidates(body.AttackRange);
            if (candidates.Count == 0)
            {
                return false;
            }

            AimAtNearestCandidate((Vector2)transform.position);

            int hitCount = 0;
            var damage = new DamageInfo(body.AttackDamage, gameObject, ImpactStyle.Heavy);
            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (candidate.Damageable.IsAlive && candidate.Damageable.TryTakeDamage(damage))
                {
                    hitCount++;
                }
            }

            return CompleteAttack(body, hitCount);
        }

        /// <summary>가장 가까운 후보를 바라보고 그 후보를 돌려준다. 선택 기준은 <see cref="IsPreferredTarget"/> 한 곳에만 둔다.</summary>
        private TargetCandidate AimAtNearestCandidate(Vector2 origin)
        {
            var primary = candidates[0];
            for (int i = 1; i < candidates.Count; i++)
            {
                if (IsPreferredTarget(candidates[i], primary))
                {
                    primary = candidates[i];
                }
            }

            var primaryOffset = primary.Position - origin;
            LastAttackDirection = primaryOffset.sqrMagnitude > 0.0001f
                ? primaryOffset.normalized
                : Vector2.down;
            return primary;
        }

        /// <summary>더 가까운 쪽을 고른다. 거리가 정확히 같으면 Physics2D 결과 순서와 무관하게 x, y가 작은 쪽을 고른다.</summary>
        private static bool IsPreferredTarget(TargetCandidate candidate, TargetCandidate current)
        {
            if (candidate.SqrDistance != current.SqrDistance)
            {
                return candidate.SqrDistance < current.SqrDistance;
            }

            if (candidate.Position.x != current.Position.x)
            {
                return candidate.Position.x < current.Position.x;
            }

            return candidate.Position.y < current.Position.y;
        }

        /// <summary>맞힌 적이 있을 때만 쿨타임을 시작하고 공격 이벤트를 알린다.</summary>
        private bool CompleteAttack(BodyDefinition body, int hitCount)
        {
            if (hitCount == 0)
            {
                return false;
            }

            LastHitCount = hitCount;
            nextAttackAt = Time.time + body.AttackIntervalSeconds;
            AttackPerformed?.Invoke(new PlayerBasicAttackInfo(body, LastAttackDirection, hitCount));
            return true;
        }

        /// <summary>
        /// 암살자 기본 공격. 투사체 발사기(PlayerProjectileLauncher)가 있으면 사거리 안 가장 가까운 적 1명에게 표창을 던지고(#260),
        /// 발사기가 없는 씬(진단용)에서는 기존대로 그 대상을 바로 찌른다. 방향은 그 대상을 바라본다.
        /// </summary>
        private bool TryStab(BodyDefinition body)
        {
            if (projectileLauncher == null) projectileLauncher = GetComponent<PlayerProjectileLauncher>();
            return projectileLauncher != null ? TryThrowShuriken(body) : TryStabNearest(body);
        }

        private bool TryStabNearest(BodyDefinition body)
        {
            CollectCandidates(body.AttackRange);
            if (candidates.Count == 0)
            {
                return false;
            }

            var target = AimAtNearestCandidate((Vector2)transform.position);
            var damage = new DamageInfo(body.AttackDamage, gameObject, ImpactStyle.Pierce);
            int hitCount = target.Damageable.IsAlive && target.Damageable.TryTakeDamage(damage) ? 1 : 0;
            return CompleteAttack(body, hitCount);
        }

        private void CollectCandidates(float range)
        {
            ClearQueryState();

            var filter = new ContactFilter2D
            {
                useTriggers = true,
                useLayerMask = true,
                layerMask = targetLayers
            };

            var origin = (Vector2)transform.position;
            Physics2D.OverlapCircle(origin, range, filter, overlaps);
            for (int i = 0; i < overlaps.Count; i++)
            {
                var collider = overlaps[i];
                if (collider == null || collider.transform == transform || collider.transform.IsChildOf(transform)
                    || !TryResolveDamageable(collider, out var damageable)
                    || !damageable.IsAlive || !uniqueTargets.Add(damageable))
                {
                    continue;
                }

                var position = (Vector2)collider.bounds.center;
                candidates.Add(new TargetCandidate(damageable, position, (position - origin).sqrMagnitude));
            }
        }

        private bool TryResolveDamageable(Collider2D collider, out IDamageable damageable)
        {
            if (collider.TryGetComponent(out damageable))
            {
                return true;
            }

            parentBehaviours.Clear();
            collider.GetComponentsInParent(true, parentBehaviours);
            for (int i = 0; i < parentBehaviours.Count; i++)
            {
                if (parentBehaviours[i] is IDamageable parentDamageable)
                {
                    damageable = parentDamageable;
                    return true;
                }
            }

            damageable = null;
            return false;
        }

        private void ResolvePlayer()
        {
            if (player == null)
            {
                player = GetComponent<PlayerStateController>();
            }
        }

        private void Subscribe()
        {
            if (player == null || subscribed)
            {
                return;
            }

            player.FormChanged += OnFormChanged;
            subscribed = true;
        }

        private void Unsubscribe()
        {
            if (player == null || !subscribed)
            {
                return;
            }

            player.FormChanged -= OnFormChanged;
            subscribed = false;
        }

        private void OnFormChanged(PlayerForm _)
        {
            nextAttackAt = 0f;
            LastHitCount = 0;
            ClearQueryState();
        }

        private void ClearQueryState()
        {
            overlaps.Clear();
            candidates.Clear();
            uniqueTargets.Clear();
            parentBehaviours.Clear();
        }

        private readonly struct TargetCandidate
        {
            public TargetCandidate(IDamageable damageable, Vector2 position, float sqrDistance)
            {
                Damageable = damageable;
                Position = position;
                SqrDistance = sqrDistance;
            }

            public IDamageable Damageable { get; }
            public Vector2 Position { get; }
            public float SqrDistance { get; }
        }
    }
}
