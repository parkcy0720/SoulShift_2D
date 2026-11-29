using SoulShift.WaveEvent;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 웨이브 이벤트(#629)가 SpawnDirector로 적을 만들게 해 주는 어댑터. 적 선택·난이도 배율·새 런 정리는 SpawnDirector가 한다.
    /// 위치 검증(카메라 밖·맵 경계 안·장애물과 안 겹침)도 SpawnDirector의 규칙을 그대로 쓴다.
    /// </summary>
    public sealed class SpawnDirectorWaveSpawner : MonoBehaviour, IWaveEnemySpawner, IWaveSpawnPositionValidator
    {
        [SerializeField] private SpawnDirector director;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private SpawnSettings settings;

        public GameObject SpawnEnemyAt(Vector2 position) => director != null ? director.SpawnEnemyAt(position) : null;

        public bool IsValidSpawnPosition(Vector2 position)
        {
            if (director == null || mapBounds == null || settings == null)
            {
                return false;
            }

            return director.IsValidSpawnPosition(position, director.GetCameraRect(), mapBounds.PlayableArea, settings.BlockingLayers);
        }
    }
}
