using NUnit.Framework;

namespace SoulShift.ShopShield.Tests
{
    public sealed class ShopShieldRulesTests
    {
        [Test]
        public void DurationPrefersProductThenConfiguredThenDefault()
        {
            Assert.That(ShopShieldRules.ResolveDuration(3f, 7f), Is.EqualTo(3f));
            Assert.That(ShopShieldRules.ResolveDuration(0f, 7f), Is.EqualTo(7f));
            Assert.That(ShopShieldRules.ResolveDuration(-1f, 0f), Is.EqualTo(ShopShieldRules.DefaultDurationSeconds));
            Assert.That(ShopShieldRules.ResolveDuration(float.NaN, float.NaN), Is.EqualTo(5f));
            Assert.That(ShopShieldRules.ResolveDuration(float.PositiveInfinity, 4f), Is.EqualTo(4f));
        }

        [Test]
        public void TickCountsDownAndClampsAtZero()
        {
            Assert.That(ShopShieldRules.Tick(5f, 1f), Is.EqualTo(4f));
            Assert.That(ShopShieldRules.Tick(0.5f, 2f), Is.EqualTo(0f));
        }

        [Test]
        public void TickDoesNothingWhileTimeIsStopped()
        {
            Assert.That(ShopShieldRules.Tick(5f, 0f), Is.EqualTo(5f), "timeScale 0이면 deltaTime 0");
            Assert.That(ShopShieldRules.Tick(5f, -1f), Is.EqualTo(5f));
            Assert.That(ShopShieldRules.Tick(5f, float.NaN), Is.EqualTo(5f));
        }

        [Test]
        public void CannotActivateWhileActiveOrWithoutHost()
        {
            Assert.That(ShopShieldRules.CanActivate(false, true), Is.True);
            Assert.That(ShopShieldRules.CanActivate(true, true), Is.False, "지속 중 재사용 불가");
            Assert.That(ShopShieldRules.CanActivate(false, false), Is.False);
        }
    }
}
