using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// E로 열 수 있는 보스 상자가 구현하는 계약(#422, 기획서 §18.2). 상자의 생성·유지·보상 드롭·선택창은
    /// 상자 담당(#421, B)이 맡고, 플레이어 쪽(PossessionSystem)은 이 인터페이스로만 상자를 읽고 연다.
    /// IPossessableCorpse와 같이 상자 오브젝트는 Trigger Collider2D와 이 인터페이스를 구현한 컴포넌트를 함께 가진다.
    /// </summary>
    public interface IOpenableChest
    {
        /// <summary>가장 가까운 대상을 고를 때 쓰는 월드 위치.</summary>
        Vector2 Position { get; }

        /// <summary>
        /// 지금 E로 열 수 있는지. 이미 열려 선택이 끝난 상자·선택창이 열려 있는 상자는 false.
        /// 새 종류를 받을 슬롯이 없어 선택을 미룬 상자는 슬롯을 비운 뒤 다시 true여야 한다(§18.2).
        /// </summary>
        bool CanOpen { get; }

        /// <summary>
        /// 상자를 연다. 최초 개봉이면 코인·물약 드롭과 선택창, 선택을 미룬 상자면 선택창만 다시 연다.
        /// 성공하면 true. 이 호출이 실패해도 같은 E 입력으로 빙의·자발 이탈을 하지 않는다.
        /// </summary>
        bool TryOpen();
    }
}
