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
        // Unity physics runs on the main thread. Renting a separate workspace per query
        // also keeps nested queries from an external IsAlive getter independent.
        private static readonly Stack<QueryWorkspace> workspaces = new Stack<QueryWorkspace>();

        public static void Collect(Vector2 center, float radius, LayerMask layers, Transform owner,
            List<SkillTarget> results)
        {
            results.Clear();
            if (!Finite(center) || !Finite(radius) || radius <= 0f) return;
            var workspace = Rent();
            try
            {
                Physics2D.OverlapCircle(center, radius, Filter(layers), workspace.Colliders);
                foreach (var collider in workspace.Colliders)
                    if (TryResolve(collider, owner, workspace.Parents, out var target)
                        && workspace.Seen.Add(target.Component.GetInstanceID())) results.Add(target);
                workspace.Center = center;
                results.Sort(workspace);
            }
            finally { Return(workspace); }
        }

        /// <summary>Returns swept hits in contact-distance order, clipped to the supplied distance.</summary>
        public static void CollectAlong(Vector2 origin, Vector2 direction, float distance, float radius,
            LayerMask layers, Transform owner, List<SkillTarget> results)
        {
            results.Clear();
            if (!Finite(origin) || !Finite(direction) || !Finite(distance) || !Finite(radius)
                || direction.sqrMagnitude < 0.000001f || distance < 0f || radius <= 0f) return;
            var workspace = Rent();
            try
            {
                Physics2D.CircleCast(origin, radius, direction.normalized, Filter(layers), workspace.Hits, distance);
                workspace.Hits.Sort(ContactComparer.Instance);
                foreach (var hit in workspace.Hits)
                    if (TryResolve(hit.collider, owner, workspace.Parents, out var target)
                        && workspace.Seen.Add(target.Component.GetInstanceID())) results.Add(target);
            }
            finally { Return(workspace); }
        }

        private static QueryWorkspace Rent() => workspaces.Count > 0 ? workspaces.Pop() : new QueryWorkspace();

        private static void Return(QueryWorkspace workspace)
        {
            workspace.Colliders.Clear();
            workspace.Hits.Clear();
            workspace.Parents.Clear();
            workspace.Seen.Clear();
            workspaces.Push(workspace);
        }

        private sealed class QueryWorkspace : IComparer<SkillTarget>
        {
            public readonly List<Collider2D> Colliders = new List<Collider2D>(16);
            public readonly List<RaycastHit2D> Hits = new List<RaycastHit2D>(16);
            public readonly List<MonoBehaviour> Parents = new List<MonoBehaviour>(8);
            public readonly HashSet<int> Seen = new HashSet<int>();
            public Vector2 Center;
            public int Compare(SkillTarget a, SkillTarget b) => SkillTargetQuery.Compare(a, b, Center);
        }

        private sealed class ContactComparer : IComparer<RaycastHit2D>
        {
            public static readonly ContactComparer Instance = new ContactComparer();
            public int Compare(RaycastHit2D a, RaycastHit2D b) => a.distance.CompareTo(b.distance);
        }

        private static bool TryResolve(Collider2D collider, Transform owner, List<MonoBehaviour> parents, out SkillTarget target)
        {
            target = default;
            if (collider == null || !collider.isActiveAndEnabled || IsOwner(collider.transform, owner))
                return false;
            parents.Clear();
            collider.GetComponentsInParent(false, parents);
            foreach (var component in parents)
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
