using NUnit.Framework;

namespace SoulShift.WaveEvent.Tests
{
    /// <summary>보스 순번 → 웨이브·엘리트 발동 규칙과 엘리트 비율 규칙(#629).</summary>
    public sealed class WaveEventRulesTests
    {
        [Test]
        public void FirstBoss_StartsWaveWithoutElite()
        {
            var t = WaveEventRules.GetTrigger(0, false);
            Assert.IsTrue(t.StartsWave);
            Assert.IsFalse(t.WithElite);
        }

        [Test]
        public void SecondBoss_StartsWaveWithElite()
        {
            var t = WaveEventRules.GetTrigger(1, false);
            Assert.IsTrue(t.StartsWave);
            Assert.IsTrue(t.WithElite);
        }

        [TestCase(2, true)]
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        [TestCase(-1, false)]
        public void FinalBossOrUnknownIndex_DoesNotStartWave(int index, bool isFinal)
        {
            Assert.IsFalse(WaveEventRules.GetTrigger(index, isFinal).StartsWave);
        }

        [Test]
        public void Elite_NeverWhenInactiveOrZeroChance()
        {
            Assert.IsFalse(WaveEventRules.ShouldBeElite(false, 1f, 0f, 0, 0));
            Assert.IsFalse(WaveEventRules.ShouldBeElite(true, 0f, 0f, 0, 0));
        }

        [Test]
        public void Elite_RollBelowChanceOnly()
        {
            Assert.IsTrue(WaveEventRules.ShouldBeElite(true, 0.1f, 0.09f, 0, 0));
            Assert.IsFalse(WaveEventRules.ShouldBeElite(true, 0.1f, 0.1f, 0, 0));
            Assert.IsFalse(WaveEventRules.ShouldBeElite(true, 0.1f, 0.5f, 0, 0));
            Assert.IsTrue(WaveEventRules.ShouldBeElite(true, 1f, 0.999f, 0, 0), "확률 1은 항상");
        }

        [Test]
        public void Elite_RespectsMaxCount_ZeroMeansUnlimited()
        {
            Assert.IsTrue(WaveEventRules.ShouldBeElite(true, 1f, 0f, 5, 6));
            Assert.IsFalse(WaveEventRules.ShouldBeElite(true, 1f, 0f, 6, 6));
            Assert.IsTrue(WaveEventRules.ShouldBeElite(true, 1f, 0f, 999, 0));
        }

        [Test]
        public void Elite_RatioMatchesChanceOverUniformRolls()
        {
            // 균등 난수 1000개 중 확률 0.1이면 정확히 100개(결정적).
            var count = 0;
            for (var i = 0; i < 1000; i++)
            {
                if (WaveEventRules.ShouldBeElite(true, 0.1f, i / 1000f, count, 0)) count++;
            }

            Assert.AreEqual(100, count);
        }
    }
}
