using NUnit.Framework;

namespace SoulShift.Enemies.Tests
{
    public sealed class CorpseExpiryBlinkTests
    {
        private static float Opacity(float remaining) => CorpseExpiryBlink.Opacity(remaining,
            CorpseExpiryBlink.DefaultWindowSeconds, CorpseExpiryBlink.DefaultFastSeconds,
            CorpseExpiryBlink.DefaultSlowBlinksPerSecond, CorpseExpiryBlink.DefaultFastBlinksPerSecond,
            CorpseExpiryBlink.DefaultMinOpacity);

        // 불투명도가 최저 근처로 내려갔다 올라오는 횟수 = 깜빡임 횟수.
        private static int CountBlinks(float fromRemaining, float toRemaining)
        {
            var blinks = 0;
            var low = false;
            for (var remaining = fromRemaining; remaining >= toRemaining; remaining -= 0.001f)
            {
                var isLow = Opacity(remaining) < 0.35f;
                if (isLow && !low) blinks++;
                low = isLow;
            }

            return blinks;
        }

        [TestCase(2f)]
        [TestCase(2.5f)]
        [TestCase(10f)]
        public void NoBlinkBeforeLastWindow(float remaining)
        {
            Assert.That(Opacity(remaining), Is.EqualTo(1f));
        }

        [Test]
        public void StartsFullyOpaqueAndNeverLeavesApprovedRange()
        {
            Assert.That(Opacity(1.999f), Is.EqualTo(1f).Within(0.001f));
            for (var remaining = 2f; remaining >= 0f; remaining -= 0.0005f)
            {
                var opacity = Opacity(remaining);
                Assert.That(opacity, Is.InRange(0.3f - 1e-4f, 1f + 1e-4f), $"remaining {remaining}");
            }
        }

        [Test]
        public void BlinksTwicePerSecondFirstThenFourTimesInLastSecond()
        {
            Assert.That(CountBlinks(2f, 1f), Is.EqualTo(2));
            Assert.That(CountBlinks(1f, 0f), Is.EqualTo(4));
        }

        [Test]
        public void SpeedChangeKeepsPhaseContinuous()
        {
            Assert.That(Opacity(1.0001f), Is.EqualTo(Opacity(0.9999f)).Within(0.01f));
        }

        [Test]
        public void ReachesApprovedMinimumOpacity()
        {
            Assert.That(Opacity(1.75f), Is.EqualTo(0.3f).Within(0.001f), "첫 번째 깜빡임의 가장 어두운 지점");
            Assert.That(Opacity(0.875f), Is.EqualTo(0.3f).Within(0.001f), "빨라진 구간의 가장 어두운 지점");
        }

        [Test]
        public void InvalidSettingsMeanNoBlink()
        {
            Assert.That(CorpseExpiryBlink.Opacity(1f, 0f, 1f, 2f, 4f, 0.3f), Is.EqualTo(1f));
            Assert.That(CorpseExpiryBlink.Opacity(float.NaN, 2f, 1f, 2f, 4f, 0.3f), Is.EqualTo(1f));
        }

        [Test]
        public void MinimumOpacityIsConfigurable()
        {
            Assert.That(CorpseExpiryBlink.Opacity(1.75f, 2f, 1f, 2f, 4f, 0.6f), Is.EqualTo(0.6f).Within(0.001f));
        }
    }
}
