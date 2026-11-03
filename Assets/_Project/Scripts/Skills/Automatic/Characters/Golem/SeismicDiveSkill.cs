using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    [DisallowMultipleComponent]
    public sealed class SeismicDiveSkill : GolemAreaSkill
    {
        [SerializeField, Tooltip("A/B-owned movement adapter implementing ISkillLeapReceiver. Missing/refused requests cause no landing damage.")]
        private MonoBehaviour leapReceiver;
        private readonly List<SkillTarget> candidates = new List<SkillTarget>();
        private ISkillLeapOperation operation;
        private float landingDamage, landingRadius, landingStun;
        public bool IsLeaping => operation != null;

        public void SetLeapReceiver(MonoBehaviour receiver)
        {
            if (leapReceiver == receiver) return;
            ResetRuntime();
            leapReceiver = receiver;
        }

        protected override void Cast(int level)
        {
            if (operation != null || leapReceiver == null || !leapReceiver.isActiveAndEnabled
                || !(leapReceiver is ISkillLeapReceiver receiver)) return;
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
                if (!IsRuntimeCurrent(version)) return;
                if (!target.IsValid || (hasArea && !Inside(area, target.Position))
                    || (target.Position - origin).sqrMagnitude > range * range) continue;
                var accepted = receiver.TryBeginLeap(target.Position, out var requestedOperation);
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
                landingDamage = damage;
                landingRadius = radius;
                landingStun = stun;
                return;
            }
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (operation == null) return;
            if (leapReceiver == null || !leapReceiver.isActiveAndEnabled)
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
            Impact(center, landingDamage, landingRadius, landingStun);
        }

        protected override void ClearEffects()
        {
            CancelLeap();
            candidates.Clear();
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
