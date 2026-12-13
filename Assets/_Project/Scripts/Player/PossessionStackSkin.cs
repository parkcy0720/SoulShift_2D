namespace SoulShift.Player
{
    /// <summary>
    /// 30스택(상한) 스킨(#426·#621, 기획서 §18.3). 육체 종류의 스택이 상한에 닿으면 그 육체는 스킨 외형을 쓴다.
    /// 스킨 외형은 원래 ID 뒤에 <see cref="Suffix"/>를 붙인 ID(예: knight_stack50)로 등록한다. 스택은 판마다 초기화되므로 새 판에는 원래 외형으로 돌아간다.
    /// </summary>
    public static class PossessionStackSkin
    {
        // 외형 ID 접미사는 50스택 시절 이름을 그대로 둔다(에셋·프리팹 참조 유지). 실제 적용 시점은 PossessionStacks.MaxStacks(30, #621)다.
        public const string Suffix = "_stack50";

        public static string SkinId(string bodyId) => bodyId + Suffix;

        /// <summary>
        /// 이 육체 종류가 30스택(상한)에 도달했고 스킨이 드러났는지. 도달한 뒤 그 육체를 입고 빙의 연출·능력 선택이 끝나야 드러난다
        /// (<see cref="PossessionStacks.SkinRevealed"/>). 그전까지는 원래 외형을 쓴다.
        /// </summary>
        public static bool IsActive(PossessionStacks stacks, BodyDefinition body) =>
            stacks != null && body != null && !string.IsNullOrEmpty(body.Id)
            && stacks.GetStacks(body) >= stacks.MaxStacks && stacks.IsSkinRevealed(body.Id);

        /// <summary>스킨이 활성이면 스킨 ID, 아니면 원래 ID. 외형이 등록됐는지는 호출하는 쪽이 확인하고 없으면 원래 ID로 되돌린다.</summary>
        public static string PreferredId(PossessionStacks stacks, BodyDefinition body) =>
            body == null ? null : IsActive(stacks, body) ? SkinId(body.Id) : body.Id;
    }
}
