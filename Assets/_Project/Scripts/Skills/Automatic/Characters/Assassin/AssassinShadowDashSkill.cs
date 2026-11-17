using System;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// #297 그림자 질주. 주기마다 지속시간 동안 이동 속도 배율과 적 통과를 소유자에게 요청한다(무적 아님).
    /// 종료·상실·새 런·비활성화·직접 빙의 때 즉시 해제하며, 겹친 적 처리와 충돌 복구는 소유자의 이동 시스템이 맡는다.
    /// 기절·둔화·구르기와의 곱 계산도 소유자 쪽(PlayerMovement)이 처리한다. 적 시전자는 발동하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AssassinShadowDashSkill : AutoSkillBehaviour
    {
        private const float Epsilon = 0.0001f;

        private float remaining;
        private float multiplier = 1f;
        private bool active;
        private AutoSkillSource ownerFormEventSource;

        public bool IsDashing => active;
        public float DashRemaining => active ? remaining : 0f;
        public float DashMultiplier => active ? multiplier : 1f;

        protected override bool RequiresDamage => false;

        protected override void Cast(int level)
        {
            if (Source.IsEnemyCaster) return;
            if (!TryRead(level, "speed_multiplier", out var speed) || !(speed > 0f)
                || !TryRead(level, "duration", out var duration) || !(duration > 0f)) return;

            // 남아 있는 질주를 다시 발동하면 지속시간과 배율만 갱신한다(중첩 없음).
            if (!Source.TryBeginPhaseDash(this, speed)) return;
            if (!active)
            {
                ownerFormEventSource = Source;
                ownerFormEventSource.OwnerFormChanged += OnOwnerFormChanged;
            }
            active = true;
            multiplier = speed;
            remaining = duration;
            ReportSound(Source.transform.position);
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (!active) return;
            remaining -= deltaTime;
            if (remaining <= Epsilon) ClearEffects();
        }

        protected override void ClearEffects()
        {
            if (ownerFormEventSource != null)
            {
                ownerFormEventSource.OwnerFormChanged -= OnOwnerFormChanged;
                ownerFormEventSource.EndPhaseDash(this);
            }
            else if (active && Source != null) Source.EndPhaseDash(this);
            ownerFormEventSource = null;
            active = false;
            remaining = 0f;
            multiplier = 1f;
        }

        // 영혼 전환·직접 빙의에서는 진행 중인 한시 효과를 즉시 종료한다(2026-11-10 결정).
        private void OnOwnerFormChanged() => ClearEffects();
    }
}
