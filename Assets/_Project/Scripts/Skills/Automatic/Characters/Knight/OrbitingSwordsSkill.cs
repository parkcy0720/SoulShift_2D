using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Skills.Automatic
{
    /// <summary>유령 검진. All swords share the recipient's re-hit cooldown.</summary>
    [DisallowMultipleComponent]
    public sealed class OrbitingSwordsSkill : AutoSkillBehaviour
    {
        [Header("임시 충돌 폭: Inspector에서 조정")]
        [SerializeField, Min(0.01f)] private float bladeHitRadius = 0.25f;
        [Header("임시 연출값: 피해 판정과 무관")]
        [SerializeField] private Sprite swordSprite;
        [SerializeField, Min(0.01f)] private float swordVisualSize = 1f;
        [SerializeField] private int sortingOrder = 10;
        private readonly List<SkillTarget> targets = new List<SkillTarget>();
        private readonly Dictionary<Component, float> nextHits = new Dictionary<Component, float>();
        private readonly List<Component> expired = new List<Component>();
        private float angle;
        private float time;
        private readonly List<SpriteRenderer> swords = new List<SpriteRenderer>();
        public float OrbitAngle => angle;
        public int SwordVisualCount => swords.Count;
        protected override void Cast(int level) { }

        protected override void AdvanceEffects(float deltaTime)
        {
            // 시전자가 얼어 있으면 공전·타격·재타격 시간이 모두 멈추고, 해제되면 멈춘 자리에서 이어진다(#418).
            if (Source != null && Source.IsCasterFrozen) return;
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
            DrawSwords(owner, radius, (int)count);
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
                if (target.Damageable.TryTakeDamage(new DamageInfo(damage, owner.gameObject)))
                    ReportSound(target.Position, true);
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

        // The sprite points up, so rotating by the orbit angle aligns the blade with the travel tangent.
        private void DrawSwords(Transform owner, float radius, int count)
        {
            if (swordSprite == null) { ClearSwords(); return; }
            while (swords.Count > count)
            {
                SkillSpriteEffects.Remove(swords[swords.Count - 1]);
                swords.RemoveAt(swords.Count - 1);
            }
            while (swords.Count < count)
            {
                var obj = new GameObject("Skill Orbiting Sword");
                // Unparented so a flipped/scaled actor never distorts the world-space orbit.
                if (owner.gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(obj, owner.gameObject.scene);
                var renderer = obj.AddComponent<SpriteRenderer>();
                renderer.sprite = swordSprite;
                renderer.sortingOrder = sortingOrder;
                // 궤도 반지름에 비해 칼이 작아 보이지 않도록 반지름의 80% 이상으로 그린다. 판정에는 영향이 없다.
                SkillSpriteEffects.Fit(obj.transform, swordSprite, Mathf.Max(swordVisualSize, radius * 0.8f));
                swords.Add(renderer);
                ReportSound(owner.position);
            }
            for (var i = 0; i < swords.Count; i++)
            {
                if (swords[i] == null) continue;
                var a = angle + i * 360f / count;
                var r = a * Mathf.Deg2Rad;
                swords[i].transform.SetPositionAndRotation(new Vector3(owner.position.x + Mathf.Cos(r) * radius,
                    owner.position.y + Mathf.Sin(r) * radius, owner.position.z), Quaternion.Euler(0f, 0f, a));
            }
        }

        private void ClearSwords()
        {
            foreach (var sword in swords) SkillSpriteEffects.Remove(sword);
            swords.Clear();
        }

        protected override void ClearEffects()
        {
            targets.Clear(); nextHits.Clear(); expired.Clear(); angle = 0f; time = 0f;
            ClearSwords();
        }
    }
}
