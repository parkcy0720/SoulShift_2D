using NUnit.Framework;

namespace SoulShift.Combat.Tests
{
    /// <summary>#424 후속: 스택 배율 곱셈·수리검 상한 정책의 순수 계산. 배율 값(10스택 단위 1.05씩)은 PossessionStacks(A)가 계산해 넘긴다.</summary>
    public sealed class StackAttackRulesTests
    {
        [Test]
        public void NoStacks_MultiplierOne_ReturnsBaseDamageExactly()
        {
            Assert.AreEqual(12f, StackAttackRules.Apply(12f, 1f));
            Assert.AreEqual(0f, StackAttackRules.Apply(0f, 1f));
        }

        [TestCase(1.05f, 10.5f)]
        [TestCase(1.10f, 11f)]
        [TestCase(1.15f, 11.5f)]
        [TestCase(1.20f, 12f)]
        [TestCase(1.25f, 12.5f)]
        public void TierMultipliers_ScaleBaseDamage(float multiplier, float expected)
        {
            Assert.AreEqual(expected, StackAttackRules.Apply(10f, multiplier), 0.0001f);
        }

        [TestCase(0f)]
        [TestCase(-2f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidMultiplier_TreatedAsOne(float multiplier)
        {
            Assert.AreEqual(1f, StackAttackRules.Resolve(multiplier));
            Assert.AreEqual(10f, StackAttackRules.Apply(10f, multiplier));
        }

        [Test]
        public void Shuriken_CapBeforeMultiplier_ExceedsLimitAfterMultiplying()
        {
            // 암살자 기본 10, 상한 10, 50스택 1.25 → 상한 먼저라 12.5
            Assert.AreEqual(12.5f, StackAttackRules.ShurikenDamage(10f, 10f, 1.25f, ShurikenStackPolicy.CapBeforeMultiplier), 0.0001f);
            // 기본이 상한보다 크면 상한 적용 뒤 배율
            Assert.AreEqual(12.5f, StackAttackRules.ShurikenDamage(20f, 10f, 1.25f, ShurikenStackPolicy.CapBeforeMultiplier), 0.0001f);
            // 기본이 상한보다 작으면 기본 × 배율
            Assert.AreEqual(6.3f, StackAttackRules.ShurikenDamage(6f, 10f, 1.05f, ShurikenStackPolicy.CapBeforeMultiplier), 0.0001f);
        }

        [Test]
        public void Shuriken_CapAfterMultiplier_NeverExceedsLimit()
        {
            Assert.AreEqual(10f, StackAttackRules.ShurikenDamage(10f, 10f, 1.25f, ShurikenStackPolicy.CapAfterMultiplier), 0.0001f);
            Assert.AreEqual(10f, StackAttackRules.ShurikenDamage(20f, 10f, 1.25f, ShurikenStackPolicy.CapAfterMultiplier), 0.0001f);
            // 상한 아래에서는 배율이 그대로 반영된다
            Assert.AreEqual(6.3f, StackAttackRules.ShurikenDamage(6f, 10f, 1.05f, ShurikenStackPolicy.CapAfterMultiplier), 0.0001f);
        }

        [Test]
        public void Shuriken_NoStacks_BothPoliciesEqualExistingRule()
        {
            foreach (var policy in new[] { ShurikenStackPolicy.CapBeforeMultiplier, ShurikenStackPolicy.CapAfterMultiplier })
            {
                Assert.AreEqual(ShurikenRules.Damage(10f, 10f), StackAttackRules.ShurikenDamage(10f, 10f, 1f, policy));
                Assert.AreEqual(ShurikenRules.Damage(20f, 10f), StackAttackRules.ShurikenDamage(20f, 10f, 1f, policy));
                Assert.AreEqual(ShurikenRules.Damage(6f, 10f), StackAttackRules.ShurikenDamage(6f, 10f, 1f, policy));
                Assert.AreEqual(0f, StackAttackRules.ShurikenDamage(0f, 10f, 1.25f, policy));
            }
        }

        [Test]
        public void DefaultPolicy_IsCapBeforeMultiplier()
        {
            Assert.AreEqual(ShurikenStackPolicy.CapBeforeMultiplier, default(ShurikenStackPolicy));
        }
    }
}
