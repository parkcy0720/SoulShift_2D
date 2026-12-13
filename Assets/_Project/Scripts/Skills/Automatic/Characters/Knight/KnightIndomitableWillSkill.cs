using System;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// #292 불굴의 의지(2026-11-10 결정, 01 §16). 피격 때마다 쿨타임 없이 확률로 해당 피해를 전부 방어한다.
    /// 확률은 Lv1 5% → Lv10 20%로 레벨마다 일정하게 증가한다(effect "block_chance", 0~1). 죽을 피해에만 한정하지 않는다.
    /// 막힌 피해는 HP와 가시 갑주 반사에 반영되지 않고 <see cref="Blocked"/>와 연출만 남는다.
    /// 영혼 무적·120초 만료 패배는 TakeDamage 거부/별도 경로라 이 필터와 무관하다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KnightIndomitableWillSkill : PlayerDamageFilterSkill
    {
        /// <summary>가시 갑주(0)보다 먼저 평가해 전부 방어된 피해를 감소·반사 단계에 넘기지 않는다.</summary>
        public const int FilterOrder = -100;

        [Header("Optional temporary presentation")]
        [SerializeField] private Sprite blockSprite;
        [SerializeField, Min(0.01f)] private float blockVisualSize = 1.6f;
        [SerializeField, Min(0.01f)] private float blockVisualDuration = 0.35f;

        private readonly SkillSpriteEffects effects = new SkillSpriteEffects();
        private Func<float> random = () => UnityEngine.Random.value;

        public override int Order => FilterOrder;

        /// <summary>이 컴포넌트가 지금까지 막은 피해 횟수(진단·테스트용 누계).</summary>
        public int BlockedCount { get; private set; }

        /// <summary>마지막으로 막은 원래 피해량.</summary>
        public float LastBlockedAmount { get; private set; }

        public int EffectVisualCount => effects.Count;

        /// <summary>(막은 피해량, 공격자). 방어 연출·HUD가 구독한다.</summary>
        public event Action<float, GameObject> Blocked;

        /// <summary>테스트·정책용. 0 이상 1 미만 난수를 돌려주는 함수를 지정한다. null이면 UnityEngine.Random.</summary>
        public void SetRandomSource(Func<float> source) => random = source ?? (() => UnityEngine.Random.value);

        public override float Filter(in PlayerDamageContext context)
        {
            if (!TryReadActive("block_chance", out var chance) || !(chance > 0f) || float.IsInfinity(chance)) return context.CurrentAmount;
            if (!(context.CurrentAmount > 0f)) return context.CurrentAmount;
            // chance >= 1은 항상 방어. 난수는 [0,1)이라 chance 0은 위에서 걸러진다.
            if (!(random() < chance)) return context.CurrentAmount;

            BlockedCount++;
            LastBlockedAmount = context.OriginalAmount;
            var center = (Vector2)Source.transform.position;
            effects.Spawn(blockSprite, Source.transform, center, center, blockVisualSize * 0.6f, blockVisualSize,
                blockVisualDuration);
            ReportSound(center);
            ReportSound(center, true);
            Blocked?.Invoke(context.OriginalAmount, context.Source);
            return 0f;
        }

        protected override void AdvancePresentation(float deltaTime) => effects.Advance(deltaTime);
        protected override void ClearEffects() => effects.Clear();
    }
}
