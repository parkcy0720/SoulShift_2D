using NUnit.Framework;

namespace SoulShift.Enemies.Tests
{
    public sealed class EnemySkillLevelRuleTests
    {
        private const float First = 300f;
        private const float Second = 600f;

        [TestCase(0f, 1)]
        [TestCase(299.99f, 1)]
        [TestCase(300f, 2)]
        [TestCase(300.01f, 2)]
        [TestCase(599.99f, 2)]
        [TestCase(600f, 3)]
        [TestCase(600.01f, 3)]
        public void Compute_ReturnsLevelByBossTimes(float elapsed, int expected)
        {
            Assert.That(EnemySkillLevelRule.Compute(elapsed, First, Second), Is.EqualTo(expected));
        }

        [TestCase(900f)]
        [TestCase(1500f)]
        [TestCase(100000f)]
        public void Compute_NeverExceedsMaxLevel(float elapsed)
        {
            // 최종 보스(15:00)나 그 이후 시간은 레벨을 더 올리지 않는다.
            Assert.That(EnemySkillLevelRule.Compute(elapsed, First, Second), Is.EqualTo(EnemySkillLevelRule.MaxLevel));
            Assert.That(EnemySkillLevelRule.MaxLevel, Is.EqualTo(3));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void Compute_InvalidElapsed_IsStartLevel(float elapsed)
        {
            Assert.That(EnemySkillLevelRule.Compute(elapsed, First, Second), Is.EqualTo(1));
        }

        [Test]
        public void Compute_UsesGivenBossTimes_NotHardCodedMinutes()
        {
            Assert.That(EnemySkillLevelRule.Compute(9f, 10f, 20f), Is.EqualTo(1));
            Assert.That(EnemySkillLevelRule.Compute(10f, 10f, 20f), Is.EqualTo(2));
            Assert.That(EnemySkillLevelRule.Compute(20f, 10f, 20f), Is.EqualTo(3));
            Assert.That(EnemySkillLevelRule.Compute(300f, 10f, 20f), Is.EqualTo(3));
        }

        [Test]
        public void Compute_RestartedClock_ReturnsToLevelOne()
        {
            Assert.That(EnemySkillLevelRule.Compute(700f, First, Second), Is.EqualTo(3));
            Assert.That(EnemySkillLevelRule.Compute(0f, First, Second), Is.EqualTo(1));
        }

        [Test]
        public void Compute_MissingBossTimes_StayAtStartLevel()
        {
            Assert.That(EnemySkillLevelRule.Compute(5000f, float.PositiveInfinity, float.PositiveInfinity), Is.EqualTo(1));
            Assert.That(EnemySkillLevelRule.Compute(5000f, First, float.PositiveInfinity), Is.EqualTo(2));
        }
    }
}
