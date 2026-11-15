using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>One initial strike followed by nearest, previously unhit recipients.</summary>
    [DisallowMultipleComponent]
    public sealed class MageChainLightningSkill : AutoSkillBehaviour
    {
        [Header("Optional visual (temporary presentation values)")]
        [SerializeField, Tooltip("Exclusive world-space line for this skill; no gameplay dependency.")]
        private LineRenderer lightningLine;
        [SerializeField, Min(0.01f)] private float visualDuration = 0.12f;
        [SerializeField, Tooltip("Horizontal bolt drawn along each strike segment; no gameplay dependency.")]
        private Sprite boltSprite;
        [SerializeField, Min(0.01f)] private float boltVisualDuration = 0.25f;
        [SerializeField, Min(0.01f)] private float boltVisualThickness = 1f;
        private readonly SkillSpriteEffects effects = new SkillSpriteEffects();
        public int EffectVisualCount => effects.Count;

        private readonly List<SkillTarget> candidates = new List<SkillTarget>();
        private readonly HashSet<int> struck = new HashSet<int>();
        private readonly List<Vector3> points = new List<Vector3>();
        private float visualRemaining;

        protected override void Cast(int level)
        {
            if (!TryRead(level, "damage", out var damage) || damage <= 0f
                || !TryRead(level, "search_radius", out var searchRadius) || searchRadius <= 0f
                || !TryRead(level, "jump_distance", out var jumpDistance) || jumpDistance <= 0f
                || !TryRead(level, "jump_count", out var jumpCount)
                || jumpCount < 0f || jumpCount > 64f || jumpCount != Mathf.Floor(jumpCount)
                || !TryRead(level, "jump_damage_multiplier", out var multiplier)
                || multiplier <= 0f || multiplier > 1f)
                return;

            var version = RuntimeVersion;
            var origin = (Vector2)Source.transform.position;
            var center = origin;
            var hasArea = Source.TryGetPlayableArea(out var area);
            struck.Clear();
            points.Clear();
            points.Add(Source.transform.position);
            ClearVisual();
            // jump_count counts transfers AFTER the initial strike. The cap protects
            // malformed editable data; the supplied Lv1~5 profile uses 2~6 transfers.
            for (var strike = 0; strike <= (int)jumpCount; strike++)
            {
                if (!CanContinueCast(version)) return;
                SkillTargetQuery.Collect(center, strike == 0 ? searchRadius : jumpDistance,
                    TargetLayers, Source.transform, candidates);
                var next = default(SkillTarget);
                foreach (var candidate in candidates)
                {
                    if (candidate.IsValid && (!hasArea || Inside(area, candidate.Position))
                        && !struck.Contains(candidate.Component.GetInstanceID()))
                    {
                        next = candidate;
                        break;
                    }
                }
                if (!next.IsValid) break;
                ReportSound(next.Position, strike > 0);
                struck.Add(next.Component.GetInstanceID());
                center = next.Position;
                var point = new Vector3(center.x, center.y, Source.transform.position.z);
                next.Damageable.TryTakeDamage(new DamageInfo(damage, Source.gameObject));
                // Damage handlers can reset the run, remove the skill, or destroy this
                // component. Never continue a captured chain into that new state.
                if (this == null || !CanContinueCast(version)) return;
                DrawBolt(points[points.Count - 1], point);
                points.Add(point);
                damage *= multiplier;
            }
            if (points.Count > 1 && lightningLine != null)
            {
                lightningLine.useWorldSpace = true;
                lightningLine.positionCount = points.Count;
                for (var i = 0; i < points.Count; i++) lightningLine.SetPosition(i, points[i]);
                lightningLine.enabled = true;
                visualRemaining = FinitePositive(visualDuration) ? visualDuration : 0.12f;
            }
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            effects.Advance(deltaTime);
            if (visualRemaining <= 0f) return;
            visualRemaining = Mathf.Max(0f, visualRemaining - deltaTime);
            if (visualRemaining == 0f) ClearVisual();
        }

        protected override void ClearEffects()
        {
            struck.Clear();
            candidates.Clear();
            points.Clear();
            ClearVisual();
            effects.Clear();
        }

        private void DrawBolt(Vector2 from, Vector2 to)
        {
            var segment = to - from;
            var length = segment.magnitude;
            if (length < 0.01f) return;
            effects.Spawn(boltSprite, Source.transform, (from + to) * 0.5f, (from + to) * 0.5f, length, length,
                boltVisualDuration, Mathf.Atan2(segment.y, segment.x) * Mathf.Rad2Deg,
                heightMultiplier: boltVisualThickness);
        }

        private void ClearVisual()
        {
            visualRemaining = 0f;
            if (lightningLine == null) return;
            lightningLine.positionCount = 0;
            lightningLine.enabled = false;
        }

        private static bool Inside(Rect area, Vector2 position) => position.x >= area.xMin
            && position.x <= area.xMax && position.y >= area.yMin && position.y <= area.yMax;

        private static bool FinitePositive(float value) => value > 0f
            && !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
