using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    public enum DeathMarkRefreshPolicy { Unspecified, KeepExisting }

    /// <summary>Tracks confirmed death notifications; lifecycle removal alone never emits shards.</summary>
    [DisallowMultipleComponent]
    public sealed class DeathMarkSkill : AutoSkillBehaviour
    {
        [SerializeField, Tooltip("확정: 대상당 표식 총 1개. 기존 표식은 수명 갱신 없이 유지합니다.")]
        private DeathMarkRefreshPolicy refreshPolicy = DeathMarkRefreshPolicy.KeepExisting;
        [SerializeField, Min(0.01f), Tooltip("기획 미정 임시값: 표식을 붙일 대상 탐색 반경.")]
        private float searchRadius = 4f;
        [SerializeField, Min(0.01f), Tooltip("기획 미정 임시값: 파편 속도.")]
        private float shardSpeed = 8f;
        [SerializeField, Min(0.01f), Tooltip("기획 미정 임시값: 파편 충돌 지름.")]
        private float shardWidth = 0.2f;
        [SerializeField, Tooltip("기획 미정 임시값: 첫 파편 방향(도).")]
        private float orientationDegrees;
        [SerializeField] private Sprite shardSprite;
        [SerializeField] private Color shardColor = new Color(0.6f, 0.8f, 1f, 1f);
        [SerializeField, Min(0f), Tooltip("임시 연출값: 이미지 지름(유닛). 0이면 충돌 폭과 같습니다. 피해 판정에는 영향이 없습니다.")]
        private float shardVisualSize;
        [SerializeField] private int sortingOrder = 10;

        // One confirmed live mark per target across all casters. Entries are tokens:
        // an older owner's cleanup may never remove a newer reservation.
        private static readonly Dictionary<int, Mark> reservations = new Dictionary<int, Mark>();
        // Dead marks leave the target reservation immediately, but remain owned until
        // emitted or discarded. Track both phases when entering Play without reloads.
        private static readonly HashSet<Mark> allMarks = new HashSet<Mark>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetReservations()
        {
            foreach (var mark in allMarks) mark.Invalidate();
            allMarks.Clear();
            reservations.Clear();
        }

        private readonly List<SkillTarget> candidates = new List<SkillTarget>();
        private readonly List<Mark> marks = new List<Mark>();
        private readonly List<MonoBehaviour> receivers = new List<MonoBehaviour>();
        private SkillProjectileRunner runner;
        private Transform runnerOwner;
        private int runnerLayers;
        public int MarkCount => marks.Count;
        public int ActiveShardCount => runner?.ActiveCount ?? 0;

        public void SetRefreshPolicy(DeathMarkRefreshPolicy policy)
        {
            if (refreshPolicy == policy) return;
            ResetRuntime();
            refreshPolicy = policy;
        }

        protected override void Cast(int level)
        {
            if (refreshPolicy == DeathMarkRefreshPolicy.Unspecified
                || !TryRead(level, "damage", out var damage) || damage <= 0
                || !TryRead(level, "duration", out var duration) || duration <= 0
                || !TryRead(level, "range", out var range) || range <= 0
                || !TryRead(level, "marks", out var rawMarks) || !Count(rawMarks, out var count)
                || !TryRead(level, "shards", out var rawShards) || !Count(rawShards, out var shards)
                || !Positive(searchRadius) || !Positive(shardSpeed) || !Positive(shardWidth)
                || !Finite(orientationDegrees)) return;
            SkillTargetQuery.Collect(Source.transform.position, searchRadius, TargetLayers, Source.transform, candidates);
            var hasArea = Source.TryGetPlayableArea(out var area);
            var assigned = 0;
            foreach (var target in candidates)
            {
                if (assigned >= count) break;
                if (!target.IsValid || (hasArea && !Inside(area, target.Position))) continue;
                var identity = target.Component.GetInstanceID();
                if (reservations.TryGetValue(identity, out var existing))
                {
                    if (existing.IsReserved) continue; // Global exclusion; occupied candidates do not spend this cast's budget.
                    existing.Invalidate();
                    if (reservations.TryGetValue(identity, out var current) && ReferenceEquals(current, existing))
                        reservations.Remove(identity);
                }
                receivers.Clear();
                target.Component.GetComponents(receivers);
                foreach (var receiver in receivers)
                {
                    if (!receiver.isActiveAndEnabled || !(receiver is ISkillDeathNotifier notifier)) continue;
                    var mark = new Mark(this, target.Component, receiver, notifier, duration, damage, shards, range);
                    reservations[identity] = mark;
                    allMarks.Add(mark);
                    marks.Add(mark);
                    notifier.SkillDied += mark.OnDeath;
                    notifier.SkillDeathInvalidated += mark.OnInvalidated;
                    assigned++;
                    ReportSound(target.Position);
                    break;
                }
            }
            candidates.Clear();
            receivers.Clear();
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            var version = RuntimeVersion;
            runner?.Step(deltaTime);
            if (!IsRuntimeCurrent(version)) return;
            var hasArea = Source.TryGetPlayableArea(out var area);
            for (var i = marks.Count - 1; i >= 0 && IsRuntimeCurrent(version); i--)
            {
                var mark = marks[i];
                if (mark.Invalidated) { Remove(i); continue; }
                if (mark.Dead)
                {
                    Remove(i);
                    if (!hasArea || Inside(area, mark.DeathPosition)) Emit(mark, version);
                    continue;
                }
                mark.Remaining -= deltaTime;
                if (mark.Remaining <= 0 || mark.Target == null || !mark.Target.gameObject.activeInHierarchy
                    || (mark.Target is Behaviour behaviour && !behaviour.isActiveAndEnabled)
                    || mark.Receiver == null || !mark.Receiver.isActiveAndEnabled) Remove(i);
            }
        }

        private void Emit(Mark mark, int version)
        {
            ReportSound(mark.DeathPosition, true);
            EnsureRunner();
            for (var i = 0; i < mark.Shards && IsRuntimeCurrent(version); i++)
            {
                var radians = (orientationDegrees + 360f * i / mark.Shards) * Mathf.Deg2Rad;
                runner.Launch(mark.DeathPosition, new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)),
                    mark.Damage, shardSpeed, mark.Range, shardWidth, 1);
            }
        }

        private void Remove(int index)
        {
            var mark = marks[index];
            marks.RemoveAt(index);
            allMarks.Remove(mark);
            ReleaseReservation(mark);
            mark.Invalidate();
        }
        private static void ReleaseReservation(Mark mark)
        {
            if (reservations.TryGetValue(mark.Identity, out var current) && ReferenceEquals(current, mark))
                reservations.Remove(mark.Identity);
        }
        private void InvalidateLifetime(Mark mark)
        {
            var index = marks.IndexOf(mark);
            if (index >= 0) Remove(index);
            else mark.Invalidate();
        }
        private void EnsureRunner()
        {
            if (runner != null && runnerOwner == Source.transform && runnerLayers == TargetLayers.value) return;
            runner?.Dispose();
            runnerOwner = Source.transform;
            runnerLayers = TargetLayers.value;
            runner = new SkillProjectileRunner(runnerOwner, TargetLayers, shardSprite, shardColor,
                sortingOrder, CanContinueEffects, shardVisualSize, p => ReportSound(p, true));
        }
        protected override void ClearEffects()
        {
            for (var i = marks.Count - 1; i >= 0; i--) Remove(i);
            candidates.Clear();
            receivers.Clear();
            runner?.Clear();
        }
        protected override void OnDestroy()
        {
            base.OnDestroy();
            runner?.Dispose();
            runner = null;
        }

        private sealed class Mark
        {
            public readonly DeathMarkSkill Owner;
            public readonly int Identity;
            public readonly Component Target;
            public readonly MonoBehaviour Receiver;
            public readonly ISkillDeathNotifier Notifier;
            public float Remaining;
            public float Damage;
            public int Shards;
            public float Range;
            public bool Dead;
            public bool Invalidated;
            public Vector2 DeathPosition;
            public bool IsReserved => !Invalidated && Remaining > 0 && Owner != null && Owner.isActiveAndEnabled
                && Target != null && (Dead || (Target.gameObject.activeInHierarchy
                    && (!(Target is Behaviour behaviour) || behaviour.isActiveAndEnabled)
                    && Receiver != null && Receiver.isActiveAndEnabled));
            public Mark(DeathMarkSkill owner, Component target, MonoBehaviour receiver, ISkillDeathNotifier notifier,
                float duration, float damage, int shards, float range)
            {
                Owner = owner; Identity = target.GetInstanceID();
                Target = target; Receiver = receiver; Notifier = notifier;
                Remaining = duration; Damage = damage; Shards = shards; Range = range;
            }
            public void Invalidate()
            {
                if (Invalidated) return;
                Invalidated = true;
                Detach();
            }
            private void Detach()
            {
                Notifier.SkillDied -= OnDeath;
                Notifier.SkillDeathInvalidated -= OnInvalidated;
            }
            public void OnInvalidated()
            {
                if (Invalidated || Dead) return;
                if (Owner != null) Owner.InvalidateLifetime(this);
                else Invalidate();
            }
            public void OnDeath(Vector2 position)
            {
                if (Invalidated || Dead || Remaining <= 0 || !Finite(position.x) || !Finite(position.y)) return;
                Dead = true;
                DeathPosition = position;
                // Confirmed death becomes an immutable pending reward. Destruction after
                // death must not cancel it, and a reused target may start a fresh lifetime.
                ReleaseReservation(this);
                Detach();
            }
        }
        private static bool Count(float value, out int count)
        {
            count = Mathf.RoundToInt(value);
            return count > 0 && count <= 1024 && Mathf.Approximately(value, count);
        }
        private static bool Positive(float value) => Finite(value) && value > 0;
        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        private static bool Inside(Rect a, Vector2 p) => p.x >= a.xMin && p.x <= a.xMax && p.y >= a.yMin && p.y <= a.yMax;
    }
}
