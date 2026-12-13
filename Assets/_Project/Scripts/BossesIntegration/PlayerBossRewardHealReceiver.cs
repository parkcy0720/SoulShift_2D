using SoulShift.Player;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 보상 HP를 PlayerStateController.Heal(#233)에 그대로 넘기는 어댑터. 최대 HP 자르기·영혼·일시정지·게임 오버·만피 거절은
    /// Heal이 한 곳에서 처리하며 false는 오류가 아니다. Player/는 수정하지 않는다.
    /// </summary>
    public sealed class PlayerBossRewardHealReceiver : IBossRewardHealReceiver
    {
        private readonly PlayerStateController state;

        public PlayerBossRewardHealReceiver(PlayerStateController playerState) => state = playerState;

        /// <summary>이 어댑터가 감싼 플레이어 상태.</summary>
        public PlayerStateController State => state;

        public bool Heal(float amount) => state != null && state.Heal(amount);
    }
}
