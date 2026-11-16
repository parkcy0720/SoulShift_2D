namespace SoulShift.Player
{
    /// <summary>E 입력 한 번이 실행할 동작. 한 번에 하나만 선택된다.</summary>
    public enum PossessionInteraction
    {
        None,
        Possess,
        OpenChest,
        LeaveBody
    }

    /// <summary>
    /// E 판정 순서(#53 확정, #422 개정 §18.2)를 상태 없이 계산한다.
    /// 1) 열 수 있는 상자와 유효 시체가 모두 범위 안이면 더 가까운 쪽. 같은 거리면 빙의를 우선한다.
    /// 2) 시체만 있으면 빙의, 상자만 있으면 자발 이탈 대신 상자를 연다(영혼 상태도 같다).
    /// 3) 둘 다 없으면 육체 상태에서만 자발 이탈, 영혼 상태는 아무 동작도 하지 않는다.
    /// 거리는 제곱 거리면 되고, 없는 대상은 hasX를 false로 넘긴다.
    /// </summary>
    public static class PossessionInteractionRules
    {
        public static PossessionInteraction Choose(
            bool hasCorpse, float corpseSqrDistance, bool hasChest, float chestSqrDistance, bool isBody)
        {
            if (hasCorpse && hasChest)
                return corpseSqrDistance <= chestSqrDistance ? PossessionInteraction.Possess : PossessionInteraction.OpenChest;
            if (hasCorpse) return PossessionInteraction.Possess;
            if (hasChest) return PossessionInteraction.OpenChest;
            return isBody ? PossessionInteraction.LeaveBody : PossessionInteraction.None;
        }
    }
}
