using NUnit.Framework;

namespace SoulShift.Combat.Tests
{
    public sealed class ShurikenRulesTests
    {
        [TestCase(10f, 10f, 10f)]   // 같으면 같은 값(영혼 공격 이하)
        [TestCase(15f, 10f, 10f)]   // 기존이 더 높으면 영혼 값으로 내림
        [TestCase(6f, 10f, 6f)]     // 기존이 더 낮으면 기존 값 유지
        [TestCase(30f, 10f, 10f)]
        public void Damage_IsMinOfBodyAndSoul(float body, float soul, float expected) =>
            Assert.AreEqual(expected, ShurikenRules.Damage(body, soul));

        [TestCase(10f, 0f)]
        [TestCase(10f, -1f)]
        [TestCase(10f, float.NaN)]
        [TestCase(10f, float.PositiveInfinity)]
        public void Damage_InvalidSoulValue_DoesNotCap(float body, float soul) =>
            Assert.AreEqual(body, ShurikenRules.Damage(body, soul));

        [TestCase(0f)]
        [TestCase(-5f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Damage_InvalidBodyValue_IsZero(float body) =>
            Assert.AreEqual(0f, ShurikenRules.Damage(body, 10f));
    }
}
