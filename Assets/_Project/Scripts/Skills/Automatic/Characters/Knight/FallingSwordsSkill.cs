using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;
using UnityEngine.Serialization;

namespace SoulShift.Skills.Automatic
{
    /// <summary>낙검의 비. Select distinct centers first, then apply one area hit per sword.</summary>
    [DisallowMultipleComponent]
    public sealed class FallingSwordsSkill : AutoSkillBehaviour
    {
        private readonly List<SkillTarget> candidates = new List<SkillTarget>();
        private readonly List<SkillTarget> hits = new List<SkillTarget>();
        private readonly List<Vector2> centers = new List<Vector2>();
        private readonly SkillSpriteEffects effects = new SkillSpriteEffects();
        [Header("임시 연출값: 피해 판정과 무관")]
        [SerializeField] private Sprite swordSprite;
        [SerializeField, Min(0.01f)] private float swordVisualSize = 1.2f;
        [SerializeField, Min(0.01f), Tooltip("Impact burst shown on the damage frame grows to this multiple of the sword size.")]
        private float impactScale = 1.3f;
        [SerializeField, Min(0.01f), FormerlySerializedAs("dropDuration")] private float impactDuration = 0.25f;
        public int EffectVisualCount => effects.Count;

        protected override void Cast(int level)
        {
            if (!TryRead(level, "damage", out var damage) || damage <= 0f
                || !TryRead(level, "search_radius", out var search) || search <= 0f
                || !TryRead(level, "radius", out var radius) || radius <= 0f
                || !TryRead(level, "count", out var count) || count < 1 || count > 4 || count != Mathf.Floor(count)) return;
            var version = RuntimeVersion;
            var owner = Source.transform;
            var bounded = Source.TryGetPlayableArea(out var area);
            SkillTargetQuery.Collect(owner.position, search, TargetLayers, owner, candidates);
            centers.Clear();
            foreach (var target in candidates)
            {
                if (!target.IsValid || (bounded && !Inside(area, target.Position))) continue;
                centers.Add(target.Position);
                if (centers.Count >= count) break;
            }
            candidates.Clear();
            // Each center is a separate sword; overlapping areas can hit the same recipient again.
            for (var i = 0; i < centers.Count && CanContinueCast(version); i++)
            {
                var center = centers[i];
                WarnBeforeAttack(center, radius, true, () => Hit(center, radius, damage));
            }
            hits.Clear(); centers.Clear();
        }
        private void Hit(Vector2 center, float radius, float damage)
        {
            ReportSound(center);
            ReportSound(center, true);
            var version = RuntimeVersion;
            var owner = Source.transform;
            var bounded = Source.TryGetPlayableArea(out var area);
            // Damage lands on this frame, so the sword appears already at the impact point.
            // 그림이 판정 원(지름 = radius*2)보다 작지 않도록, 낙검은 반지름 이상, 착탄 섬광은 판정 지름 이상으로 키운다.
            var swordSize = Mathf.Max(swordVisualSize, radius);
            effects.Spawn(swordSprite, owner, center, center,
                swordSize, Mathf.Max(swordSize * impactScale, radius * 2f), impactDuration);
            SkillTargetQuery.Collect(center, radius, TargetLayers, owner, hits);
            for (var j = 0; j < hits.Count && IsRuntimeCurrent(version)
                && (Source.IsEnemyCaster ? Source.CanMaintainWarning : Source.CanStartNewCast); j++)
            {
                var target = hits[j];
                if (target.IsValid && (!bounded || Inside(area, target.Position)))
                    target.Damageable.TryTakeDamage(new DamageInfo(damage, owner.gameObject));
            }
            hits.Clear();
        }

        protected override void AdvanceEffects(float deltaTime) => effects.Advance(deltaTime);
        protected override void ClearEffects() { candidates.Clear(); hits.Clear(); centers.Clear(); effects.Clear(); }
        private static bool Inside(Rect area, Vector2 p) => p.x >= area.xMin && p.x <= area.xMax
            && p.y >= area.yMin && p.y <= area.yMax;
    }
}
