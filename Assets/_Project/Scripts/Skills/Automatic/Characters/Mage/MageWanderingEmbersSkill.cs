using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Finite-lived homing embers. Motion tuning is editable pending balance confirmation.</summary>
    [DisallowMultipleComponent]
    public sealed class MageWanderingEmbersSkill : AutoSkillBehaviour
    {
        [Header("Temporary movement tuning (not specified in game rules)")]
        [SerializeField, Min(0.01f)] private float searchRadius = 5f;
        [SerializeField, Min(0.01f)] private float moveSpeed = 3f;
        [SerializeField, Min(0.01f)] private float contactRadius = 0.2f;
        [SerializeField, Min(0.01f)] private float wanderRadius = 0.75f;
        [SerializeField, Min(0.01f)] private float wanderDegreesPerSecond = 90f;
        [Header("Optional temporary presentation")]
        [SerializeField] private Sprite emberSprite;
        [SerializeField] private Color emberColor = new Color(1f, 0.45f, 0.1f);
        [SerializeField, Min(0f), Tooltip("임시 연출값: 불씨 이미지 지름(유닛). 0이면 접촉 지름과 같습니다. 피해 판정에는 영향이 없습니다.")]
        private float emberVisualSize;
        [SerializeField] private Sprite explosionSprite;
        [SerializeField, Min(0.01f)] private float explosionVisualDuration = 0.35f;
        private readonly SkillSpriteEffects explosions = new SkillSpriteEffects();
        private readonly List<Ember> embers = new List<Ember>();
        private readonly List<SkillTarget> candidates = new List<SkillTarget>();
        private readonly List<SkillTarget> hits = new List<SkillTarget>();
        private readonly List<RaycastHit2D> boundaryHits = new List<RaycastHit2D>();
        private int boundaryMask;
        public int ActiveEmberCount => embers.Count;
        public Vector2 GetEmberPosition(int index) => embers[index].Position;

        protected override void Awake()
        {
            base.Awake();
            boundaryMask = LayerMask.GetMask("MapBoundary");
        }
        protected override void Cast(int level)
        {
            if (!TryRead(level, "damage", out var damage) || !MageEffectUtility.Positive(damage)
                || !TryRead(level, "ember_count", out var count) || !MageEffectUtility.Count(count)
                || !TryRead(level, "radius", out var radius) || !MageEffectUtility.Positive(radius)
                || !TryRead(level, "lifetime", out var lifetime) || !MageEffectUtility.Positive(lifetime)
                || !ValidTuning()) return;
            var origin = (Vector2)Source.transform.position;
            var hasArea = Source.TryGetPlayableArea(out var area);
            if (hasArea && !MageEffectUtility.Inside(area, origin)) return;
            for (var i = 0; i < (int)count; i++)
            {
                var ember = new Ember { Position = origin, Anchor = origin, Remaining = lifetime,
                    Damage = damage, Radius = radius, Angle = 360f * i / count };
                ember.Visual = MageEffectUtility.Visual("Skill Wandering Ember", emberSprite, origin,
                    emberVisualSize > 0f ? emberVisualSize : contactRadius * 2f, emberColor, Source.transform);
                embers.Add(ember);
                ReportSound(origin);
            }
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (!ValidTuning()) { ClearEffects(); return; }
            explosions.Advance(deltaTime);
            var version = RuntimeVersion;
            var hasArea = Source.TryGetPlayableArea(out var area);
            for (var i = embers.Count - 1; i >= 0; i--)
            {
                var ember = embers[i];
                if (hasArea && !MageEffectUtility.Inside(area, ember.Position)) { Remove(i); continue; }
                var step = Mathf.Min(deltaTime, ember.Remaining);
                SkillTargetQuery.Collect(ember.Position, searchRadius, TargetLayers, Source.transform, candidates);
                var target = default(SkillTarget);
                for (var c = 0; c < candidates.Count; c++)
                {
                    var candidate = candidates[c];
                    if (candidate.IsValid && (!hasArea || MageEffectUtility.Inside(area, candidate.Position)))
                    { target = candidate; break; }
                }
                var destination = target.IsValid ? target.Position : Wander(ember, step);
                var next = Vector2.MoveTowards(ember.Position, destination, moveSpeed * step);
                var travel = next - ember.Position;
                var distance = travel.magnitude;
                var direction = distance > 0f ? travel / distance : Vector2.right;
                var allowed = BoundaryDistance(ember.Position, direction, distance, hasArea, area);
                var reachedBoundary = allowed <= distance;
                var travelDistance = Mathf.Min(distance, allowed);
                var explode = false;
                var explosion = ember.Position;
                // A swept circle prevents tunnelling through targets on a long frame.
                SkillTargetQuery.CollectAlong(ember.Position, direction, travelDistance, contactRadius,
                    TargetLayers, Source.transform, hits);
                for (var h = 0; h < hits.Count; h++)
                {
                    var hit = hits[h];
                    if (!hit.IsValid || (hasArea && !MageEffectUtility.Inside(area, hit.Position))) continue;
                    var projection = Vector2.Dot(hit.Position - ember.Position, direction);
                    if (projection > allowed) continue;
                    explosion = ember.Position + direction * Mathf.Clamp(projection, 0f, travelDistance);
                    explode = true;
                    break;
                }
                if (explode)
                {
                    var damage = ember.Damage;
                    var radius = ember.Radius;
                    Remove(i); // Consume before invoking foreign damage/reset callbacks.
                    WarnBeforeAttack(explosion, radius, false, () => Explode(explosion, radius, damage));
                    if (this == null || !IsRuntimeCurrent(version)) return;
                    continue;
                }
                ember.Position += direction * travelDistance;
                ember.Remaining = Mathf.Max(0f, ember.Remaining - step);
                if (reachedBoundary || ember.Remaining <= 0f) { Remove(i); continue; }
                if (ember.Visual != null)
                    ember.Visual.transform.position = new Vector3(ember.Position.x, ember.Position.y, Source.transform.position.z);
            }
        }

        private void Explode(Vector2 center, float radius, float damage)
        {
            ReportSound(center, true);
            var version = RuntimeVersion;
            var hasArea = Source.TryGetPlayableArea(out var area);
            explosions.Spawn(explosionSprite, Source.transform, center, center,
                radius * 1.35f, radius * 2f, explosionVisualDuration);
            SkillTargetQuery.Collect(center, radius, TargetLayers, Source.transform, hits);
            for (var h = 0; h < hits.Count; h++)
            {
                var hit = hits[h];
                if (!hit.IsValid || (hasArea && !MageEffectUtility.Inside(area, hit.Position))) continue;
                hit.Damageable.TryTakeDamage(new DamageInfo(damage, Source.gameObject));
                if (this == null || !IsRuntimeCurrent(version)) return;
            }
        }
        private Vector2 Wander(Ember ember, float step)
        {
            ember.Angle = Mathf.Repeat(ember.Angle + wanderDegreesPerSecond * step, 360f);
            var angle = ember.Angle * Mathf.Deg2Rad;
            return ember.Anchor + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * wanderRadius;
        }
        private float BoundaryDistance(Vector2 from, Vector2 direction, float travel, bool hasArea, Rect area)
        {
            var limit = float.MaxValue;
            if (hasArea)
            {
                if (!MageEffectUtility.Inside(area, from)) return 0f;
                limit = Mathf.Min(Axis(from.x, direction.x, area.xMin, area.xMax),
                    Axis(from.y, direction.y, area.yMin, area.yMax));
            }
            if (boundaryMask != 0)
            {
                Physics2D.Raycast(from, direction, new ContactFilter2D { useTriggers = true,
                    useLayerMask = true, layerMask = boundaryMask }, boundaryHits, Mathf.Min(travel, limit));
                for (var i = 0; i < boundaryHits.Count; i++)
                    if (boundaryHits[i].collider != null && boundaryHits[i].collider.gameObject.scene == Source.gameObject.scene)
                        limit = Mathf.Min(limit, boundaryHits[i].distance);
                boundaryHits.Clear();
            }
            return limit;
        }
        private static float Axis(float p, float d, float min, float max) => d > 0f ? (max - p) / d
            : d < 0f ? (min - p) / d : float.MaxValue;
        private bool ValidTuning() => MageEffectUtility.Positive(searchRadius) && MageEffectUtility.Positive(moveSpeed)
            && MageEffectUtility.Positive(contactRadius) && MageEffectUtility.Positive(wanderRadius)
            && MageEffectUtility.Positive(wanderDegreesPerSecond);
        protected override void ClearEffects()
        {
            explosions.Clear();
            for (var i = embers.Count - 1; i >= 0; i--) Remove(i);
            candidates.Clear(); hits.Clear(); boundaryHits.Clear();
        }
        private void Remove(int index)
        {
            var visual = embers[index].Visual;
            embers.RemoveAt(index);
            MageEffectUtility.RemoveVisual(visual);
        }
        private sealed class Ember
        {
            public Vector2 Position, Anchor;
            public float Remaining, Damage, Radius, Angle;
            public GameObject Visual;
        }
    }
}
