using SoulShift.Enemies;
using SoulShift.WaveEvent;
using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 웨이브 이벤트(#629)가 SpawnDirector로 적을 만들게 해 주는 어댑터. 적 선택·난이도 배율·새 런 정리는 SpawnDirector가 한다.
    /// 위치 검증(카메라 밖·맵 경계 안·장애물과 안 겹침)도 SpawnDirector의 규칙을 그대로 쓴다.
    /// </summary>
    public sealed class SpawnDirectorWaveSpawner : MonoBehaviour, IWaveEnemySpawner, IWaveBodyCapSpawner, IWaveMobSpawner, IWaveSpawnPositionValidator, IWaveSpawnViewProvider, IWaveSpawnAvailability
    {
        [SerializeField] private SpawnDirector director;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private SpawnSettings settings;

        public GameObject SpawnEnemyAt(Vector2 position) => Spawn(position, false);

        /// <summary>살아 있는 웨이브 4종이 maxAliveBodies 이상일 때 4종이 뽑히면 건너뛴다(2026-12-05). 잡몹은 세지도 막지도 않는다.</summary>
        public GameObject SpawnEnemyAt(Vector2 position, int maxAliveBodies) => Spawn(position, maxAliveBodies > 0 && CountAliveWaveBodies() >= maxAliveBodies);

        /// <summary>잡몹만 만든다(발판 웨이브). 4종 상한과 무관하다.</summary>
        public GameObject SpawnMobAt(Vector2 position)
        {
            var enemy = director != null ? director.SpawnMobAt(position) : null;
            if (enemy == null) return null;

            var marker = enemy.GetComponent<WaveSpawnedEnemy>();
            if (marker == null) marker = enemy.AddComponent<WaveSpawnedEnemy>();
            marker.IsBody = false;
            return enemy;
        }

        private GameObject Spawn(Vector2 position, bool skipBodies)
        {
            var pickedBody = false;
            var enemy = director != null ? director.SpawnEnemyAt(position, skipBodies, out pickedBody) : null;
            if (enemy == null) return null;

            // 표식을 붙여 SpawnDirector.CountAlive가 세지 않게 한다(웨이브 적 때문에 일반 생성이 멈추지 않도록).
            var marker = enemy.GetComponent<WaveSpawnedEnemy>();
            if (marker == null) marker = enemy.AddComponent<WaveSpawnedEnemy>();
            marker.IsBody = pickedBody;
            return enemy;
        }

        // 살아 있는 웨이브 4종 수. 시체(체력 0)는 세지 않는다(SpawnDirector.CountAlive와 같은 기준).
        private static int CountAliveWaveBodies()
        {
            var alive = 0;
            foreach (var marker in FindObjectsByType<WaveSpawnedEnemy>(FindObjectsSortMode.None))
            {
                if (!marker.IsBody) continue;
                var health = marker.GetComponent<EnemyHealth>();
                if (health == null || health.IsAlive) alive++;
            }

            return alive;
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
