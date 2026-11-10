namespace SoulShift.Combat
{
    /// <summary>
    /// 플레이어 기본 공격 피해 배율을 알려 준다(#293 AD-S04 "전장의 포효"). 제안, 팀 합의 대기.
    /// Player 오브젝트에 이 인터페이스를 구현한 컴포넌트를 붙이면 PlayerAutoAttackController가 기본 공격 피해를
    /// body.AttackDamage × AttackMultiplier로 만든다. 없으면 배율 1이다.
    /// 계약: 1이면 변화 없음. 0 이하·NaN·무한대는 1로 취급된다(<see cref="PlayerAttackModifierRules.Resolve"/>).
    /// 값은 공격할 때마다 읽으므로 중간에 바꾸면 다음 공격부터 반영된다. 적용 대상은 기본 공격뿐이며 스킬 피해는 포함하지 않는다.
    /// </summary>
    public interface IPlayerAttackModifier
    {
        float AttackMultiplier { get; }
    }
}
