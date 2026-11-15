namespace SoulShift.Combat
{
    /// <summary>
    /// 피해 필터를 명시적으로 등록받는 쪽(PlayerStateController). 스킬 오브젝트가 플레이어의 자식이 아니어도
    /// 같은 필터가 동작하도록 한다(#292·#298). 같은 필터를 중복 등록해도 한 번만 호출된다.
    /// </summary>
    public interface IPlayerDamageFilterHost
    {
        void RegisterDamageFilter(IPlayerDamageFilter filter);
        void UnregisterDamageFilter(IPlayerDamageFilter filter);
    }
}
