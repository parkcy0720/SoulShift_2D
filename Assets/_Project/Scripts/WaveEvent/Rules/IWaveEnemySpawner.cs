using UnityEngine;

namespace SoulShift.WaveEvent
{
    /// <summary>
    /// 웨이브가 적을 만들 때 쓰는 창구(#629). 실제 구현은 SpawnDirector를 감싸는 어댑터가 맡는다(SpawnDirector.SpawnEnemyAt 추가 후).
    /// 시그니처는 D에게 요청한 SpawnDirector.SpawnEnemyAt(Vector2)와 같다.
    /// </summary>
    public interface IWaveEnemySpawner
    {
        /// <summary>지정 위치에 현재 구간(맵)의 일반 적 1마리를 만든다. 실패하면 null.</summary>
        GameObject SpawnEnemyAt(Vector2 position);
    }

    /// <summary>생성 위치가 유효한지(카메라 밖, 맵 경계 안, 장애물과 안 겹침) 확인하는 선택 창구. 스포너가 함께 구현하면 쓰고, 아니면 검사하지 않는다.</summary>
    public interface IWaveSpawnPositionValidator
    {
        bool IsValidSpawnPosition(Vector2 position);
    }
}
