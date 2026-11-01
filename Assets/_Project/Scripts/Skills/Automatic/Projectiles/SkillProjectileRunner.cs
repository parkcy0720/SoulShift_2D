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
        private readonly Transform owner;
        private readonly LayerMask layers;
        private readonly Sprite sprite;
        private readonly Color color;
        private readonly int sortingOrder;
        private readonly Func<bool> canContinue;
        private readonly List<Flight> active = new List<Flight>();
        private readonly List<SkillTarget> hits = new List<SkillTarget>();
        private int generation;
        private bool stepping;

        public SkillProjectileRunner(Transform owner, LayerMask targetLayers,
            Sprite sprite = null, Color? color = null, int sortingOrder = 10, Func<bool> canContinue = null)
        {
            this.owner = owner;
            layers = targetLayers;
            this.sprite = sprite;
            this.color = color ?? Color.white;
            this.sortingOrder = sortingOrder;
            this.canContinue = canContinue;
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
                visualTransform.localScale = new Vector3(bounds.x > 0f ? width / bounds.x : 1f,
                    bounds.y > 0f ? width / bounds.y : 1f, 1f);
            }
            active.Add(flight);
        }

        public void Step(float deltaTime)
        {
            if (stepping) return;
            // Owner loss must clear visuals even when a gate already denies simulation.
            if (owner == null) { Clear(); return; }
            if (!Positive(deltaTime) || (canContinue != null && !canContinue())) return;
            stepping = true;
            try
            {
                var version = generation;
                for (var i = active.Count - 1; i >= 0; i--)
                {
                    var flight = active[i];
                    if (flight.MaxTargets > 0 && flight.AcceptedHits >= flight.MaxTargets)
                    {
                        Remove(i);
                        continue;
                    }
                    var travel = Mathf.Min(flight.Remaining, flight.Speed * deltaTime);
                    SkillTargetQuery.CollectAlong(flight.Position, flight.Direction, travel,
                        flight.Radius, layers, owner, hits);
                    for (var h = 0; h < hits.Count; h++)
                    {
                        var hit = hits[h];
                        if (!hit.IsValid || !flight.HitIds.Add(hit.Component.GetInstanceID())) continue;
                        // Reserve before the callback. A reset/loss callback invalidates the whole step.
                        var accepted = hit.Damageable.TryTakeDamage(new DamageInfo(flight.Damage, owner.gameObject));
                        if (version != generation) return;
                        if (owner == null) { Clear(); return; }
                        if (accepted) flight.AcceptedHits++;
                        if (canContinue != null && !canContinue()) return;
                        if (flight.MaxTargets > 0 && flight.AcceptedHits >= flight.MaxTargets) break;
                    }
                    hits.Clear();
                    flight.Remaining = Mathf.Max(0f, flight.Remaining - travel);
                    if (flight.Remaining <= 0f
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
