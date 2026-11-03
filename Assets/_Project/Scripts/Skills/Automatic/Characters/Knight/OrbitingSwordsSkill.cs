using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>유령 검진. All swords share the recipient's re-hit cooldown.</summary>
    [DisallowMultipleComponent]
    public sealed class OrbitingSwordsSkill : AutoSkillBehaviour
    {
        [Header("임시 충돌 폭: Inspector에서 조정")]
        [SerializeField, Min(0.01f)] private float bladeHitRadius = 0.25f;
        private readonly List<SkillTarget> targets = new List<SkillTarget>();
        private readonly Dictionary<Component, float> nextHits = new Dictionary<Component, float>();
        private readonly List<Component> expired = new List<Component>();
        private float angle;
        private float time;
        public float OrbitAngle => angle;
        protected override void Cast(int level) { }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (!TryResolveLevel(out var level)
                || !TryRead(level, "damage", out var damage) || damage <= 0f
                || !TryRead(level, "radius", out var radius) || radius <= 0f
                || !TryRead(level, "rehit_interval", out var rehit) || rehit <= 0f
                || !TryRead(level, "angular_speed", out var speed) || speed <= 0f
                || !TryRead(level, "count", out var count) || count < 1 || count > 5 || count != Mathf.Floor(count)
                || bladeHitRadius <= 0f || float.IsNaN(bladeHitRadius) || float.IsInfinity(bladeHitRadius)) return;
            var sweep = speed * deltaTime;
            if (float.IsInfinity(sweep)) return;
            var previous = angle;
            angle = Mathf.Repeat(angle + Mathf.Repeat(sweep, 360f), 360f);
            var frameStart = time;
            time += deltaTime;
            expired.Clear();
            foreach (var pair in nextHits)
                if (pair.Key == null || pair.Value <= frameStart) expired.Add(pair.Key);
            foreach (var key in expired) nextHits.Remove(key);
            expired.Clear();
            var version = RuntimeVersion;
            var owner = Source.transform;
            var origin = (Vector2)owner.position;
            var bounded = Source.TryGetPlayableArea(out var area);
            SkillTargetQuery.Collect(origin, radius + bladeHitRadius, TargetLayers, owner, targets);
            for (var i = 0; i < targets.Count && IsRuntimeCurrent(version); i++)
            {
                var target = targets[i];
                if (!target.IsValid) continue;
                var wait = 0f;
                if (nextHits.TryGetValue(target.Component, out var readyAt))
                {
                    if (readyAt > time) continue;
                    wait = Mathf.Max(0f, readyAt - frameStart);
                }
                // Contacts before this recipient became eligible must not be replayed.
                var eligibleSweep = speed * Mathf.Max(0f, deltaTime - wait);
                var eligibleStart = previous + speed * wait;
                var p = target.Position;
                if (bounded && !(p.x >= area.xMin && p.x <= area.xMax && p.y >= area.yMin && p.y <= area.yMax)) continue;
                var offset = p - origin;
                var hit = false;
                for (var sword = 0; sword < (int)count; sword++)
                {
                    var start = eligibleStart + sword * 360f / count;
                    if (DistanceToArc(offset, radius, start, eligibleSweep) <= bladeHitRadius) { hit = true; break; }
                }
                if (!hit) continue;
                // Reserve before foreign code so reset/reentrant requests cannot duplicate this hit.
                nextHits[target.Component] = time + rehit;
                target.Damageable.TryTakeDamage(new DamageInfo(damage, owner.gameObject));
            }
            targets.Clear();
        }

        private static float DistanceToArc(Vector2 point, float radius, float start, float sweep)
        {
            var bearing = Mathf.Atan2(point.y, point.x) * Mathf.Rad2Deg;
            if (sweep >= 360f || Mathf.Repeat(bearing - start, 360f) <= sweep)
                return Mathf.Abs(point.magnitude - radius);
            var a = start * Mathf.Deg2Rad;
            var b = (start + sweep) * Mathf.Deg2Rad;
            return Mathf.Min(Vector2.Distance(point, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius),
                Vector2.Distance(point, new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius));
        }

        protected override void ClearEffects()
        {
            targets.Clear(); nextHits.Clear(); expired.Clear(); angle = 0f; time = 0f;
        }
    }
}
