using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// Stationary fields snapshot cast-time data and tick every configured interval.
    /// Enemy casters place fields on nearby targets; the player places one at its own position (#429).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MageFrostFieldSkill : AutoSkillBehaviour
    {
        [Header("Optional temporary presentation")]
        [SerializeField] private Sprite fieldSprite;
        [SerializeField] private Color fieldColor = new Color(0.4f, 0.8f, 1f, 0.35f);
        [Tooltip("지대 그림의 그리기 순서. 캐릭터(0)보다 낮아야 바닥에 깔려 캐릭터를 가리지 않는다. 바닥 타일보다는 높게(타일 -100대) 둔다.")]
        [SerializeField] private int fieldSortingOrder = -20;
        private readonly List<Field> fields = new List<Field>();
        private readonly List<SkillTarget> candidates = new List<SkillTarget>();
        private readonly List<SkillTarget> hits = new List<SkillTarget>();
        private readonly List<MonoBehaviour> receivers = new List<MonoBehaviour>();
        public int ActiveFieldCount => fields.Count;
        public Vector2 GetFieldPosition(int index) => fields[index].Position;

        protected override void Cast(int level)
        {
            if (!TryRead(level, "damage", out var damage) || !MageEffectUtility.Positive(damage)
                || !TryRead(level, "radius", out var radius) || !MageEffectUtility.Positive(radius)
                || !TryRead(level, "duration", out var duration) || !MageEffectUtility.Positive(duration)
                || !TryRead(level, "tick_interval", out var tick) || !MageEffectUtility.Positive(tick)
                || !TryRead(level, "slow_fraction", out var slow) || slow < 0f || slow > 1f) return;
            var hasArea = Source.TryGetPlayableArea(out var area);
            if (!Source.IsEnemyCaster)
            {
                // Player (#429): one field fixed at the caster position at cast time, even with no enemy nearby.
                // Growth is radius only, so field_count/search_radius are not read.
                var origin = (Vector2)Source.transform.position;
                if (hasArea && !MageEffectUtility.Inside(area, origin)) return;
                AddField(origin, damage, radius, duration, tick, slow);
                return;
            }
            if (!TryRead(level, "search_radius", out var search) || !MageEffectUtility.Positive(search)
                || !TryRead(level, "field_count", out var count) || !MageEffectUtility.Count(count)) return;
            SkillTargetQuery.Collect(Source.transform.position, search, TargetLayers, Source.transform, candidates);
            var added = 0;
            for (var i = 0; i < candidates.Count && added < (int)count; i++)
            {
                var target = candidates[i];
                if (!target.IsValid || (hasArea && !MageEffectUtility.Inside(area, target.Position))) continue;
                AddField(target.Position, damage, radius, duration, tick, slow);
                added++;
            }
        }

        private void AddField(Vector2 position, float damage, float radius, float duration, float tick, float slow)
        {
            var field = new Field { Position = position, Remaining = duration, TickRemaining = tick,
                TickInterval = tick, Damage = damage, Radius = radius, SpeedMultiplier = 1f - slow };
            WarnBeforeAttack(field.Position, radius, false, () =>
            {
                field.Visual = MageEffectUtility.Visual("Skill Frost Field", fieldSprite, field.Position,
                    radius * 2f, fieldColor, Source.transform, fieldSortingOrder);
                fields.Add(field);
                ReportSound(field.Position);
            });
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            var version = RuntimeVersion;
            var hasArea = Source.TryGetPlayableArea(out var area);
            for (var i = fields.Count - 1; i >= 0; i--)
            {
                var field = fields[i];
                var remainingStep = Mathf.Min(deltaTime, field.Remaining);
                while (remainingStep >= field.TickRemaining)
                {
                    var step = field.TickRemaining;
                    remainingStep -= step;
                    field.Remaining = Mathf.Max(0f, field.Remaining - step);
                    field.TickRemaining = field.TickInterval;
                    // Catch-up ticks occurred earlier within this frame. A foreign status
                    // timer starts now, so subtract the frame time after this tick; never
                    // revive a historical slow window after the field has expired.
                    var slowSeconds = Mathf.Min(field.TickInterval, field.Remaining) - remainingStep;
                    SkillTargetQuery.Collect(field.Position, field.Radius, TargetLayers, Source.transform, hits);
                    for (var h = 0; h < hits.Count; h++)
                    {
                        var hit = hits[h];
                        if (!hit.IsValid || (hasArea && !MageEffectUtility.Inside(area, hit.Position))) continue;
                        var accepted = hit.Damageable.TryTakeDamage(new DamageInfo(field.Damage, Source.gameObject));
                        if (this == null || !IsRuntimeCurrent(version)) return;
                        if (accepted) ReportSound(field.Position, true);
                        if (!accepted || !hit.IsValid || slowSeconds <= 0f) continue;
                        receivers.Clear();
                        hit.Component.GetComponentsInParent(false, receivers);
                        for (var r = 0; r < receivers.Count; r++)
                        {
                            var receiver = receivers[r];
                            if (receiver == null || !receiver.isActiveAndEnabled || !(receiver is ISkillSlowReceiver slow)) continue;
                            slow.TryApplySkillSlow(field.SpeedMultiplier, slowSeconds, Source.gameObject);
                            if (this == null || !IsRuntimeCurrent(version)) return;
                            break;
                        }
                    }
                }
                field.Remaining = Mathf.Max(0f, field.Remaining - remainingStep);
                field.TickRemaining -= remainingStep;
                if (field.Remaining <= 0f) Remove(i);
            }
        }

        protected override void ClearEffects()
        {
            for (var i = fields.Count - 1; i >= 0; i--) Remove(i);
            candidates.Clear(); hits.Clear(); receivers.Clear();
        }
        private void Remove(int index)
        {
            var visual = fields[index].Visual;
            fields.RemoveAt(index);
            MageEffectUtility.RemoveVisual(visual);
        }
        private sealed class Field
        {
            public Vector2 Position;
            public float Remaining, TickRemaining, TickInterval, Damage, Radius, SpeedMultiplier;
            public GameObject Visual;
        }
    }
}
