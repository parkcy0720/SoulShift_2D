using System;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// #298 가시 갑주(2026-11-10 결정, 01 §16). 15초마다 5초 동안 켜지는 자동 주기 효과이며 상시 적용이 아니다.
    /// 켜진 동안 ① 받는 피해를 감소(Lv1 20% → Lv10 40%)하고 ② 실제로 HP 피해를 받았을 때 방어 전 원래 피해의
    /// 일부(반사율 Lv1 30% → Lv10 100%)를 공격자에게 돌려준다. 두 값은 레벨마다 일정하게 증가한다.
    /// <list type="bullet">
    /// <item>감소는 #363 피해 필터(Order 0)다. 불굴의 의지(Order -100)가 전부 막은 피해는 이 필터까지 오지 않는다.</item>
    /// <item>반사는 <see cref="IPlayerDamageNotifier.Damaged"/>(HP에 실제로 반영된 피해)에서만 일어난다.
    /// 그래서 불굴로 전부 막힌 피해·영혼 무적·정지 중 거부된 피해는 반사하지 않는다.</item>
    /// <item>공격자가 없는 환경·바닥 피해(Source null)는 반사하지 않는다. 반사 피해는 <c>IsReflected</c>를 달아 보내며
    /// 플레이어에게 되돌아오지 않는다(무한 반사 없음).</item>
    /// <item>효과가 켜진 순간의 수치를 그 효과가 끝날 때까지 유지한다. 활성 중 레벨업해도 다음 발동부터 반영된다.</item>
    /// <item>직접 빙의(육체→다른 육체)하면 진행 중인 효과를 즉시 끝낸다. 스킬 상실·새 런·비활성화도 즉시 끝낸다.
    /// 공통 정지 중에는 지속시간이 흐르지 않는다.</item>
    /// <item>플레이어 전용이다. 적 시전자 설정이어도 발동하지 않는다.</item>
    /// </list>
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GolemThornArmorSkill : PlayerDamageFilterSkill
    {
        /// <summary>불굴의 의지(-100) 뒤, 일반 감소 단계(0).</summary>
        public const int FilterOrder = 0;

        [Header("Optional temporary presentation")]
        [SerializeField] private Sprite armorSprite;
        [SerializeField] private Color armorColor = new Color(1f, 1f, 1f, 0.7f);
        [SerializeField, Min(0.01f)] private float armorVisualSize = 2.2f;

        private Armor armor;
        private IPlayerDamageNotifier notifier;
        private object lastBodyToken;

        public override int Order => FilterOrder;

        public bool IsArmorActive => armor != null;
        public float ArmorRemaining => armor != null ? armor.Remaining : 0f;
        public float ArmorReduction => armor != null ? armor.Reduction : 0f;
        public float ArmorReflectRate => armor != null ? armor.Reflect : 0f;
        public GameObject ArmorVisual => armor != null ? armor.Visual : null;

        /// <summary>지금까지 반사한 횟수·마지막 반사 피해량(진단·테스트용).</summary>
        public int ReflectCount { get; private set; }
        public float LastReflectedAmount { get; private set; }

        /// <summary>(반사 피해량, 공격자). 반사 연출·HUD가 구독한다.</summary>
        public event Action<float, GameObject> Reflected;

        // 주기 발동(Step)과 피해 필터 등록·반사 구독을 함께 쓴다.
        protected override void Update()
        {
            SyncHost();
            SyncNotifier();
            Step(Time.deltaTime);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            SyncNotifier();
        }

        protected override void OnDisable()
        {
            Unsubscribe();
            base.OnDisable();
        }

        protected override void OnDestroy()
        {
            Unsubscribe();
            base.OnDestroy();
        }

        protected override void Cast(int level)
        {
            if (Source.IsEnemyCaster) return;
            if (!TryRead(level, "duration", out var duration) || !Positive(duration)
                || !TryRead(level, "damage_reduction", out var reduction) || float.IsNaN(reduction)
                || float.IsInfinity(reduction) || reduction < 0f || reduction >= 1f
                || !TryRead(level, "reflect_rate", out var reflect) || float.IsNaN(reflect)
                || float.IsInfinity(reflect) || reflect < 0f) return;

            // 이미 켜져 있으면 지속시간과 수치만 새로 갱신하고 중첩하지 않는다.
            if (armor == null) armor = new Armor();
            armor.Remaining = duration;
            armor.Reduction = reduction;
            armor.Reflect = reflect;
            lastBodyToken = Source.OwnerBodyToken;
            if (armor.Visual == null)
                armor.Visual = MageEffectUtility.Visual("Skill Thorn Armor", armorSprite, Source.transform.position,
                    armorVisualSize, armorColor, Source.transform);
            ReportSound(Source.transform.position);
        }

        protected override void AdvanceEffects(float deltaTime)
        {
            if (armor == null) return;

            // 직접 빙의(육체→다른 육체)면 진행 중인 효과를 끝낸다. 영혼을 거치는 빙의는 해당하지 않는다.
            var token = Source.OwnerBodyToken;
            var swapped = token != null && lastBodyToken != null && !ReferenceEquals(token, lastBodyToken);
            lastBodyToken = token;
            if (swapped)
            {
                ClearEffects();
                return;
            }

            armor.Remaining -= deltaTime;
            if (armor.Remaining <= 0f)
            {
                ClearEffects();
                return;
            }

            if (armor.Visual != null)
            {
                var z = armor.Visual.transform.position.z;
                var p = Source.transform.position;
                armor.Visual.transform.position = new Vector3(p.x, p.y, z);
            }
        }

        protected override void ClearEffects()
        {
            if (armor == null) return;
            MageEffectUtility.RemoveVisual(armor.Visual);
            armor = null;
        }

        public override float Filter(in PlayerDamageContext context)
        {
            if (armor == null || !TryReadActive("interval", out _) || !(context.CurrentAmount > 0f)) return context.CurrentAmount;
            return context.CurrentAmount * (1f - armor.Reduction);
        }

        private void OnDamaged(PlayerDamageResult result)
        {
            if (armor == null || !TryReadActive("interval", out _) || !(result.AppliedAmount > 0f)) return;

            // 공격자 없는 환경·바닥 피해와 파괴된 공격자는 반사하지 않는다.
            var attacker = result.Source;
            if (attacker == null || attacker == Source.gameObject) return;

            var amount = result.OriginalAmount * armor.Reflect;
            if (!Positive(amount)) return;

            var target = attacker.GetComponentInParent<IDamageable>();
            if (target == null || !target.IsAlive) return;

            if (!target.TryTakeDamage(new DamageInfo(amount, Source.gameObject, ImpactStyle.Heavy, true))) return;
            ReflectCount++;
            LastReflectedAmount = amount;
            ReportSound(attacker.transform.position, true);
            Reflected?.Invoke(amount, attacker);
        }

        /// <summary>Source의 피해 알림에 구독한다. Update가 매 프레임 호출하며, 구성 직후 즉시 필요할 때 직접 호출한다.</summary>
        public void SyncNotifier()
        {
            var next = Source != null ? Source.DamageNotifier : null;
            if (ReferenceEquals(next, notifier)) return;
            Unsubscribe();
            notifier = next;
            if (notifier != null) notifier.Damaged += OnDamaged;
        }

        private void Unsubscribe()
        {
            if (notifier == null) return;
            notifier.Damaged -= OnDamaged;
            notifier = null;
        }

        private static bool Positive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);

        private sealed class Armor
        {
            public float Remaining, Reduction, Reflect;
            public GameObject Visual;
        }
    }
}
