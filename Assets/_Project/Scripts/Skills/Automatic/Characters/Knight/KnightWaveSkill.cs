using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>검기 파동: periodically aims piercing waves at the nearest living target.</summary>
    [DisallowMultipleComponent]
    public sealed class KnightWaveSkill : AutoSkillBehaviour
    {
        [Header("기획 미정: Inspector에서 조정할 임시 연출/발사 값")]
        [SerializeField, Min(0.01f)] private float searchRadius = 6f;
        [SerializeField, Min(0.01f)] private float projectileSpeed = 8f;
        [SerializeField, Range(0f, 180f)] private float multishotSpreadDegrees = 20f;
        [SerializeField] private Sprite projectileSprite;
        [SerializeField] private Color projectileColor = Color.cyan;
        [SerializeField, Min(0f), Tooltip("임시 연출값: 이미지 지름(유닛). 0이면 충돌 폭과 같습니다. 피해 판정에는 영향이 없습니다.")]
        private float projectileVisualSize;
        [SerializeField] private int sortingOrder = 10;

        private readonly List<SkillTarget> targets = new List<SkillTarget>();
        private SkillProjectileRunner projectiles;
        public int ActiveProjectileCount => projectiles?.ActiveCount ?? 0;

        protected override void Cast(int level)
        {
            if (!TryRead(level, "damage", out var damage) || damage <= 0f
                || !TryRead(level, "range", out var range) || range <= 0f
                || !TryRead(level, "width", out var width) || width <= 0f
                || !TryRead(level, "count", out var countValue)
                || countValue < 1f || countValue > 3f || countValue != Mathf.Floor(countValue)
                || !Positive(searchRadius) || !Positive(projectileSpeed)
                || float.IsNaN(multishotSpreadDegrees) || float.IsInfinity(multishotSpreadDegrees)) return;

            var version = RuntimeVersion;
            var owner = Source.transform;
            SkillTargetQuery.Collect(owner.position, searchRadius, TargetLayers, owner, targets);
            SkillTarget closest = default;
            var nearest = float.PositiveInfinity;
            foreach (var target in targets)
            {
                if (!target.IsValid) continue;
                var distance = ((Vector2)owner.position - target.Position).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                closest = target;
            }
            targets.Clear();
            if (!CanContinueCast(version) || closest.Component == null) return;
            var direction = closest.Position - (Vector2)owner.position;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.right;
            direction.Normalize();
            if (projectiles == null)
                projectiles = new SkillProjectileRunner(owner, TargetLayers,
                    projectileSprite, projectileColor, sortingOrder,
                    CanContinueEffects, projectileVisualSize, p => ReportSound(p, true));
            var count = (int)countValue;
            for (var i = 0; i < count && CanContinueCast(version); i++)
            {
                // Always preserve the directly aimed wave when the skill levels up.
                // Extra waves use provisional Inspector spread around that center.
                var angle = i == 0 ? 0f : (i == 1 ? 0.5f : -0.5f) * multishotSpreadDegrees;
                var radians = angle * Mathf.Deg2Rad;
                var rotated = new Vector2(direction.x * Mathf.Cos(radians) - direction.y * Mathf.Sin(radians),
                    direction.x * Mathf.Sin(radians) + direction.y * Mathf.Cos(radians));
                ReportSound(owner.position);
                projectiles.Launch(owner.position, rotated, damage, projectileSpeed, range, width, 0);
            }
        }

        protected override void AdvanceEffects(float deltaTime) => projectiles?.Step(deltaTime);
        protected override void ClearEffects()
        {
            projectiles?.Dispose();
            projectiles = null;
            targets.Clear();
        }

        private static bool Positive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
