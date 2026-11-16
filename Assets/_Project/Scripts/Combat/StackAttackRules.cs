namespace SoulShift.Combat
{
    /// <summary>수리검 피해 상한과 빙의 스택 공격력 배율의 적용 순서(#424 후속). 기본은 현재 동작인 상한 먼저.</summary>
    public enum ShurikenStackPolicy
    {
        /// <summary>상한(영혼 기본 공격 피해)을 기본 피해에 먼저 적용하고 스택 배율을 그 뒤에 곱한다. 현재 동작 유지. 상한을 넘을 수 있다.</summary>
        CapBeforeMultiplier = 0,

        /// <summary>스택 배율을 먼저 곱하고 상한을 마지막에 적용한다. 수리검 피해는 상한을 넘지 않는다(암살자는 스택 효과가 사라진다).</summary>
        CapAfterMultiplier = 1,
    }

    /// <summary>
    /// 빙의 스택 공격력 배율을 기본 공격 피해에 곱하는 순수 규칙(#424 후속, 기획서 §18.3). 상태가 없다.
    /// 배율 값 자체는 PossessionStacks(A)가 계산해 넘긴다. 스킬 피해에는 쓰지 않는다.
    /// </summary>
    public static class StackAttackRules
    {
        /// <summary>스택 배율을 해석한다. 0 이하·NaN·무한대는 1(스택 없음과 같다).</summary>
        public static float Resolve(float stackMultiplier)
        {
            if (!(stackMultiplier > 0f) || float.IsInfinity(stackMultiplier)) return 1f;
            return stackMultiplier;
        }

        /// <summary>기본 피해에 스택 배율을 곱한다. 배율이 1이면 입력을 그대로 돌려준다.</summary>
        public static float Apply(float baseDamage, float stackMultiplier) => baseDamage * Resolve(stackMultiplier);

        /// <summary>수리검 한 발의 피해(스택 배율 포함, 다른 modifier 이전). 정책에 따라 상한과 배율의 순서가 바뀐다.</summary>
        public static float ShurikenDamage(float bodyAttackDamage, float damageLimit, float stackMultiplier, ShurikenStackPolicy policy)
        {
            if (policy == ShurikenStackPolicy.CapAfterMultiplier)
            {
                return ShurikenRules.Damage(Apply(bodyAttackDamage, stackMultiplier), damageLimit);
            }

            return Apply(ShurikenRules.Damage(bodyAttackDamage, damageLimit), stackMultiplier);
        }
    }
}
