using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.WaveEvent.Tests
{
    /// <summary>60초마다 20초 주기 웨이브(#680). 타이머 규칙과 러너의 지속 시간·수량 배율을 가짜 시계로 결정적으로 확인한다.</summary>
    public sealed class PeriodicWaveTests
    {
        private sealed class FakeSpawner : IWaveEnemySpawner
        {
            public readonly List<GameObject> Made = new List<GameObject>();

            public GameObject SpawnEnemyAt(Vector2 position)
            {
                var go = new GameObject("FakeEnemy");
                Made.Add(go);
                return go;
            }
        }

        private FakeSpawner spawner;
        private WaveEventSettings settings;

        [SetUp]
        public void SetUp()
        {
            spawner = new FakeSpawner();
            settings = WaveEventSettings.Create(3f, 20f, 14f, 18f, 8, 22.5f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawner.Made) Object.DestroyImmediate(go);
            Object.DestroyImmediate(settings);
        }

        private WaveEventRunner NewRunner() => new WaveEventRunner(() => settings, () => Vector2.zero, () => spawner, () => 0.5f);

        // 컨트롤러 Update와 같은 순서: 러너 Tick → 타이머 Tick → 시작.
        private static int Simulate(PeriodicWaveTimer timer, WaveEventRunner runner, WaveEventSettings s, float seconds,
            bool playing = true, float step = 0.05f, List<float> starts = null, List<float> ends = null, float clock0 = 0f)
        {
            var started = 0;
            var steps = Mathf.RoundToInt(seconds / step);
            for (var i = 0; i < steps; i++)
            {
                var now = clock0 + (i + 1) * step;
                var wasActive = runner.IsActive;
                runner.Tick(step, playing);
                if (wasActive && !runner.IsActive && ends != null) ends.Add(now);
                if (timer.Tick(step, playing, s.PeriodicEnabled, s.PeriodicInterval, runner.IsActive))
                {
                    Assert.IsTrue(runner.Start(s.PeriodicDuration, s.PeriodicCountMultiplier));
                    started++;
                    if (starts != null) starts.Add(now);
                }
            }

            return started;
        }

        [Test]
        public void DefaultSettings_Are60Interval_20Duration_Multiplier1_Enabled()
        {
            var fresh = ScriptableObject.CreateInstance<WaveEventSettings>();
            try
            {
                Assert.IsTrue(fresh.PeriodicEnabled);
                Assert.AreEqual(60f, fresh.PeriodicInterval);
                Assert.AreEqual(20f, fresh.PeriodicDuration);
                Assert.AreEqual(1f, fresh.PeriodicCountMultiplier);
            }
            finally
            {
                Object.DestroyImmediate(fresh);
            }
        }

        [Test]
        public void Starts_Every60Seconds_AndEnds20SecondsLater()
        {
            var timer = new PeriodicWaveTimer();
            var runner = NewRunner();
            var starts = new List<float>();
            var ends = new List<float>();
            Simulate(timer, runner, settings, 145f, starts: starts, ends: ends);

            Assert.AreEqual(2, starts.Count, "60초·120초에 시작");
            Assert.AreEqual(60f, starts[0], 0.1f);
            Assert.AreEqual(120f, starts[1], 0.1f);
            Assert.AreEqual(2, ends.Count);
            Assert.AreEqual(80f, ends[0], 0.2f, "시작 20초 뒤 종료");
            Assert.AreEqual(140f, ends[1], 0.2f);
        }

        [Test]
        public void NothingStartsBefore60Seconds()
        {
            var timer = new PeriodicWaveTimer();
            var runner = NewRunner();
            Assert.AreEqual(0, Simulate(timer, runner, settings, 59.5f));
            Assert.IsFalse(runner.IsActive);
        }

        [Test]
        public void PeriodicWave_SpawnsRateTimesMultiplierTimesDuration()
        {
            Object.DestroyImmediate(settings);
            settings = WaveEventSettings.Create(3f, 20f, 14f, 18f, 8, 22.5f, periodicDuration: 10f, periodicCountMultiplier: 2f);
            var runner = NewRunner();
            Assert.IsTrue(runner.Start(settings.PeriodicDuration, settings.PeriodicCountMultiplier));
            for (var i = 0; i < 300; i++) runner.Tick(0.05f, true);

            Assert.IsFalse(runner.IsActive);
            Assert.AreEqual(60, runner.SpawnedCount, "3/초 × 2배 × 10초");
        }

        [Test]
        public void DefaultStart_StillUsesSettingsDurationAndRate()
        {
            var runner = NewRunner();
            Assert.IsTrue(runner.Start());
            for (var i = 0; i < 420; i++) runner.Tick(0.05f, true);
            Assert.AreEqual(60, runner.SpawnedCount, "보스 처치 웨이브는 그대로 3/초 × 20초");
        }

        [Test]
        public void Pause_HoldsTime_ThenContinues()
        {
            var timer = new PeriodicWaveTimer();
            var runner = NewRunner();
            Simulate(timer, runner, settings, 30f);
            var held = timer.Elapsed;
            Assert.AreEqual(0, Simulate(timer, runner, settings, 120f, playing: false), "정지 중에는 시작하지 않는다");
            Assert.AreEqual(held, timer.Elapsed, 1e-4f, "정지 중 타이머가 흐르지 않는다");
            Assert.AreEqual(1, Simulate(timer, runner, settings, 31f), "재개 뒤 남은 30초가 지나면 시작");
        }

        [Test]
        public void Pause_DuringPeriodicWave_HoldsWaveTime()
        {
            var timer = new PeriodicWaveTimer();
            var runner = NewRunner();
            Simulate(timer, runner, settings, 65f);
            Assert.IsTrue(runner.IsActive);
            var elapsed = runner.Elapsed;
            Simulate(timer, runner, settings, 10f, playing: false);
            Assert.AreEqual(elapsed, runner.Elapsed, 1e-4f);
            Assert.IsTrue(runner.IsActive);
        }

        [Test]
        public void Overlap_BossWaveActiveAtPeriodicTime_SkipsThatCycle()
        {
            var timer = new PeriodicWaveTimer();
            var runner = NewRunner();
            Simulate(timer, runner, settings, 50f);
            Assert.IsTrue(runner.Start(), "50초에 보스 처치 웨이브 시작(20초 지속)");
            var started = Simulate(timer, runner, settings, 20.5f, clock0: 50f);

            Assert.AreEqual(0, started, "60초 시각에 진행 중이므로 건너뛴다");
            Assert.AreEqual(1, timer.SkippedCount);
            Assert.IsFalse(runner.IsActive, "70초에 보스 웨이브 종료");
            Assert.AreEqual(1, Simulate(timer, runner, settings, 50f, clock0: 70.5f), "다음 회차는 120초(미루지 않고 원래 시각)");
        }

        [Test]
        public void Overlap_NeverTwoWavesAtOnce_StartWhileActiveIsRefused()
        {
            var runner = NewRunner();
            Assert.IsTrue(runner.Start(20f, 1f));
            Assert.IsFalse(runner.Start(20f, 1f));
            Assert.IsFalse(runner.Start());
        }

        [Test]
        public void HugeDelta_StartsAtMostOnce_RestCountedAsSkipped()
        {
            var timer = new PeriodicWaveTimer();
            Assert.IsTrue(timer.Tick(185f, true, true, 60f, false));
            Assert.AreEqual(2, timer.SkippedCount);
            Assert.AreEqual(5f, timer.Elapsed, 1e-3f);
        }

        [Test]
        public void Disabled_NeverStarts_AndTimerDoesNotRun()
        {
            var timer = new PeriodicWaveTimer();
            Assert.IsFalse(timer.Tick(500f, true, false, 60f, false));
            Assert.AreEqual(0f, timer.Elapsed);
        }

        [Test]
        public void Reset_ClearsTimerAndSkipCount()
        {
            var timer = new PeriodicWaveTimer();
            timer.Tick(185f, true, true, 60f, true);
            timer.Reset();
            Assert.AreEqual(0f, timer.Elapsed);
            Assert.AreEqual(0, timer.SkippedCount);
            Assert.IsFalse(timer.Tick(59f, true, true, 60f, false), "초기화 뒤 처음부터 센다");
        }

        [Test]
        public void RunnerReset_ClearsPeriodicState_SoNextStartUsesFreshDefaults()
        {
            var runner = NewRunner();
            runner.Start(5f, 3f);
            runner.Reset();
            Assert.IsFalse(runner.IsActive);
            Assert.IsTrue(runner.Start());
            for (var i = 0; i < 420; i++) runner.Tick(0.05f, true);
            Assert.AreEqual(60, runner.SpawnedCount);
        }

        [Test]
        public void StartSignal_FiresOncePerPeriodicWave_AndEndSignalOnce()
        {
            var timer = new PeriodicWaveTimer();
            var runner = NewRunner();
            int started = 0, ended = 0;
            runner.WaveStarted += () => started++;
            runner.WaveEnded += () => ended++;
            Simulate(timer, runner, settings, 85f);
            Assert.AreEqual(1, started);
            Assert.AreEqual(1, ended);
        }
    }
}
