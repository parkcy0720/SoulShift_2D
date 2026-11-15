using System;

namespace SoulShift.Combat
{
    /// <summary>
    /// 플레이어 육체가 실제로 HP 피해를 받은 직후를 알리는 쪽(PlayerStateController, #298 가시 갑주 반사용).
    /// 필터 호스트와 분리해 두어 필터만 등록하는 호스트 구현은 이 계약을 몰라도 된다.
    /// </summary>
    public interface IPlayerDamageNotifier
    {
        /// <summary>HP에 반영된 피해(Applied &gt; 0)마다 한 번. 전부 방어·영혼·정지로 거부된 피해에는 호출되지 않는다.</summary>
        event Action<PlayerDamageResult> Damaged;
    }
}
