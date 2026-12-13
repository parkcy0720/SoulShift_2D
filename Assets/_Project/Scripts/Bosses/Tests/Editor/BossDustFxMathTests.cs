using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    /// <summary>먼지·돌진 FX의 방향 행 시작 위치·걸음 시각·한 번만 만들기 판정(순수 함수)을 A의 manifest 값으로 확인한다.</summary>
    public sealed class BossDustFxMathTests
    {
        [TestCase(0, 0)]    // S
        [TestCase(1, 6)]    // SW
        [TestCase(4, 24)]   // N
        [TestCase(6, 36)]   // E
        [TestCase(7, 42)]   // SE
        public void RowStart_IsDirectionTimesColumns(int direction, int expected)
        {
            Assert.That(BossDustFxMath.RowStart(direction), Is.EqualTo(expected));
        }

        [TestCase(8, 0)]
        [TestCase(-1, 42)]
        [TestCase(15, 42)]
        public void RowStart_WrapsOutOfRangeDirections(int direction, int expected)
        {
            Assert.That(BossDustFxMath.RowStart(direction), Is.EqualTo(expected));
        }

        [Test]
        public void Constants_MatchManifest()
        {
            Assert.That(BossDustFxMath.Columns, Is.EqualTo(6));
            Assert.That(BossDustFxMath.Rows, Is.EqualTo(8));
            Assert.That(BossDustFxMath.Fps, Is.EqualTo(18f));
            Assert.That(BossDustFxMath.WardenStepFrame, Is.EqualTo(7));
        }

        [Test]
        public void StepTime_IsFrameOverFps()
        {
            Assert.That(BossDustFxMath.StepTime(7, 12f), Is.EqualTo(7f / 12f).Within(1e-6f));
            Assert.That(BossDustFxMath.StepTime(0, 12f), Is.EqualTo(0f));
            Assert.That(BossDustFxMath.StepTime(7, 0f), Is.EqualTo(0f));
        }

        [TestCase(false, 0.5f, 0.58f, false)]
        [TestCase(false, 0.58f, 0.58f, true)]
        [TestCase(false, 0.9f, 0.58f, true)]
        [TestCase(true, 0.9f, 0.58f, false)]   // 이미 만들었으면 다시 만들지 않는다
        public void ShouldFire_OnlyOnceWhenEventTimeIsReached(bool fired, float elapsed, float eventTime, bool expected)
        {
            Assert.That(BossDustFxMath.ShouldFire(fired, elapsed, eventTime), Is.EqualTo(expected));
        }
    }
}
