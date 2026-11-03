namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 처치 보상 HP를 받는 쪽(플레이어)이 구현하는 작은 계약. 상한(최대 HP) 자르기와 영혼 상태·일시정지·게임 오버 거절은 구현 쪽(Heal)이 한 곳에서 처리한다.
    /// 보상량을 그대로 넘기고, 반환값 false(거절·이미 최대 HP)는 오류가 아니다.
    /// </summary>
    public interface IBossRewardHealReceiver
    {
        bool Heal(float amount);
    }

    /// <summary>보스 보상 계산. 씬과 무관한 순수 로직이다.</summary>
    public static class BossRewardMath
    {
        /// <summary>지급할 코인. 0 이하는 지급하지 않는다.</summary>
        public static int CoinAmount(int rewardCoin) => rewardCoin > 0 ? rewardCoin : 0;
    }
}
