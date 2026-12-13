using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 빙의 스택 보너스 계산(#424, 기획서 §18.3·§18.6). 상태가 없는 순수 함수만 둔다.
    /// 10·20·30스택마다 기본값의 10%씩 누적 상향(#621, 2026-11-27 회의: 최대 50→30, 5%→10%)하고, 임계 사이에서는 변하지 않는다.
    /// 단계 간격·상한·비율은 기획서 §18.3 확정값(플레이테스트 후 조정)이라 호출하는 쪽(PossessionStacks의 Inspector)이 넘긴다.
    /// </summary>
    public static class PossessionStackRules
    {
        public const int DefaultStep = 10;
        public const int DefaultMaxStacks = 30;
        public const float DefaultBonusRate = 0.1f;

        /// <summary>집계 상한(30)을 넘지 않게 자른다. 음수는 0이다.</summary>
        public static int Clamp(int stacks, int maxStacks) => Mathf.Clamp(stacks, 0, Mathf.Max(0, maxStacks));

        /// <summary>도달한 임계 단계 수. 0~9스택은 0, 10~19는 1, 20~29는 2, 30은 3. 상한 이후에도 3이다.</summary>
        public static int Tier(int stacks, int step, int maxStacks)
        {
            if (step <= 0) return 0;
            return Clamp(stacks, maxStacks) / step;
        }

        /// <summary>기본값에 곱하는 배율. 단계마다 bonusRate가 더해진다(30스택, 10% → 1.3).</summary>
        public static float Multiplier(int stacks, int step, int maxStacks, float bonusRate)
        {
            return 1f + Tier(stacks, step, maxStacks) * Mathf.Max(0f, bonusRate);
        }

        /// <summary>스택이 반영된 최대 HP. 정수로 반올림한다(일반 반올림, .5는 올림).</summary>
        public static float ScaledMaxHp(float baseMaxHp, int stacks, int step, int maxStacks, float bonusRate)
        {
            var scaled = baseMaxHp * Multiplier(stacks, step, maxStacks, bonusRate);
            return Mathf.Max(1f, Mathf.Floor(scaled + 0.5f));
        }

        /// <summary>스택이 반영된 기본 공격력. 소수를 유지한다.</summary>
        public static float ScaledAttack(float baseAttack, int stacks, int step, int maxStacks, float bonusRate)
        {
            return baseAttack * Multiplier(stacks, step, maxStacks, bonusRate);
        }

        /// <summary>이전 스택에서 새 스택으로 올라가며 새 임계 단계에 도달했는지.</summary>
        public static bool ReachedNewTier(int previousStacks, int newStacks, int step, int maxStacks)
        {
            return Tier(newStacks, step, maxStacks) > Tier(previousStacks, step, maxStacks);
        }
    }
}
