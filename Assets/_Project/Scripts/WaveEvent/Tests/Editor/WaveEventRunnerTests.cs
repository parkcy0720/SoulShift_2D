using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.WaveEvent.Tests
{
    /// <summary>웨이브 이벤트 규칙(#629). 가짜 스포너·가짜 시계(Tick 인자)·고정 난수로 결정적으로 확인한다.</summary>
    public sealed class WaveEventRunnerTests
    {
        private sealed class FakeSpawner : IWaveEnemySpawner, IWaveSpawnPositionValidator
        {
            public readonly List<GameObject> Made = new List<GameObject>();
            public readonly List<Vector2> Positions = new List<Vector2>();
            public int ValidChecks;
            public System.Func<Vector2, bool> Valid = _ => true;
            public bool Refuse;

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

            Assert.AreEqual(60, runner.SpawnedCount);
            Assert.IsFalse(runner.IsActive);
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
            Assert.AreEqual(60 * settings.MaxPositionAttempts, spawner.ValidChecks);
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
    }
}
