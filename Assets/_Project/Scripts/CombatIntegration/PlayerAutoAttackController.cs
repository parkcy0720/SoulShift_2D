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
    /// 이번 단계에서는 부채꼴 근접 공격만 처리하며 다른 공격 방식은 후속 구현이 확장한다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController))]
    public sealed partial class PlayerAutoAttackController : MonoBehaviour
    {
        [SerializeField] private PlayerStateController player;
        [SerializeField] private LayerMask targetLayers = ~0;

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
            if (player == null || player.Form != PlayerForm.Body || player.IsGameOverRequested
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
            var primary = candidates[0];
            for (int i = 1; i < candidates.Count; i++)
            {
                if (candidates[i].SqrDistance < primary.SqrDistance)
                {
                    primary = candidates[i];
                }
            }

            var primaryOffset = primary.Position - origin;
            LastAttackDirection = primaryOffset.sqrMagnitude > 0.0001f
                ? primaryOffset.normalized
                : Vector2.down;

            float minimumDot = Mathf.Cos(body.AttackArcDegrees * 0.5f * Mathf.Deg2Rad);
            int hitCount = 0;
            var damage = new DamageInfo(body.AttackDamage, gameObject);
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

            if (hitCount == 0)
            {
                return false;
            }

            LastHitCount = hitCount;
            nextAttackAt = Time.time + body.AttackIntervalSeconds;
            AttackPerformed?.Invoke(new PlayerBasicAttackInfo(body, LastAttackDirection, hitCount));
            return true;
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
