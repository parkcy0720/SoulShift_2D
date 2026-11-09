using NUnit.Framework;

namespace SoulShift.Combat.Tests
{
    public sealed class PlayerAttackModifierRulesTests
    {
        [TestCase(1f, 1f)]
        [TestCase(1.5f, 1.5f)]
        [TestCase(0.5f, 0.5f)]
        [TestCase(0f, 1f)]
        [TestCase(-2f, 1f)]
        [TestCase(float.NaN, 1f)]
        [TestCase(float.PositiveInfinity, 1f)]
        [TestCase(float.NegativeInfinity, 1f)]
        public void Resolve_InvalidBecomesOne(float raw, float expected) =>
            Assert.AreEqual(expected, PlayerAttackModifierRules.Resolve(raw));

        [TestCase(20f, 1f, 20f)]
        [TestCase(20f, 1.5f, 30f)]
        [TestCase(20f, 0f, 20f)]
        [TestCase(20f, -1f, 20f)]
        [TestCase(20f, float.NaN, 20f)]
        public void Apply_MultipliesBaseDamage(float damage, float multiplier, float expected) =>
            Assert.AreEqual(expected, PlayerAttackModifierRules.Apply(damage, multiplier), 0.0001f);
    }
}
