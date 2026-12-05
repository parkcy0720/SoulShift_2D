using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.WaveEvent.Tests
{
    /// <summary>웨이브 이벤트 규칙(#629). 가짜 스포너·가짜 시계(Tick 인자)·고정 난수로 결정적으로 확인한다.</summary>
    public sealed class WaveEventRunnerTests
    {
        private sealed class FakeSpawner : IWaveEnemySpawner, IWaveSpawnPositionValidator, IWaveSpawnViewProvider
        {
            public readonly List<GameObject> Made = new List<GameObject>();
            public readonly List<Vector2> Positions = new List<Vector2>();
            public int ValidChecks;
            public System.Func<Vector2, bool> Valid = _ => true;
            public bool Refuse;
            public Rect? Excluded;

            public bool TryGetExcludedRect(out Rect rect)
            {
                rect = Excluded ?? default;
                return Excluded.HasValue;
            }

            public GameObject SpawnEnemyAt(Vector2 position)
            {
                if (Refuse)
                {
                    return null;
                }

                var go = new GameObject("FakeEnemy");
                go.transform.position = position;
                Made.Add(go);
                Positions.Add(position);
                return go;
            }

            public bool IsValidSpawnPosition(Vector2 position)
            {
                ValidChecks++;
                return Valid(position);
            }
        }

        private FakeSpawner spawner;
        private WaveEventSettings settings;
        private Vector2 center;
        private int seq;

        [SetUp]
        public void SetUp()
        {
            spawner = new FakeSpawner();
            settings = WaveEventSettings.Create(3f, 20f, 14f, 18f, 8, 22.5f);
            center = new Vector2(5f, -3f);
            seq = 0;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawner.Made)
            {
                Object.DestroyImmediate(go);
            }

            Object.DestroyImmediate(settings);
        }

        // 결정적 난수: 0.07씩 돌며 [0,1)을 순환한다.
        private float NextRandom() => (seq++ * 0.37f + 0.11f) % 1f;

        private WaveEventRunner NewRunner() => new WaveEventRunner(() => settings, () => center, () => spawner, NextRandom);

        private static void Run(WaveEventRunner runner, float seconds, float step = 0.05f, bool playing = true)
        {
            var steps = Mathf.RoundToInt(seconds / step);
            for (var i = 0; i < steps; i++)
            {
                runner.Tick(step, playing);
            }
        }

        [Test]
        public void DefaultValuesAreThreePerSecondForTwentySeconds()
        {
            var fresh = ScriptableObject.CreateInstance<WaveEventSettings>();
            try
            {
                Assert.AreEqual(3f, fresh.SpawnsPerSecond);
                Assert.AreEqual(20f, fresh.DurationSeconds);
                Assert.AreEqual(60, fresh.PlannedTotal);
            }
            finally
            {
                Object.DestroyImmediate(fresh);
            }
        }

        [Test]
        public void TotalSpawnCountMatchesRateTimesDuration()
        {
            var runner = NewRunner();
            Assert.IsTrue(runner.Start());
            Run(runner, 21f);

            Assert.AreEqual(settings.PlannedTotal, runner.SpawnedCount);
            Assert.AreEqual(60, spawner.Made.Count);
            Assert.IsFalse(runner.IsActive);
        }

        [Test]
        public void End_StopsActiveWaveAndRaisesEndedOnce_NoMoreSpawns()
        {
            var runner = NewRunner();
            var ended = 0;
            runner.WaveEnded += () => ended++;
            Assert.IsFalse(runner.End(), "진행 중이 아니면 아무 일도 하지 않는다");
            runner.Start();
            Run(runner, 1f);
            var spawned = runner.SpawnedCount;

            Assert.IsTrue(runner.End());
            Assert.IsFalse(runner.IsActive);
            Assert.AreEqual(1, ended);
            Run(runner, 5f);
            Assert.AreEqual(spawned, runner.SpawnedCount, "끝낸 뒤에는 남은 생성 몫이 취소된다");
            Assert.IsFalse(runner.End());
            Assert.AreEqual(1, ended);
            Assert.IsTrue(runner.Start(), "끝낸 뒤 새 웨이브를 시작할 수 있다");
        }

        [Test]
        public void SpawnRateIsSpreadOverTime()
        {
            var runner = NewRunner();
            runner.Start();
            Run(runner, 1f);
            Assert.AreEqual(3, runner.SpawnedCount, "1초에 3마리");
            Run(runner, 9f);
            Assert.AreEqual(30, runner.SpawnedCount, "10초에 30마리");
        }

        [Test]
        public void HugeSingleFrameNeverExceedsPlannedTotal()
        {
            var runner = NewRunner();
            runner.Start();
            runner.Tick(500f, true);
            Assert.AreEqual(5, runner.SpawnedCount, "의도된 동작 변경: 한 프레임에는 상한(5)까지만");
            Assert.IsTrue(runner.IsActive, "몫이 남았으면 끝나지 않는다");

            for (var i = 0; i < 20 && runner.IsActive; i++) runner.Tick(500f, true);

            Assert.AreEqual(60, runner.SpawnedCount, "다음 프레임들에 몫이 이어져 합계는 계획과 같다");
            Assert.IsFalse(runner.IsActive);
        }

        [Test]
        public void SpawnsPerFrameNeverExceedCap_AndRemainderCarriesOver()
        {
            var runner = NewRunner();
            runner.Start();
            runner.Tick(10f, true); // 프레임이 10초 튐: 계획 30마리 중 상한만
            Assert.AreEqual(5, runner.SpawnedCount);

            var guard = 0;
            while (runner.IsActive && guard++ < 100)
            {
                var before = runner.SpawnedCount;
                runner.Tick(1f, true);
                Assert.LessOrEqual(runner.SpawnedCount - before, 5);
            }

            Assert.AreEqual(60, runner.SpawnedCount);
            Assert.AreEqual(0, runner.SkippedCount);
        }

        [Test]
        public void RaisingTheCapRestoresPreviousBehavior()
        {
            Object.DestroyImmediate(settings);
            settings = WaveEventSettings.Create(3f, 20f, 14f, 18f, 8, 22.5f, 12, 4f, maxSpawnPerFrame: 1000);
            var runner = NewRunner();
            runner.Start();
            runner.Tick(10f, true);
            Assert.AreEqual(30, runner.SpawnedCount, "상한이 크면 한 프레임에 계획 몫 전부");
            runner.Tick(500f, true);
            Assert.AreEqual(60, runner.SpawnedCount);
            Assert.IsFalse(runner.IsActive);
        }

        [Test]
        public void BacklogIsKeptWhilePausedAndWaveEndIsDeferredUntilItIsFilled()
        {
            var runner = NewRunner();
            var ended = 0;
            runner.WaveEnded += () => ended++;
            runner.Start();
            runner.Tick(500f, true);
            Assert.AreEqual(5, runner.SpawnedCount);

            for (var i = 0; i < 30; i++) runner.Tick(0.1f, false);
            Assert.AreEqual(5, runner.SpawnedCount, "일시정지 중에는 몫을 만들지 않는다");
            Assert.AreEqual(0, ended);
            Assert.IsTrue(runner.IsActive);

            runner.Tick(0.016f, true);
            Assert.AreEqual(10, runner.SpawnedCount, "재개하면 이어서 만든다(몫 유지)");

            var guard = 0;
            while (runner.IsActive && guard++ < 100) runner.Tick(0.016f, true);
            Assert.AreEqual(60, runner.SpawnedCount);
            Assert.AreEqual(1, ended, "종료 이벤트는 한 번, 몫을 채운 뒤");
        }

        [Test]
        public void SpawnsCoverAllFourQuadrantsAroundCenter()
        {
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            var quadrants = new HashSet<int>();
            foreach (var p in spawner.Positions)
            {
                var d = p - center;
                quadrants.Add((d.x >= 0f ? 1 : 0) + (d.y >= 0f ? 2 : 0));
            }

            Assert.AreEqual(4, quadrants.Count);
        }

        [Test]
        public void EveryConsecutiveSectorCountSpawnsCoverEveryDirection()
        {
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            var sectorSize = 360f / settings.DirectionSectors;
            for (var start = 0; start + settings.DirectionSectors <= spawner.Positions.Count; start += settings.DirectionSectors)
            {
                var seen = new HashSet<int>();
                for (var i = start; i < start + settings.DirectionSectors; i++)
                {
                    var d = spawner.Positions[i] - center;
                    var angle = (Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f) % 360f;
                    seen.Add(Mathf.Min(Mathf.FloorToInt(angle / sectorSize), settings.DirectionSectors - 1));
                }

                Assert.AreEqual(settings.DirectionSectors, seen.Count, $"{start}번째부터 한 바퀴");
            }
        }

        [Test]
        public void PositionsStayWithinRadiusRange()
        {
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            foreach (var p in spawner.Positions)
            {
                var distance = Vector2.Distance(p, center);
                Assert.GreaterOrEqual(distance, settings.MinRadius - 0.001f);
                Assert.LessOrEqual(distance, settings.MaxRadius + 0.001f);
            }
        }

        [Test]
        public void NothingSpawnsAndTimeStaysStillWhileNotPlaying()
        {
            var runner = NewRunner();
            runner.Start();
            Run(runner, 5f);
            var count = runner.SpawnedCount;
            var elapsed = runner.Elapsed;

            Run(runner, 30f, 0.1f, playing: false);

            Assert.AreEqual(count, runner.SpawnedCount);
            Assert.AreEqual(elapsed, runner.Elapsed, 1e-5f);
            Assert.IsTrue(runner.IsActive, "일시정지로는 끝나지 않는다");

            Run(runner, 15f);
            Assert.AreEqual(60, runner.SpawnedCount, "재개하면 남은 시간만 채운다");
        }

        [Test]
        public void ResetClearsStateAndStopsSpawning()
        {
            var runner = NewRunner();
            var ended = 0;
            runner.WaveEnded += () => ended++;
            runner.Start();
            Run(runner, 8f);
            Assert.Greater(runner.SpawnedCount, 0);

            runner.Reset();

            Assert.IsFalse(runner.IsActive);
            Assert.AreEqual(0, runner.SpawnedCount);
            Assert.AreEqual(0f, runner.Elapsed);
            var before = spawner.Made.Count;
            Run(runner, 30f);
            Assert.AreEqual(before, spawner.Made.Count, "재시작 뒤에는 새로 시작하기 전까지 생성 없음");
            Assert.AreEqual(0, ended, "끊긴 이벤트는 종료 이벤트를 내지 않는다");

            Assert.IsTrue(runner.Start(), "재시작 뒤 다시 시작할 수 있다");
            Run(runner, 21f);
            Assert.AreEqual(60, runner.SpawnedCount, "이전 진행이 이어지지 않는다");
        }

        [Test]
        public void NoSpawnsAfterWaveEnds()
        {
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);
            var count = spawner.Made.Count;

            Run(runner, 60f);

            Assert.AreEqual(count, spawner.Made.Count);
            Assert.IsFalse(runner.IsActive);
        }

        [Test]
        public void StartedAndEndedEventsFireOnce()
        {
            var runner = NewRunner();
            int started = 0, ended = 0;
            runner.WaveStarted += () => started++;
            runner.WaveEnded += () => ended++;

            Assert.IsTrue(runner.Start());
            Assert.IsFalse(runner.Start(), "진행 중 중복 시작은 무시");
            Run(runner, 25f);

            Assert.AreEqual(1, started);
            Assert.AreEqual(1, ended);
        }

        [Test]
        public void SettingsChangesAreApplied()
        {
            settings = WaveEventSettings.Create(5f, 2f, 10f, 12f, 4, 45f);
            var runner = NewRunner();
            runner.Start();
            Run(runner, 3f);

            Assert.AreEqual(10, runner.SpawnedCount);
        }

        [Test]
        public void InvalidPositionsAreRetriedThenSkipped()
        {
            // 처음 3번은 거절하고 4번째부터 허용: 한 마리당 4번 시도해 모두 생성.
            var calls = 0;
            spawner.Valid = _ => ++calls % 4 == 0;
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);
            Assert.AreEqual(60, runner.SpawnedCount);
            Assert.AreEqual(0, runner.SkippedCount);
        }

        [Test]
        public void MakesNoEnemyWhenNoPositionIsValid()
        {
            spawner.Valid = _ => false;
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            Assert.AreEqual(0, runner.SpawnedCount);
            Assert.AreEqual(60, runner.SkippedCount);
            Assert.AreEqual(60 * settings.MaxPositionAttempts * settings.DirectionSectors, spawner.ValidChecks, "모든 방향을 돌아본 뒤에만 포기한다");
        }

        [Test]
        public void SpawnerRefusalIsCountedAsSkipped()
        {
            spawner.Refuse = true;
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            Assert.AreEqual(0, runner.SpawnedCount);
            Assert.AreEqual(60, runner.SkippedCount);
        }

        [Test]
        public void StartFailsWithoutSettingsOrSpawner()
        {
            var noSettings = new WaveEventRunner(() => null, () => center, () => spawner);
            Assert.IsFalse(noSettings.Start());

            var noSpawner = new WaveEventRunner(() => settings, () => center, () => null);
            Assert.IsFalse(noSpawner.Start());
        }

        [Test]
        public void EnemiesComeOnlyFromTheSpawner()
        {
            // 종류(맵별 구성)는 스포너(SpawnDirector.SpawnEnemyAt)가 정한다. 러너는 받은 적만 알린다.
            var runner = NewRunner();
            var reported = new List<GameObject>();
            runner.EnemySpawned += (enemy, _) => reported.Add(enemy);
            runner.Start();
            Run(runner, 20f);

            CollectionAssert.AreEqual(spawner.Made, reported);
        }

        private static int SectorOf(Vector2 d, int sectors)
        {
            var angle = (Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 360f) % 360f;
            return Mathf.Min(Mathf.FloorToInt(angle / (360f / sectors)), sectors - 1);
        }

        [Test]
        public void BlockedDirectionFallsBackToOtherDirectionsWithoutLosingTheChance()
        {
            // 서쪽 절반(맵 모서리 밖)이 전부 막힌 상황: 이전 규칙은 4/8 방향 몫을 잃었다.
            spawner.Valid = p => p.x >= center.x;
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            Assert.AreEqual(60, runner.SpawnedCount);
            Assert.AreEqual(0, runner.SkippedCount);
            foreach (var p in spawner.Positions)
            {
                Assert.GreaterOrEqual(p.x, center.x);
            }
        }

        [Test]
        public void FallbackStartsOppositeAndSpreadsAcrossRemainingDirections()
        {
            // 한 구간(0번)만 열려 있어도 나머지 7개 몫이 전부 그 구간으로 대체돼 생성된다.
            spawner.Valid = p => SectorOf(p - center, 8) == 0;
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            Assert.AreEqual(60, runner.SpawnedCount);
            Assert.AreEqual(0, runner.SkippedCount);
        }

        [Test]
        public void ChanceIsConsumedOnlyWhenEveryDirectionFails()
        {
            // 첫 8개 몫 동안만 전부 막고 이후 허용: 막힌 동안만 건너뛰고 이후는 모두 생성.
            var attemptsBlocked = 8 * settings.MaxPositionAttempts * settings.DirectionSectors;
            var calls = 0;
            spawner.Valid = _ => ++calls > attemptsBlocked;
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            Assert.AreEqual(8, runner.SkippedCount);
            Assert.AreEqual(52, runner.SpawnedCount);
        }

        [Test]
        public void UnblockedSpawnsKeepEvenSpreadAcrossAllDirections()
        {
            spawner.Excluded = new Rect(center.x - 20f, center.y - 11.25f, 40f, 22.5f);
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            var perSector = new int[8];
            foreach (var p in spawner.Positions)
            {
                perSector[SectorOf(p - center, 8)]++;
            }

            Assert.AreEqual(60, runner.SpawnedCount);
            foreach (var n in perSector)
            {
                Assert.That(n, Is.InRange(7, 8), "60마리를 8방향에 7~8마리씩");
            }
        }

        [TestCase(40f, 22.5f)]   // 1280x720 (배율 1)
        [TestCase(48f, 27f)]
        [TestCase(20f, 11.25f)]
        public void PositionsLeaveTheExcludedRectInEveryDirectionForAnyViewSize(float width, float height)
        {
            // 제외 영역은 화면 + 여유선 2칸(양쪽).
            var excluded = new Rect(center.x - width / 2f - 2f, center.y - height / 2f - 2f, width + 4f, height + 4f);
            spawner.Excluded = excluded;
            spawner.Valid = p => !excluded.Contains(p);   // 일반 생성과 같은 판정
            var runner = NewRunner();
            runner.Start();
            Run(runner, 20f);

            Assert.AreEqual(60, runner.SpawnedCount);
            Assert.AreEqual(0, runner.SkippedCount);
            Assert.AreEqual(60 * 1, spawner.ValidChecks, "위치가 첫 시도에 모두 유효: 고정 반경이 아니라 영역 바깥에서 시작");
            var seen = new HashSet<int>();
            foreach (var p in spawner.Positions)
            {
                seen.Add(SectorOf(p - center, 8));
            }

            Assert.AreEqual(8, seen.Count);
        }
        private sealed class CappedSpawner : IWaveEnemySpawner, IWaveBodyCapSpawner
        {
            public readonly List<GameObject> Made = new List<GameObject>();
            public int PlainCalls;
            public readonly List<int> CapCalls = new List<int>();

            public GameObject SpawnEnemyAt(Vector2 position)
            {
                PlainCalls++;
                var go = new GameObject("PlainEnemy");
                Made.Add(go);
                return go;
            }

            public GameObject SpawnEnemyAt(Vector2 position, int maxAliveBodies)
            {
                CapCalls.Add(maxAliveBodies);
                var go = new GameObject("CappedEnemy");
                Made.Add(go);
                return go;
            }
        }

        [Test]
        public void BodyCap_PositiveLimit_UsesCapAwareSpawnerWithThatLimit()
        {
            var capped = new CappedSpawner();
            var limited = WaveEventSettings.Create(3f, 2f, 14f, 18f, 8, 22.5f, maxAliveWaveBodies: 15);
            try
            {
                var runner = new WaveEventRunner(() => limited, () => center, () => capped, NextRandom);
                Assert.IsTrue(runner.Start());
                Run(runner, 3f);

                Assert.AreEqual(6, capped.CapCalls.Count, "3/초 × 2초");
                Assert.IsTrue(capped.CapCalls.TrueForAll(c => c == 15), "설정 상한이 그대로 전달된다");
                Assert.AreEqual(0, capped.PlainCalls);
            }
            finally
            {
                foreach (var go in capped.Made) Object.DestroyImmediate(go);
                Object.DestroyImmediate(limited);
            }
        }

        [Test]
        public void BodyCap_ZeroLimit_UsesPlainSpawner_AndSettingsDefaultIs15()
        {
            var capped = new CappedSpawner();
            var unlimited = WaveEventSettings.Create(3f, 2f, 14f, 18f, 8, 22.5f, maxAliveWaveBodies: 0);
            var fresh = ScriptableObject.CreateInstance<WaveEventSettings>();
            try
            {
                var runner = new WaveEventRunner(() => unlimited, () => center, () => capped, NextRandom);
                Assert.IsTrue(runner.Start());
                Run(runner, 3f);

                Assert.AreEqual(6, capped.PlainCalls, "상한 0은 제한 없음");
                Assert.AreEqual(0, capped.CapCalls.Count);
                Assert.AreEqual(15, fresh.MaxAliveWaveBodies, "에셋 기본값(임시)");
            }
            finally
            {
                foreach (var go in capped.Made) Object.DestroyImmediate(go);
                Object.DestroyImmediate(unlimited);
                Object.DestroyImmediate(fresh);
            }
        }

        [Test]
        public void BodyCap_SpawnerWithoutCapSupport_FallsBackToPlainSpawn()
        {
            var limited = WaveEventSettings.Create(3f, 2f, 14f, 18f, 8, 22.5f, maxAliveWaveBodies: 15);
            try
            {
                var runner = new WaveEventRunner(() => limited, () => center, () => spawner, NextRandom);
                Assert.IsTrue(runner.Start());
                Run(runner, 3f);
                Assert.AreEqual(6, spawner.Made.Count, "상한을 모르는 스포너도 그대로 동작한다");
            }
            finally
            {
                Object.DestroyImmediate(limited);
            }
        }
        private sealed class MobSpawner : IWaveEnemySpawner, IWaveBodyCapSpawner, IWaveMobSpawner
        {
            public readonly List<GameObject> Made = new List<GameObject>();
            public int PlainCalls, CapCalls, MobCalls;

            private GameObject Make(string name) { var go = new GameObject(name); Made.Add(go); return go; }
            public GameObject SpawnEnemyAt(Vector2 position) { PlainCalls++; return Make("Plain"); }
            public GameObject SpawnEnemyAt(Vector2 position, int maxAliveBodies) { CapCalls++; return Make("Capped"); }
            public GameObject SpawnMobAt(Vector2 position) { MobCalls++; return Make("Mob"); }
        }

        [Test]
        public void MobsOnly_UsesMobSpawner_EvenWhenBodyCapIsSet_AndDefaultIsOff()
        {
            var mobs = new MobSpawner();
            var mobsOnly = WaveEventSettings.Create(3f, 2f, 14f, 18f, 8, 22.5f, maxAliveWaveBodies: 15, spawnMobsOnly: true);
            var fresh = ScriptableObject.CreateInstance<WaveEventSettings>();
            try
            {
                var runner = new WaveEventRunner(() => mobsOnly, () => center, () => mobs, NextRandom);
                Assert.IsTrue(runner.Start());
                Run(runner, 3f);

                Assert.AreEqual(6, mobs.MobCalls, "잡몹만 만든다");
                Assert.AreEqual(0, mobs.PlainCalls + mobs.CapCalls, "4종을 만드는 경로는 쓰지 않는다");
                Assert.IsFalse(fresh.SpawnMobsOnly, "정규 웨이브 기본값은 꺼짐");
            }
            finally
            {
                foreach (var go in mobs.Made) Object.DestroyImmediate(go);
                Object.DestroyImmediate(mobsOnly);
                Object.DestroyImmediate(fresh);
            }
        }

        [Test]
        public void MobsOnly_SpawnerWithoutMobSupport_FallsBackToPlainSpawn()
        {
            var mobsOnly = WaveEventSettings.Create(3f, 2f, 14f, 18f, 8, 22.5f, spawnMobsOnly: true);
            try
            {
                var runner = new WaveEventRunner(() => mobsOnly, () => center, () => spawner, NextRandom);
                Assert.IsTrue(runner.Start());
                Run(runner, 3f);
                Assert.AreEqual(6, spawner.Made.Count);
            }
            finally
            {
                Object.DestroyImmediate(mobsOnly);
            }
        }
    }
}
