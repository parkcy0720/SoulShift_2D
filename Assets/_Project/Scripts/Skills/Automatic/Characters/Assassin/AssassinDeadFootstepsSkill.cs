using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// #296 망자의 발걸음. 주기마다 지속시간 동안 맵 전체 적에게 추적 차단(<see cref="IEnemyChaseBlock"/>)을 건다.
    /// 차단은 B의 적 쪽 연결 지점이 처리하며, 이 스킬은 대상 선정·수명·정리와 물음표 표시만 맡는다.
    /// 지속 중 새로 생긴 적도 일정 간격으로 다시 훑어 차단하고, 종료·상실·새 런·형태 전환 시 건 차단을 모두 푼다.
    /// 다시 발동하면 남은 시간을 새로 채울 뿐 중첩되지 않는다. 적 시전자는 쓰지 않는다.
    /// 면역 대상(현재 보스)은 연결 지점이 거부하므로 표시도 달지 않는다. 새 공격 중단·배회는 B 후속이다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AssassinDeadFootstepsSkill : AutoSkillBehaviour
    {
        // 지속 중 새로 나타난 적을 따라잡는 재탐색 간격(초). 임시 연출·성능 값.
        private const float RescanInterval = 0.25f;
        // 이동 가능 영역을 읽지 못할 때 쓰는 반경(유닛). 맵 전체로 보기 위한 넉넉한 값.
        private const float FallbackRadius = 200f;
        private const float Epsilon = 0.0001f;

        [Header("Optional temporary presentation")]
        [SerializeField] private Sprite markSprite;
        [SerializeField, Min(0.01f), Tooltip("임시 연출값: 물음표 이미지 지름(유닛).")]
        private float markSize = 0.6f;
        [SerializeField, Tooltip("임시 연출값: 적 위치에서 물음표까지의 위쪽 간격(유닛).")]
        private float markHeight = 1.2f;
        [SerializeField] private Color markColor = Color.white;

        private readonly Dictionary<int, Blocked> blocked = new Dictionary<int, Blocked>();
        private readonly List<SkillTarget> scratch = new List<SkillTarget>();
        private readonly List<int> stale = new List<int>();
        private float remaining;
        private float rescan;

        public bool IsActive => remaining > 0f;
        public float Remaining => remaining;
        public int BlockedCount => blocked.Count;

        protected override bool RequiresDamage => false;

        protected override void Cast(int level)
        {
            if (Source.IsEnemyCaster) return;
            if (!TryRead(level, "duration", out var duration) || !MageEffectUtility.Positive(duration)) return;
            if (!IsActive) Source.OwnerFormChanged += ClearEffects;
            remaining = duration;
            rescan = RescanInterval;
            Sweep();
            // 차단이 실제로 걸린 뒤에만 울린다. 맵 전체 효과라 위치는 플레이어로 해 화면 밖 생략을 피한다.
            if (blocked.Count == 0) return;
            ReportSound(Source.transform.position);
            ReportSound(Source.transform.position, true);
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
            rescan -= deltaTime;
            if (rescan <= 0f)
            {
                rescan = RescanInterval;
                Sweep();
            }
            Follow();
        }

        protected override void ClearEffects()
        {
            if (Source != null) Source.OwnerFormChanged -= ClearEffects;
            // 건 출처 하나만 풀어 다른 출처(B·다른 스킬)의 차단은 건드리지 않는다.
            var id = SourceId;
            foreach (var entry in blocked.Values)
            {
                if (entry.Target != null) entry.Block.ReleaseChaseBlock(id);
                MageEffectUtility.RemoveVisual(entry.Mark);
            }
            blocked.Clear();
            scratch.Clear();
            stale.Clear();
            remaining = 0f;
            rescan = 0f;
        }

        private int SourceId => GetInstanceID();

        private void Sweep()
        {
            var center = (Vector2)Source.transform.position;
            var radius = FallbackRadius;
            if (Source.TryGetPlayableArea(out var area))
            {
                center = area.center;
                radius = area.size.magnitude * 0.5f + 1f;
            }
            SkillTargetQuery.Collect(center, radius, TargetLayers, Source.transform, scratch);
            var version = RuntimeVersion;
            foreach (var target in scratch)
            {
                if (!target.IsValid) continue;
                var block = target.Component.GetComponentInParent<IEnemyChaseBlock>();
                if (block == null) continue;
                var key = target.Component.GetInstanceID();
                // 이미 건 대상도 남은 시간으로 다시 요청해, 연결 지점의 자체 만료보다 먼저 이쪽이 끝낸다.
                if (!block.ApplyChaseBlock(SourceId, remaining))
                {
                    // 면역·사망·상한 초과: 이 스킬이 가진 차단이 아니므로 표시와 추적을 정리한다.
                    Forget(key);
                    continue;
                }
                if (!IsRuntimeCurrent(version)) return;
                if (blocked.ContainsKey(key)) continue;
                var position = MarkPosition(target.Position);
                blocked.Add(key, new Blocked
                {
                    Target = target.Component,
                    Block = block,
                    Mark = MageEffectUtility.Visual("Skill Dead Footsteps Mark", markSprite, position, markSize,
                        markColor, Source.transform)
                });
            }
            scratch.Clear();
        }

        private void Follow()
        {
            stale.Clear();
            foreach (var pair in blocked)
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
            foreach (var key in stale) Forget(key);
            stale.Clear();
        }

        private void Forget(int key)
        {
            if (!blocked.TryGetValue(key, out var entry)) return;
            MageEffectUtility.RemoveVisual(entry.Mark);
            blocked.Remove(key);
        }

        private Vector2 MarkPosition(Vector2 enemy) => enemy + Vector2.up * markHeight;

        private sealed class Blocked
        {
            public Component Target;
            public IEnemyChaseBlock Block;
            public GameObject Mark;
        }
    }
}
