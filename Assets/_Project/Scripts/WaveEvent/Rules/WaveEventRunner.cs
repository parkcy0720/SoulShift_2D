using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace SoulShift.WaveEvent
{
    /// <summary>
    /// 웨이브 진행 규칙(#629). 시계·재생 여부·플레이어 위치·난수를 밖에서 받아 시험이 결정적이다.
    /// 재생 중이 아닐 때(일시정지·상점·상자)는 시간도 생성도 멈춘다.
    /// </summary>
    public sealed class WaveEventRunner
    {
        private readonly Func<WaveEventSettings> settings;
        private readonly Func<Vector2> center;
        private readonly Func<IWaveEnemySpawner> spawner;
        private readonly Func<float> random01;

        private float elapsed;
        private int attempted;
        private int sectorCursor;

        public WaveEventRunner(Func<WaveEventSettings> settings, Func<Vector2> center, Func<IWaveEnemySpawner> spawner,
            Func<float> random01 = null)
        {
            this.settings = settings;
            this.center = center;
            this.spawner = spawner;
            this.random01 = random01 ?? (() => Random.value);
        }

        public bool IsActive { get; private set; }
        public float Elapsed => elapsed;

        /// <summary>이번 이벤트에서 실제로 만든 수.</summary>
        public int SpawnedCount { get; private set; }

        /// <summary>위치를 못 찾거나 스포너가 거절해 건너뛴 수.</summary>
        public int SkippedCount { get; private set; }

        /// <summary>이벤트 시작 직후 호출된다.</summary>
        public event Action WaveStarted;

        /// <summary>시간이 다 돼 끝났을 때 호출된다(Reset으로 끊긴 경우는 호출하지 않는다).</summary>
        public event Action WaveEnded;

        /// <summary>적이 하나 만들어질 때(적, 위치).</summary>
        public event Action<GameObject, Vector2> EnemySpawned;

        /// <summary>이미 진행 중이거나 설정·스포너가 없으면 false.</summary>
        public bool Start()
        {
            if (IsActive || settings() == null || spawner() == null)
            {
                return false;
            }

            ClearState();
            IsActive = true;
            // TODO(#650): 웨이브 시작 혼잣말 호출
            WaveStarted?.Invoke();
            return true;
        }

        /// <summary>재시작: 진행 상태를 지운다. 이벤트는 호출하지 않는다.</summary>
        public void Reset()
        {
            IsActive = false;
            ClearState();
        }

        public void Tick(float deltaTime, bool isPlaying)
        {
            if (!IsActive || !isPlaying || deltaTime <= 0f)
            {
                return;
            }

            var s = settings();
            if (s == null)
            {
                return;
            }

            elapsed += deltaTime;
            var effective = Mathf.Min(elapsed, s.DurationSeconds);
            var target = Mathf.FloorToInt(s.SpawnsPerSecond * effective + 1e-4f);
            while (attempted < target)
            {
                attempted++;
                TrySpawnOne(s);
            }

            if (elapsed >= s.DurationSeconds)
            {
                IsActive = false;
                WaveEnded?.Invoke();
            }
        }

        /// <summary>방향 구간 중앙에서 흩어진 각도와 최소~최대 반경으로 한 점을 정한다.</summary>
        public Vector2 PickPosition(WaveEventSettings s, int sector)
        {
            var sectorSize = 360f / s.DirectionSectors;
            var jitter = (random01() * 2f - 1f) * s.AngleJitterDegrees;
            var angle = (sector * sectorSize + sectorSize * 0.5f + jitter) * Mathf.Deg2Rad;
            var radius = Mathf.Lerp(s.MinRadius, s.MaxRadius, random01());
            return center() + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        private void TrySpawnOne(WaveEventSettings s)
        {
            var target = spawner();
            var validator = target as IWaveSpawnPositionValidator;
            var sector = sectorCursor++ % s.DirectionSectors;

            for (var attempt = 0; attempt < s.MaxPositionAttempts; attempt++)
            {
                var position = PickPosition(s, sector);
                if (validator != null && !validator.IsValidSpawnPosition(position))
                {
                    continue;
                }

                var enemy = target.SpawnEnemyAt(position);
                if (enemy == null)
                {
                    break;
                }

                SpawnedCount++;
                EnemySpawned?.Invoke(enemy, position);
                return;
            }

            SkippedCount++;
        }

        private void ClearState()
        {
            elapsed = 0f;
            attempted = 0;
            sectorCursor = 0;
            SpawnedCount = 0;
            SkippedCount = 0;
        }
    }
}
