namespace SoulShift.Combat
{
    /// <summary>
    /// 상점 쉴드(#416)를 받는 쪽(PlayerStateController). 쉴드 중에는 플레이어가 무적과 같이
    /// 피해·기절·둔화·밀쳐내기·끌어당김을 받지 않는다. 영혼 제한 시간(붕괴) 감소는 그대로다.
    /// 쉴드 실행기(SoulShift.ShopShield)는 Player 어셈블리를 직접 참조할 수 없어 이 인터페이스로만 접근한다.
    /// </summary>
    public interface IPlayerShieldHost
    {
        /// <summary>지금 쉴드가 켜져 있는지. 새 판 시작·사망 때 호스트가 스스로 끈다.</summary>
        bool IsShielded { get; }

        /// <summary>쉴드를 켜거나 끈다. 시간 관리는 호출자(쉴드 실행기)가 한다.</summary>
        void SetShielded(bool on);
    }
}
