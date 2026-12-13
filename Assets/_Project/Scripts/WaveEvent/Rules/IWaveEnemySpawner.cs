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

    /// <summary>
    /// 몸 적 4종의 동시 마릿수 상한을 지키며 만드는 선택 창구(2026-12-05). 스포너가 함께 구현하고 설정 상한이 1 이상이면 규칙이 이 쪽을 부른다.
    /// 살아 있는 웨이브 4종이 상한 이상일 때 뽑힌 적이 4종이면 만들지 않고 null을 돌려준다(그 기회는 건너뛰고, 잡몹으로 바꿔 만들지 않는다). 잡몹은 상한과 무관하다.
    /// </summary>
    public interface IWaveBodyCapSpawner
    {
        GameObject SpawnEnemyAt(Vector2 position, int maxAliveBodies);
    }

    /// <summary>잡몹만 만드는 선택 창구(발판 웨이브, 2026-12-05). 설정의 SpawnMobsOnly가 켜져 있고 스포너가 구현하면 규칙이 이 쪽을 부른다. 고를 잡몹이 없으면 null.</summary>
    public interface IWaveMobSpawner
    {
        GameObject SpawnMobAt(Vector2 position);
    }

    /// <summary>생성 위치가 유효한지(카메라 밖, 맵 경계 안, 장애물과 안 겹침) 확인하는 선택 창구. 스포너가 함께 구현하면 쓰고, 아니면 검사하지 않는다.</summary>
    public interface IWaveSpawnPositionValidator
    {
        bool IsValidSpawnPosition(Vector2 position);
    }

    /// <summary>
    /// 화면 제외 영역(카메라 범위 + 여유선)을 알려 주는 선택 창구. 규칙은 UnityEngine.Rect 값만 받아 카메라·SpawnDirector에 의존하지 않는다.
    /// false면 규칙은 WaveEventSettings의 고정 반경(MinRadius~MaxRadius)을 대체값으로 쓴다.
    /// </summary>
    public interface IWaveSpawnViewProvider
    {
        bool TryGetExcludedRect(out Rect rect);
    }

    /// <summary>지금 적을 만들 수 있는 상태인지(예: 보스 등장 연출이 일반 스포너를 꺼 둔 동안은 false). false인 동안 웨이브는 시간과 생성 기회를 함께 멈춘다.</summary>
    public interface IWaveSpawnAvailability
    {
        bool IsSpawnAvailable { get; }
    }
}
