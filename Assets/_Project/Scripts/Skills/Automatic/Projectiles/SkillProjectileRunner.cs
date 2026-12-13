using System;
using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Range-limited swept projectiles. The owning skill supplies the pause/reset gates.</summary>
    public sealed class SkillProjectileRunner : IDisposable
    {
        private const float MinVisualSize = 0.8f;
        private readonly Transform owner;
        private readonly LayerMask layers;
        private readonly AutoSkillSource source;
        private readonly int boundaryMask;
        private readonly List<RaycastHit2D> boundaryHits = new List<RaycastHit2D>();
        private readonly Sprite sprite;
        private readonly Color color;
        private readonly int sortingOrder;
        private readonly float visualSize;
        private readonly Func<bool> canContinue;
        private readonly Action<Vector2> hitSound;
        private readonly List<Flight> active = new List<Flight>();
        private readonly List<SkillTarget> hits = new List<SkillTarget>();
        private int generation;
        private bool stepping;

        public SkillProjectileRunner(Transform owner, LayerMask targetLayers,
            Sprite sprite = null, Color? color = null, int sortingOrder = 10, Func<bool> canContinue = null,
            float visualSize = 0f, Action<Vector2> hitSound = null)
        {
            this.owner = owner;
            layers = targetLayers;
            boundaryMask = LayerMask.GetMask("MapBoundary");
            source = owner != null ? owner.GetComponent<AutoSkillSource>() : null;
            this.sprite = sprite;
            this.color = color ?? Color.white;
            this.sortingOrder = sortingOrder;
            this.canContinue = canContinue;
            this.hitSound = hitSound;
            // Presentation only: 0 keeps the sprite as wide as the collision diameter.
            this.visualSize = Positive(visualSize) ? visualSize : 0f;
        }

        public int ActiveCount => active.Count;
        public Vector2 GetPosition(int index) => active[index].Position;

        /// <summary>width is the full collision diameter; maxTargets <= 0 means unlimited piercing.</summary>
        public void Launch(Vector2 origin, Vector2 direction, float damage, float speed,
            float range, float width, int maxTargets)
        {
            if (owner == null || !Finite(origin.x) || !Finite(origin.y)
                || !Finite(direction.x) || !Finite(direction.y) || direction.sqrMagnitude < 0.0001f
                || !Positive(damage) || !Positive(speed) || !Positive(range) || !Positive(width)) return;

            var flight = new Flight
            {
                Position = origin, Direction = direction.normalized,
                Damage = damage, Speed = speed, Remaining = range,
                Radius = width * 0.5f, MaxTargets = maxTargets
            };
            if (sprite != null)
            {
                flight.Visual = new GameObject("Skill Projectile");
                if (owner.gameObject.scene.IsValid())
                    SceneManager.MoveGameObjectToScene(flight.Visual, owner.gameObject.scene);
                var visualTransform = flight.Visual.transform;
                visualTransform.position = new Vector3(origin.x, origin.y, owner.position.z);
                visualTransform.rotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(flight.Direction.y, flight.Direction.x) * Mathf.Rad2Deg);
                var renderer = flight.Visual.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.color = color;
                renderer.sortingOrder = sortingOrder;
                var bounds = sprite.bounds.size;
                // 충돌 폭이 좁은 투사체(비수 0.2 등)도 화면에서 보이도록 그림 크기에 하한을 둔다. 판정에는 영향이 없다.
                var size = visualSize > 0f ? visualSize : Mathf.Max(width, MinVisualSize);
                visualTransform.localScale = new Vector3(bounds.x > 0f ? size / bounds.x : 1f,
                    bounds.y > 0f ? size / bounds.y : 1f, 1f);
            }
            active.Add(flight);
        }

        public void Step(float deltaTime)
        {
            if (stepping) return;
            // Owner loss must clear visuals even when a gate already denies simulation.
            if (owner == null) { Clear(); return; }
            if (active.Count == 0 || !Positive(deltaTime) || (canContinue != null && !canContinue())) return;
            stepping = true;
            try
            {
                var version = generation;
                var area = default(Rect);
                var hasArea = source != null && source.TryGetPlayableArea(out area);
                for (var i = active.Count - 1; i >= 0; i--)
                {
                    var flight = active[i];
                    if (flight.MaxTargets > 0 && flight.AcceptedHits >= flight.MaxTargets)
                    {
                        Remove(i);
                        continue;
                    }
                    var travel = Mathf.Min(flight.Remaining, flight.Speed * deltaTime);
                    var boundaryTravel = DistanceToBoundary(flight.Position, flight.Direction, hasArea, area, travel);
                    if (boundaryTravel <= 0f)
                    {
                        Remove(i);
                        continue;
                    }
                    var reachedBoundary = boundaryTravel <= travel;
                    travel = Mathf.Min(travel, boundaryTravel);
                    SkillTargetQuery.CollectAlong(flight.Position, flight.Direction, travel,
                        flight.Radius, layers, owner, hits);
                    for (var h = 0; h < hits.Count; h++)
                    {
                        var hit = hits[h];
                        if (!hit.IsValid) continue;
                        // A wide sweep can overlap a recipient whose center is beyond the map edge.
                        if ((hasArea && !Inside(area, hit.Position))
                            || Vector2.Dot(hit.Position - flight.Position, flight.Direction) > boundaryTravel
                            || !flight.HitIds.Add(hit.Component.GetInstanceID())) continue;
                        // Reserve before the callback. A reset/loss callback invalidates the whole step.
                        var soundPosition = hit.Position;
                        var accepted = hit.Damageable.TryTakeDamage(new DamageInfo(flight.Damage, owner.gameObject));
                        if (version != generation) return;
                        if (owner == null) { Clear(); return; }
                        if (accepted)
                        {
                            flight.AcceptedHits++;
                            // Optional presentation must never interrupt projectile damage/cleanup.
                            try { hitSound?.Invoke(soundPosition); }
                            catch (Exception exception) { Debug.LogException(exception); }
                            if (version != generation) return;
                        }
                        if (canContinue != null && !canContinue()) return;
                        if (flight.MaxTargets > 0 && flight.AcceptedHits >= flight.MaxTargets) break;
                    }
                    hits.Clear();
                    flight.Remaining = Mathf.Max(0f, flight.Remaining - travel);
                    if (reachedBoundary || flight.Remaining <= 0f
                        || (flight.MaxTargets > 0 && flight.AcceptedHits >= flight.MaxTargets))
                    {
                        Remove(i);
                        continue;
                    }
                    flight.Position += flight.Direction * travel;
                    if (flight.Visual != null)
                    {
                        var p = flight.Visual.transform.position;
                        flight.Visual.transform.position = new Vector3(flight.Position.x, flight.Position.y, p.z);
                    }
                }
            }
            finally { stepping = false; }
        }

        private float DistanceToBoundary(Vector2 from, Vector2 direction, bool hasArea, Rect area, float maxTravel)
        {
            var distance = float.MaxValue;
            if (hasArea)
            {
                if (!Inside(area, from)) return 0f;
                distance = Mathf.Min(AxisDistance(from.x, direction.x, area.xMin, area.xMax),
                    AxisDistance(from.y, direction.y, area.yMin, area.yMax));
            }
            // MapBoundary alone also works for sources with no Core adapter. Obstacles are ignored.
            if (boundaryMask == 0) return distance;
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = boundaryMask };
            Physics2D.Raycast(from, direction, filter, boundaryHits, Mathf.Min(distance, maxTravel));
            foreach (var hit in boundaryHits)
                if (hit.collider != null && hit.collider.gameObject.scene == owner.gameObject.scene)
                    distance = Mathf.Min(distance, hit.distance);
            boundaryHits.Clear();
            return distance;
        }

        private static float AxisDistance(float position, float direction, float min, float max)
            => direction > 0f ? (max - position) / direction
                : direction < 0f ? (min - position) / direction : float.MaxValue;

        private static bool Inside(Rect area, Vector2 position) => position.x >= area.xMin
            && position.x <= area.xMax && position.y >= area.yMin && position.y <= area.yMax;

        public void Clear()
        {
            unchecked { generation++; }
            for (var i = active.Count - 1; i >= 0; i--) Remove(i);
            hits.Clear();
        }

        public void Dispose() => Clear();

        private void Remove(int index)
        {
            var visual = active[index].Visual;
            active.RemoveAt(index);
            if (visual == null) return;
            visual.SetActive(false);
            if (Application.isPlaying) UnityEngine.Object.Destroy(visual);
            else UnityEngine.Object.DestroyImmediate(visual);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Positive(float value) => value > 0f && Finite(value);

        private sealed class Flight
        {
            public Vector2 Position;
            public Vector2 Direction;
            public float Damage, Speed, Remaining, Radius;
            public int MaxTargets, AcceptedHits;
            public readonly HashSet<int> HitIds = new HashSet<int>();
            public GameObject Visual;
        }
    }
}
