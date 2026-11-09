namespace SoulShift.Combat
{
    /// <summary>플레이어 기본 공격 배율의 순수 규칙. 임시 결정(TBD): 유효하지 않은 배율은 1로 처리한다.</summary>
    public static class PlayerAttackModifierRules
    {
        /// <summary>배율을 해석한다. 0 이하·NaN·무한대는 1.</summary>
        public static float Resolve(float multiplier)
        {
            if (!(multiplier > 0f) || float.IsInfinity(multiplier)) return 1f;
            return multiplier;
        }

        /// <summary>기본 피해에 배율을 곱한다. 배율이 1이면 기본 피해를 그대로 돌려준다.</summary>
        public static float Apply(float baseDamage, float multiplier) => baseDamage * Resolve(multiplier);
    }
}
