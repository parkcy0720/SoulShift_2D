using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossSpiralMathTests
    {
        [Test]
        public void ArmAngle_FirstVolleyFirstArm_IsTheStartAngle()
        {
            Assert.That(BossSpiralMath.ArmAngle(30f, 0, 14f, 0, 2, true), Is.EqualTo(30f).Within(0.0001f));
        }

        [Test]
        public void ArmAngle_Clockwise_DecreasesByStepPerVolley()
        {
            Assert.That(BossSpiralMath.ArmAngle(0f, 1, 14f, 0, 1, true), Is.EqualTo(-14f).Within(0.0001f));
            Assert.That(BossSpiralMath.ArmAngle(0f, 3, 14f, 0, 1, true), Is.EqualTo(-42f).Within(0.0001f));
        }

        [Test]
        public void ArmAngle_CounterClockwise_IncreasesByStepPerVolley()
        {
            Assert.That(BossSpiralMath.ArmAngle(0f, 3, 14f, 0, 1, false), Is.EqualTo(42f).Within(0.0001f));
        }

        [TestCase(2, 180f)]
        [TestCase(3, 120f)]
        [TestCase(4, 90f)]
        public void ArmAngle_ArmsAreEvenlySpaced(int arms, float spacing)
        {
            for (int arm = 1; arm < arms; arm++)
            {
                float previous = BossSpiralMath.ArmAngle(10f, 5, 14f, arm - 1, arms, true);
                float current = BossSpiralMath.ArmAngle(10f, 5, 14f, arm, arms, true);
                Assert.That(current - previous, Is.EqualTo(spacing).Within(0.0001f));
            }
        }

        [Test]
        public void ArmAngle_ArmCountIsClamped()
        {
            Assert.That(BossSpiralMath.ClampArms(0), Is.EqualTo(1));
            Assert.That(BossSpiralMath.ClampArms(99), Is.EqualTo(8));
            Assert.That(BossSpiralMath.ArmAngle(0f, 0, 0f, 1, 0, true), Is.EqualTo(360f).Within(0.0001f), "팔 0개는 1개로 본다(한 팔이면 팔 1은 한 바퀴 뒤)");
        }

        [Test]
        public void Direction_IsUnitLength_AndMatchesAngle()
        {
            Assert.That(BossSpiralMath.Direction(0f).x, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(BossSpiralMath.Direction(90f).y, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(BossSpiralMath.Direction(217f).magnitude, Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void AngleOf_RoundTripsThroughDirection_AndZeroVectorIsZero()
        {
            Assert.That(BossSpiralMath.AngleOf(new Vector2(0f, -1f)), Is.EqualTo(-90f).Within(0.0001f));
            Assert.That(BossSpiralMath.AngleOf(Vector2.zero), Is.Zero);
        }

        [Test]
        public void RotationSpeed_IsStepOverInterval()
        {
            Assert.That(BossSpiralMath.RotationSpeed(12f, 0.1f), Is.EqualTo(120f).Within(0.0001f));
            Assert.That(BossSpiralMath.RotationSpeed(12f, 0f), Is.Zero);
        }

        [Test]
        public void TotalShots_IsVolleysTimesArms()
        {
            Assert.That(BossSpiralMath.TotalShots(24, 2), Is.EqualTo(48));
            Assert.That(BossSpiralMath.TotalShots(-3, 2), Is.Zero);
        }
    }
}
