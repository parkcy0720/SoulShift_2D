namespace SoulShift.Combat
{
    /// <summary>
    /// 적이 지금 쓸 스킬 레벨을 알려 준다(1~3, FR-S11). 스킬 코드는 스킬을 쓰는 순간
    /// 시전자에서 GetComponentInParent&lt;IEnemySkillLevelSource&gt;()를 찾아 CurrentSkillLevel을 읽으면 된다.
    /// 값은 질의할 때마다 계산되므로 이미 살아 있는 적도 올라간 레벨을 쓴다.
    /// </summary>
    public interface IEnemySkillLevelSource
    {
        int CurrentSkillLevel { get; }
    }
}
