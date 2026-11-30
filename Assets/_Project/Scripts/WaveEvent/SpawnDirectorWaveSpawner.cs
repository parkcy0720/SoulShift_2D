using SoulShift.WaveEvent;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 웨이브 이벤트(#629)가 SpawnDirector로 적을 만들게 해 주는 어댑터. 적 선택·난이도 배율·새 런 정리는 SpawnDirector가 한다.
    /// 위치 검증(카메라 밖·맵 경계 안·장애물과 안 겹침)도 SpawnDirector의 규칙을 그대로 쓴다.
    /// </summary>
    public sealed class SpawnDirectorWaveSpawner : MonoBehaviour, IWaveEnemySpawner, IWaveSpawnPositionValidator, IWaveSpawnViewProvider, IWaveSpawnAvailability
    {
        [SerializeField] private SpawnDirector director;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private SpawnSettings settings;

        public GameObject SpawnEnemyAt(Vector2 position)
        {
            var enemy = director != null ? director.SpawnEnemyAt(position) : null;
            // 표식을 붙여 SpawnDirector.CountAlive가 세지 않게 한다(웨이브 적 때문에 일반 생성이 멈추지 않도록).
            if (enemy != null && enemy.GetComponent<WaveSpawnedEnemy>() == null) enemy.AddComponent<WaveSpawnedEnemy>();
            return enemy;
        }

        /// <summary>보스 등장 연출·전투가 일반 스포너(SpawnDirector)를 꺼 두는 동안은 false. 웨이브는 이때 시간과 생성 기회를 함께 멈춘다.</summary>
        public bool IsSpawnAvailable => director != null && director.isActiveAndEnabled;

        /// <summary>일반 생성이 쓰는 화면 제외 영역(카메라 범위 + OffscreenMargin)을 그대로 넘긴다.</summary>
        public bool TryGetExcludedRect(out Rect rect)
        {
            rect = default;
            if (director == null || settings == null)
            {
                return false;
            }

            var view = director.GetCameraRect();
            var m = settings.OffscreenMargin;
            rect = new Rect(view.xMin - m, view.yMin - m, view.width + m * 2f, view.height + m * 2f);
            return true;
        }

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
