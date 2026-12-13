using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    [DisallowMultipleComponent]
    public sealed class GolemPulseSkill : AutoSkillBehaviour
    {
        [Header("Optional visual (temporary presentation values)")]
        [SerializeField, Tooltip("Exclusive world-space ring renderer; configure its material/width separately.")]
        private LineRenderer pulseRing;
        [SerializeField, Min(0.01f)] private float visualDuration = 0.2f;
        [SerializeField, Tooltip("Expanding shockwave ring sprite; no gameplay dependency.")]
        private Sprite pulseSprite;
        [SerializeField, Min(0.01f)] private float pulseVisualDuration = 0.35f;
        private readonly SkillSpriteEffects effects = new SkillSpriteEffects();
        public int EffectVisualCount => effects.Count;

        private readonly List<SkillTarget> targets = new List<SkillTarget>();
        private int remainingPulses;
        private float pulseElapsed;
        private float pulseInterval;
        private float pulseDamage;
        private float pulseRadius;
        private float knockbackDistance;
        private float visualRemaining;

        protected override void Cast(int level)
        {
            if (remainingPulses > 0) return;
            if (!TryRead(level, "damage", out var damage) || damage <= 0f
                || !TryRead(level, "radius", out var radius) || radius <= 0f
                || !TryRead(level, "pulse_count", out var count) || count < 1f
                || count > 64f || count != Mathf.Floor(count)
                || !TryRead(level, "pulse_interval", out var interval) || interval <= 0f
                || !TryRead(level, "knockback_distance", out var distance) || distance < 0f)
                return;

            // Snapshot once per sequence: a level-up affects the next cast.
            pulseDamage = damage;
            pulseRadius = radius;
            pulseInterval = interval;
            knockbackDistance = distance;
            pulseElapsed = 0f;
            remainingPulses = (int)count - 1;
            Pulse();
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            effects.Advance(deltaTime);
            if (visualRemaining > 0f)
            {
                visualRemaining = Mathf.Max(0f, visualRemaining - deltaTime);
                if (visualRemaining == 0f) ClearVisual();
            }
            if (remainingPulses <= 0) return;
            pulseElapsed += deltaTime;
            if (pulseElapsed < pulseInterval) return;
            // A long frame emits only one repetition and discards catch-up time.
            // The first pulse is created later in Cast, so it never uses old dt.
            pulseElapsed = 0f;
            remainingPulses--;
            Pulse();
        }

        private void Pulse()
        {
            var center = (Vector2)Source.transform.position;
            var radius = pulseRadius;
            var damage = pulseDamage;
            var knockback = knockbackDistance;
            WarnBeforeAttack(center, radius, false, () => ApplyPulse(center, radius, damage, knockback));
        }
        private void ApplyPulse(Vector2 center, float radius, float damage, float knockback)
        {
            ReportSound(center);
            ReportSound(center, true);
            var version = RuntimeVersion;
            var hasArea = Source.TryGetPlayableArea(out var area);
            DrawRing(center, radius);
            effects.Spawn(pulseSprite, Source.transform, center, center, radius * 0.6f, radius * 2f, pulseVisualDuration);
            SkillTargetQuery.Collect(center, radius, TargetLayers, Source.transform, targets);
            for (var i = 0; i < targets.Count; i++)
            {
                if (!IsRuntimeCurrent(version)) return;
                var target = targets[i];
                if (!target.IsValid || (hasArea && !Inside(area, target.Position))) continue;
                var direction = target.Position - center;
                var accepted = target.Damageable.TryTakeDamage(new DamageInfo(damage, Source.gameObject));
                if (this == null || !IsRuntimeCurrent(version)) return;
                if (!accepted || !target.IsValid || knockback <= 0f || direction.sqrMagnitude <= 0.000001f)
                    continue;

                foreach (var behaviour in target.Component.GetComponentsInParent<MonoBehaviour>(false))
                {
                    if (!behaviour.isActiveAndEnabled || !(behaviour is ISkillKnockbackReceiver receiver))
                        continue;
                    receiver.TryKnockback(direction.normalized, knockback);
                    break;
                }
                if (this == null || !IsRuntimeCurrent(version)) return;
            }
        }

        private static bool Inside(Rect area, Vector2 position) => position.x >= area.xMin
            && position.x <= area.xMax && position.y >= area.yMin && position.y <= area.yMax;

        protected override void ClearEffects()
        {
            remainingPulses = 0;
            pulseElapsed = 0f;
            targets.Clear();
            ClearVisual();
            effects.Clear();
        }

        private void DrawRing(Vector2 center, float radius)
        {
            if (pulseRing == null) return;
            pulseRing.useWorldSpace = true;
            pulseRing.loop = true;
            pulseRing.positionCount = 32;
            for (var i = 0; i < pulseRing.positionCount; i++)
            {
                var angle = i * Mathf.PI * 2f / pulseRing.positionCount;
                pulseRing.SetPosition(i, new Vector3(center.x + Mathf.Cos(angle) * radius,
                    center.y + Mathf.Sin(angle) * radius, Source.transform.position.z));
            }
            pulseRing.enabled = true;
            visualRemaining = visualDuration > 0f && !float.IsNaN(visualDuration)
                && !float.IsInfinity(visualDuration) ? visualDuration : 0.2f;
        }

        private void ClearVisual()
        {
            visualRemaining = 0f;
            if (pulseRing == null) return;
            pulseRing.positionCount = 0;
            pulseRing.enabled = false;
        }
    }
}
