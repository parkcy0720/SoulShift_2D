using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// #294 회복 장막. 주기마다 플레이어를 따라다니는 장막을 하나 펼치고, 지속시간 동안 tick마다 소유자 회복을 요청한다.
    /// 장막은 항상 하나이며 다시 발동하면 지속시간과 레벨 수치를 갱신한다(중첩 없음).
    /// HP·최대 HP 상한·영혼/정지 거부는 Source.TryHealOwner 너머의 A HP 시스템이 판단한다.
    /// 영혼 상태에서도 장막은 발동·유지되며 회복 요청만 거부된다(2026-11-09 사용자 결정).
    /// 적 시전자는 회복 대상이 없으므로 발동하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MageHealVeilSkill : AutoSkillBehaviour
    {
        // 프레임 시간 누적 오차로 마지막 tick이 만료와 같은 프레임에 빠지지 않게 하는 허용치.
        private const float TickEpsilon = 0.0001f;

        [Header("Optional temporary presentation")]
        [SerializeField] private Sprite veilSprite;
        [SerializeField] private Color veilColor = new Color(0.45f, 1f, 0.6f, 0.45f);

        private Veil veil;

        public bool HasActiveVeil => veil != null;
        public float VeilRemaining => veil != null ? veil.Remaining : 0f;
        public float VeilHealPerTick => veil != null ? veil.Heal : 0f;
        public Vector2 VeilPosition => veil != null ? veil.Position : Vector2.zero;
        public GameObject VeilVisual => veil != null ? veil.Visual : null;

        protected override bool RequiresDamage => false;

        protected override void Cast(int level)
        {
            if (Source.IsEnemyCaster) return;
            if (!TryRead(level, "heal", out var heal) || !MageEffectUtility.Positive(heal)
                || !TryRead(level, "duration", out var duration) || !MageEffectUtility.Positive(duration)
                || !TryRead(level, "tick_interval", out var tick) || !MageEffectUtility.Positive(tick)
                || !TryRead(level, "radius", out var radius) || !MageEffectUtility.Positive(radius)) return;

            var position = (Vector2)Source.transform.position;
            if (veil == null)
            {
                veil = new Veil { TickRemaining = tick };
            }
            else
            {
                // 갱신은 이미 진행한 tick 시간을 버리지 않는다. 짧아진 간격만 반영한다.
                veil.TickRemaining = Mathf.Min(veil.TickRemaining, tick);
                if (!Mathf.Approximately(veil.Radius, radius)) RemoveVisual();
            }
            veil.Remaining = duration;
            veil.TickInterval = tick;
            veil.Heal = heal;
            veil.Radius = radius;
            veil.Position = position;
            ReportSound(position);
            if (veil.Visual == null)
                veil.Visual = MageEffectUtility.Visual("Skill Heal Veil", veilSprite, position, radius * 2f,
                    veilColor, Source.transform);
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (veil == null) return;
            var version = RuntimeVersion;
            var remainingStep = Mathf.Min(deltaTime, veil.Remaining);
            while (remainingStep + TickEpsilon >= veil.TickRemaining)
            {
                var step = veil.TickRemaining;
                remainingStep = Mathf.Max(0f, remainingStep - step);
                veil.Remaining = Mathf.Max(0f, veil.Remaining - step);
                veil.TickRemaining = veil.TickInterval;
                // 거부(영혼·만피·정지)여도 장막과 tick은 그대로 진행한다.
                var healed = Source.TryHealOwner(veil.Heal);
                if (this != null && IsRuntimeCurrent(version) && healed) ReportSound(Source.transform.position, true);
                if (this == null || !IsRuntimeCurrent(version) || veil == null) return;
            }
            veil.Remaining = Mathf.Max(0f, veil.Remaining - remainingStep);
            veil.TickRemaining -= remainingStep;
            if (veil.Remaining <= TickEpsilon)
            {
                ClearEffects();
                return;
            }
            Follow();
        }

        protected override void ClearEffects()
        {
            RemoveVisual();
            veil = null;
        }

        private void Follow()
        {
            veil.Position = Source.transform.position;
            if (veil.Visual == null) return;
            var z = veil.Visual.transform.position.z;
            veil.Visual.transform.position = new Vector3(veil.Position.x, veil.Position.y, z);
        }

        private void RemoveVisual()
        {
            if (veil == null) return;
            MageEffectUtility.RemoveVisual(veil.Visual);
            veil.Visual = null;
        }

        private sealed class Veil
        {
            public float Remaining, TickRemaining, TickInterval, Heal, Radius;
            public Vector2 Position;
            public GameObject Visual;
        }
    }
}
