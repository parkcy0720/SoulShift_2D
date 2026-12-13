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
        private float activeDuration;
        private float activeRate;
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
        public bool Start() => Start(null, 1f);

        /// <summary>
        /// 주기 웨이브용(#680): durationOverride가 있으면 설정의 지속 시간 대신 쓰고, countMultiplier는 초당 마릿수에 곱한다.
        /// 수량·방향·위치 규칙은 보스 처치 웨이브와 같다.
        /// </summary>
        public bool Start(float? durationOverride, float countMultiplier)
        {
            if (IsActive || settings() == null || spawner() == null)
            {
                return false;
            }

            ClearState();
            var current = settings();
            activeDuration = durationOverride ?? current.DurationSeconds;
            activeRate = current.SpawnsPerSecond * Mathf.Max(0f, countMultiplier);
            IsActive = true;
            WaveStarted?.Invoke();
            return true;
        }

        /// <summary>
        /// 진행 중인 웨이브를 지금 끝낸다(남은 생성은 취소). WaveEnded를 한 번 발행한다. 진행 중이 아니면 false.
        /// 주기 웨이브 도중 보스 처치 웨이브가 우선할 때 쓴다(#719).
        /// </summary>
        public bool End()
        {
            if (!IsActive)
            {
                return false;
            }

            IsActive = false;
            WaveEnded?.Invoke();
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
            var effective = Mathf.Min(elapsed, activeDuration);
            var target = Mathf.FloorToInt(activeRate * effective + 1e-4f);
            // 한 프레임에 만드는 수는 상한까지만. 못 만든 몫(attempted < target)은 다음 Tick에서 이어 처리한다.
            for (var budget = s.MaxSpawnPerFrame; attempted < target && budget > 0; budget--)
            {
                attempted++;
                TrySpawnOne(s);
            }

            // 시간이 다 됐어도 계획 몫이 남았으면 끝내지 않고 몫을 마저 만든 뒤 끝낸다(몫을 버리지도, 한꺼번에 만들지도 않는다).
            if (elapsed >= activeDuration && attempted >= target)
            {
                IsActive = false;
                WaveEnded?.Invoke();
            }
        }

        /// <summary>방향 구간 중앙에서 흩어진 각도와 최소~최대 반경으로 한 점을 정한다(제외 영역 정보가 없을 때의 대체 규칙).</summary>
        public Vector2 PickPosition(WaveEventSettings s, int sector) => PickPosition(s, sector, null);

        /// <summary>
        /// excluded가 있으면(화면 + 여유선) 그 방향으로 영역을 벗어나는 거리에서 0~OutsideBandWidth를 더한 반경으로 정한다.
        /// 해상도(카메라 크기)에 따라 영역이 달라져도 어느 방향이든 화면 밖에 놓인다. 없으면 MinRadius~MaxRadius.
        /// </summary>
        public Vector2 PickPosition(WaveEventSettings s, int sector, Rect? excluded)
        {
            var sectorSize = 360f / s.DirectionSectors;
            var jitter = (random01() * 2f - 1f) * s.AngleJitterDegrees;
            var angle = (sector * sectorSize + sectorSize * 0.5f + jitter) * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            var origin = center();
            float radius;
            if (excluded.HasValue)
            {
                radius = ExitDistance(origin, direction, excluded.Value) + ExitEpsilon + random01() * s.OutsideBandWidth;
            }
            else
            {
                radius = Mathf.Lerp(s.MinRadius, s.MaxRadius, random01());
            }

            return origin + direction * radius;
        }

        private const float ExitEpsilon = 0.05f;

        // origin에서 direction으로 나아가 사각형 밖으로 나가는 거리. origin이 이미 밖이면 0.
        private static float ExitDistance(Vector2 origin, Vector2 direction, Rect rect)
        {
            if (!rect.Contains(origin))
            {
                return 0f;
            }

            var tx = direction.x > 1e-6f ? (rect.xMax - origin.x) / direction.x
                : direction.x < -1e-6f ? (rect.xMin - origin.x) / direction.x : float.PositiveInfinity;
            var ty = direction.y > 1e-6f ? (rect.yMax - origin.y) / direction.y
                : direction.y < -1e-6f ? (rect.yMin - origin.y) / direction.y : float.PositiveInfinity;
            return Mathf.Max(0f, Mathf.Min(tx, ty));
        }

        // 한 구간에서 유효한 위치를 못 찾았을 때 돌아볼 구간 순서: 반대편부터 시작해 양쪽으로 번갈아 넓힌다(원래 구간은 제외).
        private static int FallbackSector(int primary, int index, int count)
        {
            var offset = index == 0 ? 0 : (index % 2 == 1 ? (index + 1) / 2 : -(index / 2));
            return (((primary + count / 2 + offset) % count) + count) % count;
        }

        private void TrySpawnOne(WaveEventSettings s)
        {
            var target = spawner();
            var validator = target as IWaveSpawnPositionValidator;
            var provider = target as IWaveSpawnViewProvider;
            Rect? excluded = null;
            if (provider != null && provider.TryGetExcludedRect(out var rect))
            {
                excluded = rect;
            }

            var count = s.DirectionSectors;
            var primary = sectorCursor++ % count;

            // 계획한 방향 구간을 먼저 시도하고, 모두 실패하면 다른 구간으로 대체한다. 모든 구간이 실패했을 때만 이 기회를 소모한다.
            for (var i = -1; i < count; i++)
            {
                var sector = i < 0 ? primary : FallbackSector(primary, i, count);
                if (i >= 0 && sector == primary)
                {
                    continue;
                }

                for (var attempt = 0; attempt < s.MaxPositionAttempts; attempt++)
                {
                    var position = PickPosition(s, sector, excluded);
                    if (validator != null && !validator.IsValidSpawnPosition(position))
                    {
                        continue;
                    }

                    // 4종 상한이 켜져 있고 스포너가 지원하면 상한을 지키는 창구로 만든다(2026-12-05).
                    GameObject enemy;
                    if (s.SpawnMobsOnly && target is IWaveMobSpawner mobSpawner) enemy = mobSpawner.SpawnMobAt(position);
                    else if (s.MaxAliveWaveBodies > 0 && target is IWaveBodyCapSpawner capped) enemy = capped.SpawnEnemyAt(position, s.MaxAliveWaveBodies);
                    else enemy = target.SpawnEnemyAt(position);
                    if (enemy == null)
                    {
                        // 스포너가 거절(준비 안 됨·구간 없음)한 것이라 다른 방향도 같다.
                        SkippedCount++;
                        return;
                    }

                    SpawnedCount++;
                    EnemySpawned?.Invoke(enemy, position);
                    return;
                }
            }

            SkippedCount++;
        }

        private void ClearState()
        {
            elapsed = 0f;
            activeDuration = 0f;
            activeRate = 0f;
            attempted = 0;
            sectorCursor = 0;
            SpawnedCount = 0;
            SkippedCount = 0;
        }
    }
}
