using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Resolved damage recipient, independent of how many colliders it owns.</summary>
    public readonly struct SkillTarget
    {
        public Component Component { get; }
        public IDamageable Damageable { get; }
        public Vector2 Position => Component != null ? (Vector2)Component.transform.position : default;
        public bool IsValid => Component != null && Component is Behaviour behaviour && behaviour.isActiveAndEnabled
            && Damageable != null && Damageable.IsAlive;

        public SkillTarget(Component component, IDamageable damageable)
        {
            Component = component;
            Damageable = damageable;
        }
    }

    /// <summary>Physics queries include triggers and deduplicate parent damage recipients.</summary>
    public static class SkillTargetQuery
    {
        public static void Collect(Vector2 center, float radius, LayerMask layers, Transform owner,
            List<SkillTarget> results)
        {
            results.Clear();
            if (!Finite(center) || !Finite(radius) || radius <= 0f) return;
            var colliders = new List<Collider2D>();
            Physics2D.OverlapCircle(center, radius, Filter(layers), colliders);
            var seen = new HashSet<int>();
            foreach (var collider in colliders)
                if (TryResolve(collider, owner, out var target) && seen.Add(target.Component.GetInstanceID()))
                    results.Add(target);
            results.Sort((a, b) => Compare(a, b, center));
        }

        /// <summary>Returns swept hits in contact-distance order, clipped to the supplied distance.</summary>
        public static void CollectAlong(Vector2 origin, Vector2 direction, float distance, float radius,
            LayerMask layers, Transform owner, List<SkillTarget> results)
        {
            results.Clear();
            if (!Finite(origin) || !Finite(direction) || !Finite(distance) || !Finite(radius)
                || direction.sqrMagnitude < 0.000001f || distance < 0f || radius <= 0f) return;
            var hits = new List<RaycastHit2D>();
            Physics2D.CircleCast(origin, radius, direction.normalized, Filter(layers), hits, distance);
            hits.Sort((a, b) => a.distance.CompareTo(b.distance));
            var seen = new HashSet<int>();
            foreach (var hit in hits)
                if (TryResolve(hit.collider, owner, out var target) && seen.Add(target.Component.GetInstanceID()))
                    results.Add(target);
        }

        private static bool TryResolve(Collider2D collider, Transform owner, out SkillTarget target)
        {
            target = default;
            if (collider == null || !collider.isActiveAndEnabled || IsOwner(collider.transform, owner))
                return false;
            foreach (var component in collider.GetComponentsInParent<MonoBehaviour>(false))
            {
                if (!(component is IDamageable damageable)) continue;
                // A disabled/dead recipient must not fall through to an unrelated ancestor.
                if (!component.isActiveAndEnabled || !damageable.IsAlive || IsOwner(component.transform, owner))
                    return false;
                target = new SkillTarget(component, damageable);
                return true;
            }
            return false;
        }

        private static bool IsOwner(Transform candidate, Transform owner) => owner != null
            && (candidate == owner || candidate.IsChildOf(owner));

        private static ContactFilter2D Filter(LayerMask layers) => new ContactFilter2D
        {
            useTriggers = true,
            useLayerMask = true,
            layerMask = layers
        };

        private static int Compare(SkillTarget a, SkillTarget b, Vector2 center)
        {
            var distance = (a.Position - center).sqrMagnitude.CompareTo((b.Position - center).sqrMagnitude);
            return distance != 0 ? distance : a.Component.GetInstanceID().CompareTo(b.Component.GetInstanceID());
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Finite(Vector2 value) => Finite(value.x) && Finite(value.y);
    }
}
