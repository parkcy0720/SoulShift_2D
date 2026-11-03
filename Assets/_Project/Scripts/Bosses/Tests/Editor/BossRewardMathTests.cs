using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossRewardMathTests
    {
        [TestCase(50, 50)]
        [TestCase(100, 100)]
        [TestCase(0, 0)]
        [TestCase(-5, 0)]
        public void CoinAmount_PositiveOnly(int reward, int expected) => Assert.AreEqual(expected, BossRewardMath.CoinAmount(reward));

        [Test] public void Heal_FullRequest_WhenRoomEnough() => Assert.AreEqual(30f, BossRewardMath.HealAmount(40f, 100f, 30));
        [Test] public void Heal_ClampedToMissing_NearMax() => Assert.AreEqual(1f, BossRewardMath.HealAmount(99f, 100f, 30));
        [Test] public void Heal_ExactlyFillsToMax() => Assert.AreEqual(30f, BossRewardMath.HealAmount(70f, 100f, 30));
        [Test] public void Heal_ZeroWhenFull() => Assert.AreEqual(0f, BossRewardMath.HealAmount(100f, 100f, 50));
        [Test] public void Heal_ZeroWhenOverMax() => Assert.AreEqual(0f, BossRewardMath.HealAmount(120f, 100f, 50));
        [Test] public void Heal_ZeroReward() => Assert.AreEqual(0f, BossRewardMath.HealAmount(10f, 100f, 0));
        [Test] public void Heal_NegativeReward() => Assert.AreEqual(0f, BossRewardMath.HealAmount(10f, 100f, -3));
        [Test] public void Heal_SoulStateNoMax() => Assert.AreEqual(0f, BossRewardMath.HealAmount(0f, 0f, 50));
        [Test] public void Heal_NaN() => Assert.AreEqual(0f, BossRewardMath.HealAmount(float.NaN, 100f, 50));
        [Test] public void Heal_NegativeCurrentTreatedAsZero() => Assert.AreEqual(50f, BossRewardMath.HealAmount(-10f, 100f, 50));
    }
}
