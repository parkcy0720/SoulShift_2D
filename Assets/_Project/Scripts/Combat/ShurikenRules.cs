namespace SoulShift.Combat
{
    /// <summary>
    /// 플레이어 육체 암살자 표창(#260)의 순수 규칙. 임시 결정(TBD): 표창 1발의 피해는 암살자 기존 기본 공격 피해와
    /// 영혼 상태 기본 공격 피해 중 낮은 값이다(영혼 공격 이하, 기존이 더 낮으면 기존 값 유지).
    /// </summary>
    public static class ShurikenRules
    {
        /// <summary>표창 한 발의 피해. 육체 피해가 유효하지 않으면 0, 영혼 피해가 유효하지 않으면(0 이하·NaN) 상한을 적용하지 않는다.</summary>
        public static float Damage(float bodyAttackDamage, float soulAttackDamage)
        {
            if (!(bodyAttackDamage > 0f) || float.IsInfinity(bodyAttackDamage)) return 0f;
            if (!(soulAttackDamage > 0f) || float.IsInfinity(soulAttackDamage)) return bodyAttackDamage;
            return bodyAttackDamage < soulAttackDamage ? bodyAttackDamage : soulAttackDamage;
        }
    }
}
