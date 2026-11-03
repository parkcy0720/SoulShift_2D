using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossBodyFitTests
    {
        [TestCase(3.7f, 2.59f)]
        [TestCase(5.7f, 3.99f)]
        [TestCase(0f, 0f)]
        [TestCase(-1f, 0f)]
        public void ColliderSize_Is70PercentOfVisibleBody(float visible, float expected) =>
            Assert.AreEqual(expected, BossBodyFit.ColliderSize(visible), 0.001f);

        [TestCase(2.6f, 2.55f)]
        [TestCase(2.7f, 2.65f)]
        [TestCase(4.0f, 3.55f)]
        public void AttackRange_CoversDiagonalContactPlusMargin(float collider, float expected) =>
            Assert.AreEqual(expected, BossBodyFit.AttackRange(collider), 0.0001f);

        [TestCase(2.6f)]
        [TestCase(2.7f)]
        [TestCase(4.0f)]
        public void AttackRange_IsNeverShorterThanDiagonalContact(float collider)
        {
            var diagonal = (collider * 0.5f + BossBodyFit.PlayerHalfSize) * 1.41421356f;
            Assert.GreaterOrEqual(BossBodyFit.AttackRange(collider), diagonal);
        }

        [Test] public void AttackRange_ZeroForInvalidCollider() => Assert.AreEqual(0f, BossBodyFit.AttackRange(0f));
    }
}
