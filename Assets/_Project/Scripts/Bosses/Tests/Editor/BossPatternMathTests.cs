using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossPatternMathTests
    {
        [Test]
        public void ScaledDamage_IsAttackTimesPatternTimesDifficulty()
        {
            Assert.That(BossPatternMath.ScaledDamage(60f, 1.5f, 1f), Is.EqualTo(90f));
            Assert.That(BossPatternMath.ScaledDamage(60f, 1.2f, 1f), Is.EqualTo(60f * 1.2f * 1f));
            Assert.That(BossPatternMath.ScaledDamage(60f, 1f, 1.25f), Is.EqualTo(75f));
        }

        [Test]
        public void ScaledDamage_ZeroPatternMultiplier_IsZero()
        {
            Assert.That(BossPatternMath.ScaledDamage(60f, 0f, 2f), Is.Zero);
        }

        [Test]
        public void ScaledDamage_KeepsTheOriginalMultiplicationOrder()
        {
            // 기존 컨트롤러 식 AttackDamage * multiplier * DamageMultiplier와 부동소수점까지 같아야 한다.
            float attack = 35f, pattern = 1.2f, difficulty = 1.1f;
            Assert.That(BossPatternMath.ScaledDamage(attack, pattern, difficulty), Is.EqualTo(attack * pattern * difficulty));
        }

        [Test]
        public void PatternKindNumbers_AreStable_BecauseTheyAreSerialized()
        {
            Assert.That((int)BossPatternKind.Charge, Is.EqualTo(0));
            Assert.That((int)BossPatternKind.Radial, Is.EqualTo(1));
            Assert.That((int)BossPatternKind.Shockwave, Is.EqualTo(2));
            Assert.That((int)BossPatternKind.ChainCharge, Is.EqualTo(100));
        }
    }
}
