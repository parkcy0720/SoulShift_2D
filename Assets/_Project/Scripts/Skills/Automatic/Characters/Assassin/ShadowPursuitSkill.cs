using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    public enum ShadowTargetBudget { Unspecified, SharedByClones, PerClone }

    /// <summary>Snapshot a nearby target sequence; shadow strikes never move the source actor.</summary>
    [DisallowMultipleComponent]
    public sealed class ShadowPursuitSkill : AutoSkillBehaviour
    {
        private const float EnemyWarningSeconds = 0.4f;
        private const float EnemyStrikeRadius = 0.8f;

        [SerializeField, Tooltip("확정 기본값: 분신마다 3~7명. 같은 적을 여러 분신이 각각 공격할 수 있습니다.")]
        private ShadowTargetBudget targetBudget = ShadowTargetBudget.PerClone;
        [SerializeField, Min(0.01f), Tooltip("임시 연출값: 분신의 연속 찌르기 간격(초).")]
        private float strikeInterval = 0.15f;
        [SerializeField] private Sprite cloneSprite;
        [SerializeField] private Color cloneColor = new Color(0.4f, 0.9f, 1f, 0.6f);
        [SerializeField, Min(0f), Tooltip("임시 연출값: 분신 이미지 지름(유닛). 0이면 원본 크기입니다.")]
        private float cloneVisualSize;
        [SerializeField] private int sortingOrder = 10;

        private readonly List<SkillTarget> candidates = new List<SkillTarget>();
        private readonly List<SkillTarget> sequence = new List<SkillTarget>();
        private readonly List<GameObject> visuals = new List<GameObject>();
        private int next;
        private int clones;
        private float remaining;
        private float damage;
        public int PendingStrikes => sequence.Count - next;
        public int CloneCount => clones;

        public void SetTargetBudget(ShadowTargetBudget policy)
        {
            if (targetBudget == policy) return;
            ResetRuntime();
            targetBudget = policy;
        }

        protected override void Cast(int level)
        {
            if (targetBudget == ShadowTargetBudget.Unspecified || PendingStrikes > 0 || PendingAttackCount > 0
                || !TryRead(level, "damage", out var amount) || amount <= 0
                || !TryRead(level, "range", out var range) || range <= 0
                || !TryRead(level, "targets", out var rawTargets) || !Count(rawTargets, out var targets)
                || !TryRead(level, "clones", out var rawClones) || !Count(rawClones, out var cloneCount)
                || !Finite(strikeInterval) || strikeInterval <= 0) return;
            var origin = (Vector2)Source.transform.position;
            SkillTargetQuery.Collect(origin, range, TargetLayers, Source.transform, candidates);
            var hasArea = Source.TryGetPlayableArea(out var area);
            if (Source.IsEnemyCaster)
            {
                WarnEnemyStrikes(targets, amount, hasArea, area);
                candidates.Clear();
                return;
            }
            sequence.Clear();
            next = 0;
            damage = amount;
            clones = cloneCount;
            var selected = 0;
            foreach (var candidate in candidates)
            {
                if (selected >= targets) break;
                if (!candidate.IsValid || (hasArea && !Inside(area, candidate.Position))) continue;
                selected++;
                // Interleave the clones' independent sequences: every clone stabs the
                // same nearest distinct target this wave, then advances to the next.
                var repeats = targetBudget == ShadowTargetBudget.PerClone ? clones : 1;
                for (var i = 0; i < repeats; i++) sequence.Add(candidate);
            }
            candidates.Clear();
            if (sequence.Count == 0) { clones = 0; return; }
            ReportSound(origin);
            for (var i = 0; i < clones; i++)
            {
                GameObject visual = null;
                if (cloneSprite != null)
                {
                    visual = new GameObject("Shadow Pursuit Clone");
                    visual.transform.SetParent(transform, false);
                    visual.transform.position = origin;
                    var renderer = visual.AddComponent<SpriteRenderer>();
                    renderer.sprite = cloneSprite;
                    renderer.color = cloneColor;
                    renderer.sortingOrder = sortingOrder;
                    SkillSpriteEffects.Fit(visual.transform, cloneSprite, cloneVisualSize);
                }
                visuals.Add(visual);
            }
            remaining = strikeInterval;
            StrikeWave();
        }

        private void WarnEnemyStrikes(int targetLimit, float amount, bool hasArea, Rect area)
        {
            var selected = 0;
            foreach (var candidate in candidates)
            {
                if (selected >= targetLimit) break;
                if (!candidate.IsValid || (hasArea && !Inside(area, candidate.Position))) continue;
                var center = candidate.Position;
                var delay = EnemyWarningSeconds + selected * strikeInterval;
                selected++;
                WarnBeforeAttack(center, EnemyStrikeRadius, true,
                    () => ResolveEnemyStrike(candidate, center, amount), delay);
            }
        }

        private void ResolveEnemyStrike(SkillTarget target, Vector2 center, float amount)
        {
            if (!target.IsValid || (target.Position - center).sqrMagnitude > EnemyStrikeRadius * EnemyStrikeRadius)
                return;
            target.Damageable.TryTakeDamage(new DamageInfo(amount, Source.gameObject));
            if (this != null && Source != null) ReportSound(center, true);
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (PendingStrikes <= 0) return;
            remaining -= deltaTime;
            // Preserve sequence timing over long steps, while callback resets abort the batch.
            var version = RuntimeVersion;
            while (remaining <= 0f && PendingStrikes > 0 && IsRuntimeCurrent(version))
            {
                StrikeWave();
                remaining += strikeInterval;
            }
        }

        private void StrikeWave()
        {
            ReportSound(Source.transform.position, true);
            var version = RuntimeVersion;
            var hasArea = Source.TryGetPlayableArea(out var area);
            for (var i = 0; i < clones && next < sequence.Count && IsRuntimeCurrent(version); i++)
            {
                var target = sequence[next++];
                if (!target.IsValid || (hasArea && !Inside(area, target.Position))) continue;
                if (i < visuals.Count && visuals[i] != null) visuals[i].transform.position = target.Position;
                target.Damageable.TryTakeDamage(new DamageInfo(damage, Source.gameObject));
            }
            if (RuntimeVersion == version && next >= sequence.Count) ClearEffects();
        }

        protected override void ClearEffects()
        {
            sequence.Clear();
            candidates.Clear();
            next = 0;
            clones = 0;
            remaining = 0;
            foreach (var visual in visuals)
            {
                if (visual == null) continue;
                if (Application.isPlaying) Destroy(visual); else DestroyImmediate(visual);
            }
            visuals.Clear();
        }
        private static bool Count(float value, out int count)
        {
            count = Mathf.RoundToInt(value);
            return count > 0 && count <= 1024 && Mathf.Approximately(value, count);
        }
        private static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        private static bool Inside(Rect a, Vector2 p) => p.x >= a.xMin && p.x <= a.xMax && p.y >= a.yMin && p.y <= a.yMax;
    }
}
