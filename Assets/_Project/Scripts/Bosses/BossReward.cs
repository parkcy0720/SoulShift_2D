using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 처치 보상을 받는 쪽(플레이어 HP)이 구현하는 작은 계약. 플레이어에 공개 HP 회복 API가 생기면 그것을 부르는 어댑터를 만든다(A 요청).
    /// 영혼 상태처럼 몸이 없으면 MaxHp를 0으로 돌려주면 된다(회복 요청이 나가지 않는다: 영혼 상태에서는 HP 보상을 받지 못한다, 임시·TBD).
    /// </summary>
    public interface IBossRewardHealReceiver
    {
        float CurrentHp { get; }
        float MaxHp { get; }

        /// <summary>이미 현재 최대 HP를 넘지 않게 잘린 양만큼 회복한다. 거절(영혼 상태·게임 오버·일시정지 등)이면 false이며 오류가 아니다.</summary>
        bool Heal(float amount);
    }

    /// <summary>보스 보상 계산. 씬과 무관한 순수 로직이다.</summary>
    public static class BossRewardMath
    {
        /// <summary>지급할 코인. 0 이하는 지급하지 않는다.</summary>
        public static int CoinAmount(int rewardCoin) => Mathf.Max(0, rewardCoin);

        /// <summary>
        /// 실제로 회복할 HP. 보상 HP를 현재 최대 HP를 넘지 않게 자른다(임시, TBD).
        /// 보상이 0 이하이거나 최대 HP가 0 이하(영혼 상태·값 없음)이거나 이미 만피면 0이다.
        /// </summary>
        public static float HealAmount(float currentHp, float maxHp, int rewardHp)
        {
            if (rewardHp <= 0 || float.IsNaN(currentHp) || float.IsNaN(maxHp) || !(maxHp > 0f)) return 0f;

            var missing = maxHp - Mathf.Max(0f, currentHp);
            return missing <= 0f ? 0f : Mathf.Min(rewardHp, missing);
        }
    }
}
