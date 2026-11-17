using System;
using System.Collections.Generic;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// #299 거석 폭주. 주기마다 지속시간 동안 소유자에게 구르기를 요청한다(속도 = 현재 이동 속도 x 배율, WASD 즉시 조향).
    /// 구르는 동안 접촉한 적에게 피해와 밀쳐내기를 주며, 같은 적은 hit_interval 동안 다시 맞지 않는다.
    /// 조향·벽 반사·기절 중 정지는 소유자의 이동 시스템이 맡고, 기절 중에도 지속시간은 흐른다.
    /// 피해는 평소처럼 받는다. 상실·새 런·초기화·비활성화·직접 빙의 때 즉시 종료한다. 적 시전자는 발동하지 않는다.
    /// 밀쳐내기 거리(knockback_distance)와 접촉 반경(contact_radius)은 시험용 임시값이다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GolemBoulderRampageSkill : AutoSkillBehaviour
    {
        private const float Epsilon = 0.0001f;

        private readonly List<SkillTarget> targets = new List<SkillTarget>();
        private readonly Dictionary<int, float> hitCooldowns = new Dictionary<int, float>();
        private readonly List<int> expired = new List<int>();
        private bool active;
        private float remaining, damage, hitInterval, radius, knockback;
        private AutoSkillSource ownerFormEventSource;

        /// <summary>구르기 접촉 피해가 실제로 들어간 순간, 맞은 적의 위치와 함께 발생한다(거절된 피해는 제외).</summary>
        public event Action<Vector2> ContactHit;

        public bool IsRolling => active;
        public float RollRemaining => active ? remaining : 0f;

        protected override bool RequiresDamage => false;

        protected override void Cast(int level)
        {
            if (Source.IsEnemyCaster || active) return;
            if (!TryRead(level, "speed_multiplier", out var speed) || !(speed > 0f)
                || !TryRead(level, "duration", out var duration) || !(duration > 0f)
                || !TryRead(level, "contact_damage", out var contactDamage) || !(contactDamage > 0f)
                || !TryRead(level, "hit_interval", out var interval) || !(interval > 0f)
                || !TryRead(level, "contact_radius", out var contactRadius) || !(contactRadius > 0f)
                || !TryRead(level, "knockback_distance", out var distance) || distance < 0f) return;

            if (!Source.TryBeginRoll(this, speed)) return;
            ownerFormEventSource = Source;
            ownerFormEventSource.OwnerFormChanged += OnOwnerFormChanged;
            active = true;
            remaining = duration;
            damage = contactDamage;
            hitInterval = interval;
            radius = contactRadius;
            knockback = distance;
            hitCooldowns.Clear();
            ReportSound(Source.transform.position);
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (!active) return;
            var version = RuntimeVersion;
            TickCooldowns(deltaTime);
            HitContacts(version);
            if (this == null || !IsRuntimeCurrent(version) || !active) return;
            remaining -= deltaTime;
            if (remaining <= Epsilon) ClearEffects();
        }

        private void TickCooldowns(float deltaTime)
        {
            expired.Clear();
            var keys = new List<int>(hitCooldowns.Keys);
            foreach (var key in keys)
            {
                var left = hitCooldowns[key] - deltaTime;
                if (left <= Epsilon) expired.Add(key); else hitCooldowns[key] = left;
            }
            foreach (var key in expired) hitCooldowns.Remove(key);
        }

        private void HitContacts(int version)
        {
            var center = (Vector2)Source.transform.position;
            SkillTargetQuery.Collect(center, radius, TargetLayers, Source.transform, targets);
            for (var i = 0; i < targets.Count; i++)
            {
                if (!IsRuntimeCurrent(version) || !active) return;
                var target = targets[i];
                if (!target.IsValid) continue;
                var id = target.Component.GetInstanceID();
                if (hitCooldowns.ContainsKey(id)) continue;
                var direction = target.Position - center;
                hitCooldowns[id] = hitInterval;
                var accepted = target.Damageable.TryTakeDamage(new DamageInfo(damage, Source.gameObject));
                if (this == null || !IsRuntimeCurrent(version) || !active) return;
                if (accepted)
                {
                    ReportSound(target.Position, true);
                    // 연출 연결용: 접촉 피해가 실제로 들어간 순간에만 맞은 적의 위치를 알린다.
                    ContactHit?.Invoke(target.Position);
                    if (this == null || !IsRuntimeCurrent(version) || !active) return;
                }
                if (!accepted || !target.IsValid || knockback <= 0f || direction.sqrMagnitude <= 0.000001f) continue;
                foreach (var behaviour in target.Component.GetComponentsInParent<MonoBehaviour>(false))
                {
                    if (!behaviour.isActiveAndEnabled || !(behaviour is ISkillKnockbackReceiver receiver)) continue;
                    receiver.TryKnockback(direction.normalized, knockback);
                    break;
                }
                if (this == null || !IsRuntimeCurrent(version)) return;
            }
        }

        protected override void ClearEffects()
        {
            if (ownerFormEventSource != null)
            {
                ownerFormEventSource.OwnerFormChanged -= OnOwnerFormChanged;
                ownerFormEventSource.EndRoll(this);
            }
            ownerFormEventSource = null;
            active = false;
            remaining = 0f;
            hitCooldowns.Clear();
            targets.Clear();
        }

        // 영혼 전환·직접 빙의에서는 진행 중인 한시 효과를 즉시 종료한다(2026-11-10 결정).
        private void OnOwnerFormChanged() => ClearEffects();
    }
}
