using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 빙의할 수 있는 시체가 구현하는 계약. 시체의 생성·만료·제거는 전투 담당(B)이 맡고,
    /// 플레이어 쪽(PossessionSystem)은 이 인터페이스로만 시체를 읽고 소비한다.
    /// 시체 오브젝트는 Trigger Collider2D와 이 인터페이스를 구현한 컴포넌트를 함께 가진다.
    /// </summary>
    public interface IPossessableCorpse
    {
        /// <summary>가장 가까운 시체를 고를 때 쓰는 월드 위치.</summary>
        Vector2 Position { get; }

        /// <summary>지금 빙의할 수 있는지. 만료·소비됨·보스/잡몹이면 false.</summary>
        bool IsPossessable { get; }

        /// <summary>빙의 시 적용할 육체 데이터(기사·마법사·암살자·골렘).</summary>
        BodyDefinition Body { get; }

        /// <summary>
        /// 유효 여부를 다시 검사한 뒤 시체를 소비한다. 성공하면 true,
        /// 이미 만료·소비됐다면 false. 한 시체는 한 번만 성공해야 한다.
        /// </summary>
        bool TryConsume();
    }
}
