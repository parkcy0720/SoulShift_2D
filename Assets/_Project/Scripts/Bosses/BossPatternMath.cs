namespace SoulShift.Bosses
{
    /// <summary>패턴 공통 계산. 유니티 객체를 몰라 EditMode에서 그대로 시험한다.</summary>
    public static class BossPatternMath
    {
        /// <summary>
        /// 패턴 한 번의 피해 = 보스 공격력 × 패턴 배율 × 난이도 배율(EnemyLifecycle2D.DamageMultiplier).
        /// 곱하는 순서를 바꾸지 않는다(기존 돌진·방사형·충격파 피해 수치와 부동소수점까지 같아야 한다).
        /// </summary>
        public static float ScaledDamage(float attackDamage, float patternMultiplier, float difficultyMultiplier)
        {
            return attackDamage * patternMultiplier * difficultyMultiplier;
        }
    }
}
