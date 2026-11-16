using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 플레이어 최대 HP 합산 규칙(#419). 상태가 없는 순수 함수만 둔다.
    /// 최대 HP = 기본 HP + 빙의 스택 보너스(#424, PossessionStacks.GetMaxHp가 이미 합친 값) + 상점 가산(최대 체력 증가).
    /// 직접 빙의의 HP 비율은 이 합산 최대 HP를 기준으로 계산한다(PlayerStateController.EnterBody).
    /// </summary>
    public static class PlayerMaxHpRules
    {
        /// <summary>스택이 반영된 최대 HP에 상점 가산을 더한다. 음수 가산은 0으로 보고, 결과는 최소 1이다.</summary>
        public static float Total(float stackedMaxHp, float shopBonus)
        {
            return Mathf.Max(1f, stackedMaxHp + Mathf.Max(0f, shopBonus));
        }

        /// <summary>
        /// 구매 횟수와 증가량으로 상점 가산 합계를 구한다. 횟수는 한 판 한도(maxPurchases)에서 자르고(0이면 제한 없음), 음수는 0이다.
        /// 한도·증가량은 상품 데이터(ShopProduct)가 기준이라 호출하는 쪽이 넘긴다.
        /// </summary>
        public static float ShopBonus(int purchaseCount, float amountPerPurchase, int maxPurchases)
        {
            var count = Mathf.Max(0, purchaseCount);
            if (maxPurchases > 0) count = Mathf.Min(count, maxPurchases);
            return count * Mathf.Max(0f, amountPerPurchase);
        }

        /// <summary>한 판 구매 한도에 막히는지. 한도가 0이면 제한 없음이다.</summary>
        public static bool IsPurchaseBlocked(int purchaseCount, int maxPurchases)
        {
            return maxPurchases > 0 && purchaseCount >= maxPurchases;
        }
    }
}
