using NUnit.Framework;
using UnityEngine;

namespace SoulShift.WaveEvent.Tests
{
    /// <summary>발판 웨이브(#683) 설정과 시작 규칙.</summary>
    public sealed class PlateWaveRulesTests
    {
        [Test]
        public void Defaults_AreFiveSecondsQuarterCountAndFiveSecondCooldown()
        {
            var s = ScriptableObject.CreateInstance<PlateWaveSettings>();
            Assert.AreEqual(5f, s.PlateWaveDuration);
            Assert.AreEqual(0.25f, s.PlateWaveCountMultiplier);
            Assert.AreEqual(5f, s.PlateWaveCooldown);
            Object.DestroyImmediate(s);
        }

        [Test]
        public void RunnerSettings_DefaultBase_FifteenEnemiesOverFiveSeconds_SameDensityAsRegular()
        {
            var s = ScriptableObject.CreateInstance<PlateWaveSettings>();
            var r = s.BuildRunnerSettings();
            Assert.AreEqual(5f, r.DurationSeconds);
            Assert.AreEqual(15, r.PlannedTotal);
            Assert.AreEqual(3f, r.SpawnsPerSecond, 1e-4f);
            Object.DestroyImmediate(s);
            Object.DestroyImmediate(r);
        }

        [Test]
        public void RunnerSettings_ReusesBaseDistributionAndScalesCount()
        {
            var b = WaveEventSettings.Create(4f, 10f, 11f, 13f, 6, 10f, 7, 2.5f, 3);
            var s = PlateWaveSettings.Create(b, 2f, 0.5f, 1f); // 40 x 0.5 = 20 over 2s
            var r = s.BuildRunnerSettings();
            Assert.AreEqual(2f, r.DurationSeconds);
            Assert.AreEqual(20, r.PlannedTotal);
            Assert.AreEqual(6, r.DirectionSectors);
            Assert.AreEqual(10f, r.AngleJitterDegrees);
            Assert.AreEqual(7, r.MaxPositionAttempts);
            Assert.AreEqual(2.5f, r.OutsideBandWidth);
            Assert.AreEqual(3, r.MaxSpawnPerFrame);
            Object.DestroyImmediate(s);
            Object.DestroyImmediate(b);
            Object.DestroyImmediate(r);
        }

        [Test]
        public void ZeroMultiplier_PlansNothing()
        {
            var s = PlateWaveSettings.Create(null, 5f, 0f, 0f);
            Assert.AreEqual(0, s.BuildRunnerSettings().PlannedTotal);
            Object.DestroyImmediate(s);
        }

        [TestCase(false, 0f, false, true)]
        [TestCase(true, 0f, false, false)]   // 진행 중 추가 발판은 무시
        [TestCase(false, 2f, false, false)]  // 쿨다운 중
        [TestCase(false, 0f, true, false)]   // 정규 웨이브 중
        [TestCase(true, 3f, true, false)]
        public void CanStart(bool plateActive, float cooldown, bool regularActive, bool expected) =>
            Assert.AreEqual(expected, PlateWaveRules.CanStart(plateActive, cooldown, regularActive));
    }
}
