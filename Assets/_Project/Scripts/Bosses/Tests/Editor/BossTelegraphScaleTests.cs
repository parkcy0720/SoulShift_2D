using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossTelegraphScaleTests
    {
        [Test]
        public void Area_DividesRadiusByVisibleRadius()
        {
            Assert.That(BossTelegraphScale.Area(4f), Is.EqualTo(new Vector2(4f / 1.375f, 4f / 1.375f)));
            Assert.That(BossTelegraphScale.Area(1.375f), Is.EqualTo(Vector2.one));
        }

        [Test]
        public void Charge_DividesWidthAndLengthByVisibleSize()
        {
            var scale = BossTelegraphScale.Charge(2f, 6f);
            Assert.That(scale.x, Is.EqualTo(2f / 0.875f).Within(0.0001f));
            Assert.That(scale.y, Is.EqualTo(6f / 3.59375f).Within(0.0001f));
            Assert.That(BossTelegraphScale.Charge(0.875f, 3.59375f), Is.EqualTo(Vector2.one));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Area_InvalidRadius_ReturnsZero(float radius)
        {
            Assert.That(BossTelegraphScale.Area(radius), Is.EqualTo(Vector2.zero));
        }

        [TestCase(0f, 5f)]
        [TestCase(2f, 0f)]
        [TestCase(-2f, 5f)]
        [TestCase(2f, -5f)]
        [TestCase(float.NaN, 5f)]
        [TestCase(2f, float.PositiveInfinity)]
        public void Charge_InvalidSize_ReturnsZero(float width, float length)
        {
            Assert.That(BossTelegraphScale.Charge(width, length), Is.EqualTo(Vector2.zero));
        }

        [TestCase(0f, 1f, 0f)]
        [TestCase(1f, 0f, -90f)]
        [TestCase(0f, -1f, 180f)]
        [TestCase(-1f, 0f, 90f)]
        public void ChargeRotation_TurnsPlusYTowardDirection(float x, float y, float expected)
        {
            float degrees = BossTelegraphScale.ChargeRotationDegrees(new Vector2(x, y));
            var up = Quaternion.Euler(0f, 0f, degrees) * Vector3.up;
            var direction = new Vector3(x, y, 0f);
            Assert.That(Vector3.Angle(up, direction), Is.LessThan(0.01f));
            Assert.That(Mathf.DeltaAngle(degrees, expected), Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void ChargeRotation_ZeroDirection_IsZero()
        {
            Assert.That(BossTelegraphScale.ChargeRotationDegrees(Vector2.zero), Is.EqualTo(0f));
        }
    }
}
