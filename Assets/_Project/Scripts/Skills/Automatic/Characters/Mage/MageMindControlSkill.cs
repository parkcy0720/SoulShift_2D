using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// #295 정신 지배. 주기마다 현재 화면 안의 전환 가능한 적 잡몹 중 무작위로 비율만큼(올림, 대상이 있으면 최소 1마리)을
    /// 지속시간 동안 아군으로 전환한다(<see cref="IEnemyAllyConversion"/>, B의 #332). 종료 시 적으로 복귀한다.
    /// 전환 가능 여부(잡몹만, 일반 적·보스 제외)는 Source.CanMindControl이 판단하고, 화면 영역은 Source.TryGetVisibleArea가 준다.
    /// 아군의 행동(적·보스 공격, 적의 아군 공격)은 B/A 몫이며 이 스킬은 전환·수명·정리만 맡는다.
    /// 다시 발동하면 이전 전환을 풀고 새로 고른다(중첩 없음). 정지 중에는 시간이 멈추고, 종료·상실·새 런·비활성화 때 건 전환을 모두 푼다.
    /// 적 시전자는 쓰지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MageMindControlSkill : AutoSkillBehaviour
    {
        private const float Epsilon = 0.0001f;

        [Header("Optional temporary presentation")]
        [SerializeField] private Sprite markSprite;
        [SerializeField, Min(0.01f), Tooltip("임시 연출값: 아군 표시 이미지 지름(유닛).")]
        private float markSize = 0.7f;
        [SerializeField, Tooltip("임시 연출값: 아군 위치에서 표시까지의 위쪽 간격(유닛).")]
        private float markHeight = 1.1f;
        [SerializeField] private Color markColor = Color.white;

        private readonly Dictionary<int, Converted> converted = new Dictionary<int, Converted>();
        private readonly List<SkillTarget> scratch = new List<SkillTarget>();
        private readonly List<Candidate> candidates = new List<Candidate>();
        private readonly List<int> stale = new List<int>();
        private float remaining;

        public bool IsActive => remaining > 0f;
        public float Remaining => remaining;
        public int ConvertedCount => converted.Count;

        protected override bool RequiresDamage => false;

        /// <summary>대상 수: 올림, 후보가 있으면 최소 1. 후보가 없으면 0.</summary>
        public static int CountFor(float ratio, int eligible)
        {
            if (eligible <= 0 || !(ratio > 0f) || float.IsInfinity(ratio)) return 0;
            return Mathf.Clamp(Mathf.CeilToInt(ratio * eligible - Epsilon), 1, eligible);
        }

        protected override void Cast(int level)
        {
            if (Source.IsEnemyCaster) return;
            if (!TryRead(level, "duration", out var duration) || !MageEffectUtility.Positive(duration)
                || !TryRead(level, "ratio", out var ratio) || !MageEffectUtility.Positive(ratio)) return;
            if (!Source.TryGetVisibleArea(out var area)) return;

            ReleaseAll(); // 재발동은 새로 고른다(중첩 없음).
            CollectCandidates(area);
            var count = CountFor(ratio, candidates.Count);
            Shuffle();
            var version = RuntimeVersion;
            var made = 0;
            foreach (var candidate in candidates)
            {
                if (made >= count) break;
                if (candidate.Target == null) continue;
                // 상한·면역 등으로 거부되면 다음 후보로 넘어가 목표 수를 채운다.
                if (!candidate.Ally.ConvertToAlly(SourceId, duration)) continue;
                if (!IsRuntimeCurrent(version)) return;
                made++;
                converted[candidate.Key] = new Converted
                {
                    Target = candidate.Target,
                    Ally = candidate.Ally,
                    Mark = MageEffectUtility.Visual("Skill Mind Control Mark", markSprite,
                        MarkPosition(candidate.Target.transform.position), markSize, markColor, Source.transform)
                };
            }
            candidates.Clear();
            if (converted.Count == 0) return;
            remaining = duration;
            // 실제로 전환된 뒤에만 울린다. 명중·효과음은 첫 아군 위치에서 한 번만 낸다.
            ReportSound(Source.transform.position);
            foreach (var entry in converted.Values)
            {
                if (entry.Target == null) continue;
                ReportSound(entry.Target.transform.position, true);
                break;
            }
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (!IsActive) return;
            remaining -= deltaTime;
            if (remaining <= Epsilon)
            {
                ClearEffects();
                return;
            }
            Follow();
        }

        protected override void ClearEffects()
        {
            ReleaseAll();
            scratch.Clear();
            candidates.Clear();
            stale.Clear();
            remaining = 0f;
        }

        private int SourceId => GetInstanceID();

        private void ReleaseAll()
        {
            // 건 출처 하나만 풀어 다른 출처(B·다른 스킬)의 전환은 건드리지 않는다.
            var id = SourceId;
            foreach (var entry in converted.Values)
            {
                if (entry.Target != null) entry.Ally.ReleaseAlly(id);
                MageEffectUtility.RemoveVisual(entry.Mark);
            }
            converted.Clear();
        }

        private void CollectCandidates(Rect area)
        {
            candidates.Clear();
            var center = area.center;
            var radius = area.size.magnitude * 0.5f + 0.5f;
            SkillTargetQuery.Collect(center, radius, TargetLayers, Source.transform, scratch);
            foreach (var target in scratch)
            {
                if (!target.IsValid || !MageEffectUtility.Inside(area, target.Position)) continue;
                var ally = target.Component.GetComponentInParent<IEnemyAllyConversion>();
                if (ally == null || !Source.CanMindControl(target.Component)) continue;
                candidates.Add(new Candidate { Key = target.Component.GetInstanceID(), Target = target.Component, Ally = ally });
            }
            scratch.Clear();
        }

        // Fisher-Yates: 화면 안 후보에서 무작위로 고른다.
        private void Shuffle()
        {
            for (var i = candidates.Count - 1; i > 0; i--)
            {
                var j = Random.Range(0, i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }
        }

        private void Follow()
        {
            stale.Clear();
            foreach (var pair in converted)
            {
                var entry = pair.Value;
                if (entry.Target == null || !(entry.Target is Behaviour behaviour) || !behaviour.isActiveAndEnabled
                    || (entry.Target is IDamageable damageable && !damageable.IsAlive))
                {
                    stale.Add(pair.Key);
                    continue;
                }
                if (entry.Mark == null) continue;
                var position = MarkPosition(entry.Target.transform.position);
                entry.Mark.transform.position = new Vector3(position.x, position.y, entry.Mark.transform.position.z);
            }
            foreach (var key in stale)
            {
                if (!converted.TryGetValue(key, out var entry)) continue;
                MageEffectUtility.RemoveVisual(entry.Mark);
                converted.Remove(key);
            }
            stale.Clear();
        }

        private Vector2 MarkPosition(Vector2 ally) => ally + Vector2.up * markHeight;

        private struct Candidate
        {
            public int Key;
            public Component Target;
            public IEnemyAllyConversion Ally;
        }

        private sealed class Converted
        {
            public Component Target;
            public IEnemyAllyConversion Ally;
            public GameObject Mark;
        }
    }
}
