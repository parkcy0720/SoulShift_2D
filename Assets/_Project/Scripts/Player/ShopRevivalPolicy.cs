namespace SoulShift.Player
{
    /// <summary>영혼 제한 시간이 끝났을 때의 처리 결과(#420).</summary>
    public enum SoulExpiryOutcome
    {
        /// <summary>부활권이 없다. 기존대로 게임 오버.</summary>
        GameOver,

        /// <summary>부활권 1개를 쓰고 마지막 빙의 육체로 복귀한다.</summary>
        ReturnToLastBody,

        /// <summary>부활권 1개를 쓰고 빙의 이력이 없어 영혼 상태로 시간을 늘린다.</summary>
        ExtendSoul,
    }

    /// <summary>
    /// 부활권 만료 판정 정책(01 §18.1, AD-SH07). 숫자는 이 클래스 한 곳에서만 정한다.
    /// 육체 HP 0(#620 이후 영혼 복귀)과 중간 보스 120초 만료는 영혼 만료 경로를 거치지 않으므로 여기에 오지 않는다.
    /// </summary>
    public static class ShopRevivalPolicy
    {
        /// <summary>한 번의 만료에 쓰는 부활권 수.</summary>
        public const int TicketsPerExpiry = 1;

        /// <summary>빙의 이력이 없을 때 영혼 상태를 늘려 주는 시간(초). ShopRevival Inspector 기본값이다.</summary>
        public const float DefaultExtendSeconds = 30f;

        public static SoulExpiryOutcome Decide(int tickets, bool hasLastBody)
        {
            if (tickets < TicketsPerExpiry) return SoulExpiryOutcome.GameOver;
            return hasLastBody ? SoulExpiryOutcome.ReturnToLastBody : SoulExpiryOutcome.ExtendSoul;
        }

        /// <summary>Inspector 값이 0 이하·NaN이면 기본값으로 되돌린다.</summary>
        public static float ResolveExtendSeconds(float configured) =>
            configured > 0f && !float.IsInfinity(configured) ? configured : DefaultExtendSeconds;
    }
}
