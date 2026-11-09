using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Throws at captured target locations; only the landing area applies damage.</summary>
    [DisallowMultipleComponent]
    public sealed class BoulderThrowSkill : GolemAreaSkill
    {
        [Header("Temporary flight timing")]
        [SerializeField, Min(0.01f), Tooltip("Flight time is not specified by the design; seconds of simulated PLAY time.")]
        private float flightDuration = 0.4f;
        [Header("임시 연출값: 피해 판정과 무관")]
        [SerializeField] private Sprite boulderSprite;
        [SerializeField, Min(0.01f)] private float boulderVisualSize = 0.8f;
        [SerializeField, Min(0f)] private float arcHeight = 1f;
        [SerializeField, Min(0.01f), Tooltip("Impact burst shown on the damage frame grows to this multiple of the boulder size.")]
        private float impactScale = 1.4f;
        [SerializeField, Min(0.01f), FormerlySerializedAs("enemyDropDuration")] private float impactDuration = 0.2f;
        private readonly SkillSpriteEffects effects = new SkillSpriteEffects();
        public int EffectVisualCount => effects.Count;

        private readonly List<SkillTarget> candidates = new List<SkillTarget>();
        private readonly List<Vector2> centers = new List<Vector2>();
        private readonly List<Flight> flights = new List<Flight>();
        private readonly List<RaycastHit2D> boundaryHits = new List<RaycastHit2D>();
        private int boundaryMask = -1;
        public int ActiveBoulderCount => flights.Count;

        protected override void Cast(int level)
        {
            if (!TryRead(level, "damage", out var damage) || damage <= 0f
                || !TryRead(level, "range", out var range) || range <= 0f
                || !TryRead(level, "radius", out var radius) || radius <= 0f
                || !TryRead(level, "boulder_count", out var count) || count < 1f || count > 64f
                || count != Mathf.Floor(count) || !Finite(flightDuration) || flightDuration <= 0f) return;
            var origin = (Vector2)Source.transform.position;
            if (!IsInsidePlayableArea(origin)) return;
            var version = RuntimeVersion;
            var hasArea = Source.TryGetPlayableArea(out var area);
            SkillTargetQuery.Collect(origin, range, TargetLayers, Source.transform, candidates);
            centers.Clear();
            foreach (var target in candidates)
            {
                if (!CanContinueCast(version)) return;
                if (target.IsValid && (!hasArea || Inside(area, target.Position))
                    && (target.Position - origin).sqrMagnitude <= range * range) centers.Add(target.Position);
            }
            if (centers.Count == 0) return;
            var throws = Mathf.Min((int)count, centers.Count);
            for (var i = 0; i < throws; i++)
            {
                var center = centers[i];
                if (CrossesBoundary(origin, center)) continue;
                if (Source.IsEnemyCaster)
                    WarnBeforeAttack(center, radius, true, () =>
                    {
                        SpawnImpact(center, radius);
                        Impact(center, damage, radius);
                    });
                else
                {
                    ReportSound(origin);
                    flights.Add(new Flight { Center = center, Remaining = flightDuration,
                        Damage = damage, Radius = radius });
                    var flightSize = Mathf.Max(boulderVisualSize, radius);
                    effects.Spawn(boulderSprite, Source.transform, origin, center, flightSize,
                        flightSize, flightDuration, 0f, arcHeight, false);
                }
            }
        }

        private bool CrossesBoundary(Vector2 origin, Vector2 center)
        {
            if (boundaryMask < 0) boundaryMask = LayerMask.GetMask("MapBoundary");
            if (boundaryMask == 0) return false;
            var offset = center - origin;
            if (offset.sqrMagnitude <= .000001f) return false;
            boundaryHits.Clear();
            Physics2D.CircleCast(origin, .01f, offset.normalized, new ContactFilter2D
            { useTriggers = true, useLayerMask = true, layerMask = boundaryMask },
                boundaryHits, offset.magnitude);
            return boundaryHits.Count > 0;
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            effects.Advance(deltaTime);
            var version = RuntimeVersion;
            for (var i = flights.Count - 1; i >= 0; i--)
            {
                if (!IsRuntimeCurrent(version)) return;
                var flight = flights[i];
                flight.Remaining -= deltaTime;
                if (flight.Remaining > 0f) { flights[i] = flight; continue; }
                // Remove before invoking foreign damage code. Reset can clear all remaining flights.
                flights.RemoveAt(i);
                SpawnImpact(flight.Center, flight.Radius);
                Impact(flight.Center, flight.Damage, flight.Radius);
                if (this == null || !IsRuntimeCurrent(version)) return;
            }
        }

        // Damage lands on this frame, so the boulder appears already at the impact point.
        // 착탄 섬광은 판정 지름(radius*2) 이상으로 그린다. 판정 범위보다 그림이 작아 보이던 문제를 막는다.
        private void SpawnImpact(Vector2 center, float radius)
        {
            ReportSound(center, true);
            var size = Mathf.Max(boulderVisualSize, radius);
            effects.Spawn(boulderSprite, Source.transform, center, center,
                size, Mathf.Max(size * impactScale, radius * 2f), impactDuration);
        }

        protected override void ClearEffects()
        {
            flights.Clear();
            effects.Clear();
            candidates.Clear();
            centers.Clear();
            boundaryHits.Clear();
            base.ClearEffects();
        }

        private struct Flight
        {
            public Vector2 Center;
            public float Remaining, Damage, Radius;
        }
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
