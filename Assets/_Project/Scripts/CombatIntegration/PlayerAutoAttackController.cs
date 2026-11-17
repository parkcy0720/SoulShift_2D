using System;
using System.Collections.Generic;
using SoulShift.Combat;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    public readonly struct PlayerBasicAttackInfo
    {
        public PlayerBasicAttackInfo(BodyDefinition body, Vector2 direction, int hitCount, Vector2? impactPoint = null)
        {
            Body = body;
            Direction = direction;
            HitCount = hitCount;
            ImpactPoint = impactPoint;
        }

        public BodyDefinition Body { get; }
        public Vector2 Direction { get; }
        public int HitCount { get; }
        /// <summary>판정 원의 중심(골렘 내려치기). 없으면 플레이어 위치 기준 공격이다.</summary>
        public Vector2? ImpactPoint { get; }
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
        [Tooltip("표창 1발 피해의 상한 = 영혼 기본 공격 피해(Player/SoulAutoAttack.damage, 현재 20). 값이 Player 쪽 private 필드라 읽을 수 없어 같은 숫자를 둔다(A에게 공개 요청). 실제 피해는 Min(암살자 기본 공격 피해, 이 값).")]
        [SerializeField, Min(0f)] private float shurikenDamageLimit = 20f;

        [Header("빙의 스택 공격력 (#424 후속, 임시값 TBD)")]
        [Tooltip("현재 육체의 빙의 스택 공격력 배율(PossessionStacks.CurrentAttackMultiplier)을 기본 공격 피해에 곱한다. 이슈에서 논의 후 끌 수 있다. 스킬 피해에는 적용하지 않는다.")]
        [SerializeField] private bool applyPossessionStackMultiplier = true;

        [Tooltip("수리검 피해 상한과 스택 배율의 순서. CapBeforeMultiplier(기본)는 현재 동작대로 상한을 먼저 적용하고 배율을 뒤에 곱해 상한을 넘을 수 있고, CapAfterMultiplier는 상한을 마지막에 적용한다.")]
        [SerializeField] private ShurikenStackPolicy shurikenStackPolicy = ShurikenStackPolicy.CapBeforeMultiplier;

        private PossessionStacks possessionStacks;
        private PlayerMovement movement;

        private readonly List<Collider2D> overlaps = new List<Collider2D>(32);
        private readonly List<MonoBehaviour> parentBehaviours = new List<MonoBehaviour>(8);
        private readonly List<TargetCandidate> candidates = new List<TargetCandidate>(16);
        private readonly HashSet<IDamageable> uniqueTargets = new HashSet<IDamageable>();

        private float nextAttackAt;
        private bool subscribed;
        private IPlayerAttackModifier attackModifier;
        private bool attackModifierResolved;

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
            RefreshAttackModifier();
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
            if (player == null || player.Form != PlayerForm.Body || player.IsGameOverRequested || player.IsAttackSuspended || player.IsPossessionAnimating
                || PlayerPauseRule.IsGamePaused())
            {
                return false;
            }

            var body = player.CurrentBody;
            if (body == null || !body.HasUsableBasicAttack || Time.time < nextAttackAt)
            {
                return false;
            }

            // 마우스 조준 모드(개발자 창에서 켬): 왼쪽 버튼을 누르는 동안만 커서 방향으로 공격하고, 자동 공격은 하지 않는다.
            bool aimed = MouseAimAttack.Enabled;
            if (aimed)
            {
                if (!MouseAimAttack.IsFiring())
                {
                    return false;
                }

                if (MouseAimAttack.TryGetAimDirection(transform.position, out var aim))
                {
                    LastAttackDirection = aim;
                }
            }

            switch (body.BasicAttackKind)
            {
                case BodyBasicAttackKind.MeleeCone:
                    return TryMeleeCone(body, aimed);
                case BodyBasicAttackKind.CircleArea:
                    return TryCircleArea(body, aimed);
                case BodyBasicAttackKind.Stab:
                    return TryStab(body, aimed);
                case BodyBasicAttackKind.RandomProjectile:
                    return TryRandomProjectile(body, aimed);
                default:
                    return false;
            }
        }

        /// <summary>플레이어가 바라보는 방향. 이동 컴포넌트가 없는 씬(진단용)에서는 마지막 공격 방향을 쓴다.</summary>
        private Vector2 FacingDirection()
        {
            if (movement == null) movement = GetComponent<PlayerMovement>();
            return movement != null && movement.FacingDirection.sqrMagnitude > 0.0001f ? movement.FacingDirection : LastAttackDirection;
        }

        /// <summary>
        /// 부채꼴 근접(기사). 바라보는 방향(마우스 조준이면 커서 방향) 부채꼴 안의 모든 적을 친다.
        /// 자동 공격은 부채꼴 안에 적이 있을 때만 휘두르고, 마우스 조준은 허공에 휘둘러도 쿨타임이 돈다.
        /// </summary>
        private bool TryMeleeCone(BodyDefinition body, bool aimed = false)
        {
            CollectCandidates(body.AttackRange);
            var origin = (Vector2)transform.position;
            if (!aimed)
            {
                LastAttackDirection = FacingDirection().normalized;
            }

            float minimumDot = Mathf.Cos(body.AttackArcDegrees * 0.5f * Mathf.Deg2Rad);
            if (!aimed)
            {
                bool anyInCone = false;
                for (int i = 0; i < candidates.Count && !anyInCone; i++)
                {
                    anyInCone = candidates[i].Damageable.IsAlive && IsInCone(candidates[i].Position - origin, minimumDot);
                }

                if (!anyInCone)
                {
                    return false;
                }
            }

            int hitCount = 0;
            var damage = new DamageInfo(ResolveAttackDamage(body.AttackDamage), gameObject, ImpactStyle.Slash);
            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (!candidate.Damageable.IsAlive)
                {
                    continue;
                }

                if (!IsInCone(candidate.Position - origin, minimumDot))
                {
                    continue;
                }

                if (candidate.Damageable.TryTakeDamage(damage))
                {
                    hitCount++;
                }
            }

            return CompleteAttack(body, hitCount, aimed);
        }

        private bool IsInCone(Vector2 offset, float minimumDot)
        {
            var direction = offset.sqrMagnitude > 0.0001f ? offset.normalized : LastAttackDirection;
            return Vector2.Dot(LastAttackDirection, direction) + 0.0001f >= minimumDot;
        }

        /// <summary>
        /// 내려치기(골렘). 바라보는 방향(마우스 조준이면 커서 방향, 8방향으로 맞춤)으로 내리치면 플레이어 바로 앞 원 안의 모든 적에게 한 번씩 피해를 준다.
        /// 원 반지름은 사거리의 절반, 중심은 플레이어에서 그 반지름만큼 앞이다(원 뒤쪽 끝이 플레이어 발밑에 닿는다).
        /// 자동 공격은 원 안에 적이 있을 때만 내려치고, 마우스 조준은 허공에 내려쳐도 쿨타임이 돈다.
        /// </summary>
        private bool TryCircleArea(BodyDefinition body, bool aimed = false)
        {
            var origin = (Vector2)transform.position;
            var aim = aimed ? LastAttackDirection : FacingDirection();
            float angle = PlayerSpriteAnimator.DirectionIndex(aim) * 45f * Mathf.Deg2Rad;
            LastAttackDirection = new Vector2(-Mathf.Sin(angle), -Mathf.Cos(angle));
            float radius = body.AttackRange * 0.5f;
            var impactPoint = origin + LastAttackDirection * radius;
            CollectCandidates(radius, impactPoint);
            if (!aimed && candidates.Count == 0)
            {
                return false;
            }

            int hitCount = 0;
            var damage = new DamageInfo(ResolveAttackDamage(body.AttackDamage), gameObject, ImpactStyle.Heavy);
            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (candidate.Damageable.IsAlive && candidate.Damageable.TryTakeDamage(damage))
                {
                    hitCount++;
                }
            }

            return CompleteAttack(body, hitCount, aimed, impactPoint);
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
        private bool CompleteAttack(BodyDefinition body, int hitCount, bool alwaysComplete = false, Vector2? impactPoint = null)
        {
            // 마우스 조준(alwaysComplete)은 허공에 휘둘러도 연출과 쿨타임이 돈다.
            if (hitCount == 0 && !alwaysComplete)
            {
                return false;
            }

            LastHitCount = hitCount;
            nextAttackAt = Time.time + body.AttackIntervalSeconds;
            AttackPerformed?.Invoke(new PlayerBasicAttackInfo(body, LastAttackDirection, hitCount, impactPoint));
            return true;
        }

        /// <summary>
        /// 암살자 기본 공격. 투사체 발사기(PlayerProjectileLauncher)가 있으면 사거리 안 가장 가까운 적 1명에게 표창을 던지고(#260),
        /// 발사기가 없는 씬(진단용)에서는 기존대로 그 대상을 바로 찌른다. 방향은 그 대상을 바라본다.
        /// </summary>
        private bool TryStab(BodyDefinition body, bool aimed = false)
        {
            if (projectileLauncher == null) projectileLauncher = GetComponent<PlayerProjectileLauncher>();
            return projectileLauncher != null ? TryThrowShuriken(body, aimed) : TryStabNearest(body);
        }

        private bool TryStabNearest(BodyDefinition body)
        {
            CollectCandidates(body.AttackRange);
            if (candidates.Count == 0)
            {
                return false;
            }

            var target = AimAtNearestCandidate((Vector2)transform.position);
            var damage = new DamageInfo(ResolveAttackDamage(body.AttackDamage), gameObject, ImpactStyle.Pierce);
            int hitCount = target.Damageable.IsAlive && target.Damageable.TryTakeDamage(damage) ? 1 : 0;
            return CompleteAttack(body, hitCount);
        }

        private void CollectCandidates(float range) => CollectCandidates(range, (Vector2)transform.position);

        /// <summary>center를 중심으로 range 안의 적을 모은다. 거리는 항상 플레이어 위치 기준이다.</summary>
        private void CollectCandidates(float range, Vector2 center)
        {
            ClearQueryState();

            var filter = new ContactFilter2D
            {
                useTriggers = true,
                useLayerMask = true,
                layerMask = targetLayers
            };

            var origin = (Vector2)transform.position;
            Physics2D.OverlapCircle(center, range, filter, overlaps);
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

        /// <summary>
        /// 기본 공격 피해 배율(#293, 제안, 팀 합의 대기). Player에 붙은 <see cref="IPlayerAttackModifier"/>의 배율을 곱한다.
        /// modifier가 없거나 배율이 0 이하·NaN이면 1이라 기존 피해와 같다. 참조만 캐시하고 값은 공격마다 읽는다.
        /// </summary>
        private float ResolveAttackDamage(float baseDamage, bool includeStack = true)
        {
            // 빙의 스택 배율(#424 후속)은 IPlayerAttackModifier와 별개로 곱한다. 스택이 없으면 1이라 기존 피해와 같다.
            if (includeStack)
            {
                baseDamage = StackAttackRules.Apply(baseDamage, ResolveStackMultiplier());
            }

            if (!attackModifierResolved)
            {
                attackModifier = GetComponent<IPlayerAttackModifier>();
                attackModifierResolved = true;
            }

            // 캐시된 컴포넌트가 파괴됐으면(Unity null) 없는 것으로 본다.
            if (attackModifier is UnityEngine.Object unityObject && unityObject == null)
            {
                attackModifier = null;
            }

            return PlayerAttackModifierRules.Apply(baseDamage, attackModifier != null ? attackModifier.AttackMultiplier : 1f);
        }

        /// <summary>현재 육체의 빙의 스택 공격력 배율. 적용을 끄거나 PossessionStacks가 없으면 1. 참조만 캐시하고 값은 공격마다 읽는다.</summary>
        private float ResolveStackMultiplier()
        {
            if (!applyPossessionStackMultiplier)
            {
                return 1f;
            }

            if (possessionStacks == null)
            {
                // PossessionSystem이 나중에 붙일 수 있어 없으면 공격마다 다시 찾는다. 파괴된 참조도 Unity null이라 여기서 다시 찾는다.
                TryGetComponent(out possessionStacks);
            }

            return possessionStacks != null ? possessionStacks.CurrentAttackMultiplier : 1f;
        }

        /// <summary>캐시한 modifier 참조를 버리고 다음 공격 때 다시 찾는다. 런타임에 modifier를 붙이거나 뗀 뒤 호출한다.</summary>
        public void RefreshAttackModifier()
        {
            attackModifier = null;
            attackModifierResolved = false;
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
            RefreshAttackModifier();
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
