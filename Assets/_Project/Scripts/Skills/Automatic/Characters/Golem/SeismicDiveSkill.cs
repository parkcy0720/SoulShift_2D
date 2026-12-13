using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    [DisallowMultipleComponent]
    public sealed class SeismicDiveSkill : GolemAreaSkill
    {
        [SerializeField, Tooltip("ISkillLeapReceiver override. Empty uses the C adapter resolved by the production Source. Refusal causes no landing damage.")]
        private MonoBehaviour leapReceiver;
        private MonoBehaviour runtimeReceiver;
        private readonly List<SkillTarget> candidates = new List<SkillTarget>();
        private ISkillLeapOperation operation;
        private float landingDamage, landingRadius, landingStun;
        [Header("임시 연출값: 피해 판정과 무관")]
        [SerializeField] private Sprite landingSprite;
        [SerializeField, Min(0.01f)] private float landingVisualDuration = 0.4f;
        private readonly SkillSpriteEffects effects = new SkillSpriteEffects();
        public int EffectVisualCount => effects.Count;
        public bool IsLeaping => operation != null;

        public void SetLeapReceiver(MonoBehaviour receiver)
        {
            if (leapReceiver == receiver) return;
            ResetRuntime();
            leapReceiver = receiver;
        }

        protected override void Cast(int level)
        {
            if (operation != null || PendingAttackCount > 0) return;
            runtimeReceiver = leapReceiver != null ? leapReceiver : Source.ResolveLeapReceiver();
            if (runtimeReceiver == null || !runtimeReceiver.isActiveAndEnabled
                || !(runtimeReceiver is ISkillLeapReceiver receiver)) return;
            if (!TryRead(level, "damage", out var damage) || damage <= 0f
                || !TryRead(level, "range", out var range) || range <= 0f
                || !TryRead(level, "radius", out var radius) || radius <= 0f
                || !TryRead(level, "stun_duration", out var stun) || stun < 0f) return;
            var origin = (Vector2)Source.transform.position;
            if (!IsInsidePlayableArea(origin)) return;
            var version = RuntimeVersion;
            var hasArea = Source.TryGetPlayableArea(out var area);
            SkillTargetQuery.Collect(origin, range, TargetLayers, Source.transform, candidates);
            foreach (var target in candidates)
            {
                if (!CanContinueCast(version)) return;
                if (!target.IsValid || (hasArea && !Inside(area, target.Position))
                    || (target.Position - origin).sqrMagnitude > range * range) continue;
                var destination = target.Position;
                if (receiver is ISkillLeapDestinationResolver planner
                    && !planner.TryResolveLeapDestination(destination, out destination)) return;
                WarnBeforeAttack(destination, radius, true, () => BeginLeap(receiver, destination, damage, radius, stun));
                return;
            }
        }
        private void BeginLeap(ISkillLeapReceiver receiver, Vector2 destination, float damage, float radius, float stun)
        {
            var version = RuntimeVersion;
            if (runtimeReceiver == null || !runtimeReceiver.isActiveAndEnabled || !Source.CanMaintainWarning) return;
            if (receiver is ISkillLeapDestinationResolver planner
                && (!planner.TryResolveLeapDestination(destination, out var planned)
                    || Vector2.Distance(planned, destination) > .03f)) return;
            var accepted = receiver.TryBeginLeap(destination, out var requestedOperation);
            if (this == null || !IsRuntimeCurrent(version))
            {
                requestedOperation?.Cancel();
                return;
            }
            if (!accepted || requestedOperation == null)
            {
                requestedOperation?.Cancel();
                return;
            }
            operation = requestedOperation;
            ReportSound(Source.transform.position);
            landingDamage = damage;
            landingRadius = radius;
            landingStun = stun;
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            effects.Advance(deltaTime);
            if (operation == null) return;
            if (runtimeReceiver == null || !runtimeReceiver.isActiveAndEnabled)
            {
                CancelLeap();
                return;
            }
            var version = RuntimeVersion;
            var current = operation;
            var progress = current.Advance(deltaTime, out var center);
            if (this == null || !IsRuntimeCurrent(version) || !ReferenceEquals(current, operation)) return;
            if (progress == SkillLeapProgress.Pending) return;
            operation = null;
            if (progress != SkillLeapProgress.Landed) { current.Cancel(); return; }
            if (!Finite(center.x) || !Finite(center.y) || !IsInsidePlayableArea(center)) return;
            effects.Spawn(landingSprite, Source.transform, center, center, landingRadius * 1.2f, landingRadius * 2f,
                landingVisualDuration);
            ReportSound(center, true);
            Impact(center, landingDamage, landingRadius, landingStun);
        }

        protected override void ClearEffects()
        {
            CancelLeap();
            candidates.Clear();
            effects.Clear();
            base.ClearEffects();
        }

        private void CancelLeap()
        {
            var previous = operation;
            operation = null;
            previous?.Cancel();
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
