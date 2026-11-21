namespace SoulShift.MapEffects
{
    /// <summary>보스 맵 환경 효과 종류(명세서 20.2). None은 효과 없는 일반 맵이다. 값 순서를 바꾸지 않는다.</summary>
    public enum MapEffectMap
    {
        None = 0,
        Lava = 1,
        Platform = 2,
        FearGraveyard = 3,
        ManaRuins = 4
    }

    /// <summary>면역 판정에 쓰는 플레이어 몸. 육체 4종과 영혼이다. Unknown은 판정 불가(면역 아님)다.</summary>
    public enum MapEffectBody
    {
        Unknown = 0,
        Knight = 1,
        Mage = 2,
        Assassin = 3,
        Golem = 4,
        Soul = 5
    }
}
