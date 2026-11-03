using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    /// <summary>보스 FX의 순수 계산(충격파 FX 크기·재생 프레임)과 최종 보스 모션 표를 A의 manifest·README 값으로 확인한다.</summary>
    public sealed class BossFxMathTests
    {
        [Test]
        public void ShockwaveFxScale_DefaultRadiusFour_IsEightSevenths()
        {
            // 보이는 지름 224px = 7유닛을 실제 지름 8유닛(반경 4)으로 늘리는 배율(README의 8/7).
            Assert.That(BossFxMath.ShockwaveFxScale(4f), Is.EqualTo(8f / 7f).Within(1e-5f));
        }

        [TestCase(2f, 4f / 7f)]
        [TestCase(3.5f, 1f)]
        [TestCase(7f, 2f)]
        public void ShockwaveFxScale_ScalesLinearlyWithRadius(float radius, float expected)
        {
            Assert.That(BossFxMath.ShockwaveFxScale(radius), Is.EqualTo(expected).Within(1e-5f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void ShockwaveFxScale_NonPositiveRadius_IsZero(float radius)
        {
            Assert.That(BossFxMath.ShockwaveFxScale(radius), Is.EqualTo(0f));
        }

        [TestCase(0f, 20f, 8, 0)]
        [TestCase(0.049f, 20f, 8, 0)]
        [TestCase(0.05f, 20f, 8, 1)]
        [TestCase(0.151f, 20f, 8, 3)]
        [TestCase(0.399f, 20f, 8, 7)]
        public void FrameIndex_FollowsFps(float elapsed, float fps, int count, int expected)
        {
            Assert.That(BossFxMath.FrameIndex(elapsed, fps, count), Is.EqualTo(expected));
        }

        [TestCase(0.4f, 20f, 8)]   // 마지막 프레임이 끝나는 순간
        [TestCase(5f, 20f, 8)]
        [TestCase(-0.1f, 20f, 8)]
        [TestCase(0.1f, 0f, 8)]
        [TestCase(0.1f, 20f, 0)]
        public void FrameIndex_FinishedOrInvalid_IsMinusOne(float elapsed, float fps, int count)
        {
            Assert.That(BossFxMath.FrameIndex(elapsed, fps, count), Is.EqualTo(-1));
        }

        [Test]
        public void Duration_IsFramesOverFps()
        {
            Assert.That(BossFxMath.Duration(20f, 8), Is.EqualTo(0.4f).Within(1e-6f));
            Assert.That(BossFxMath.Duration(0f, 8), Is.EqualTo(0f));
        }

        [Test]
        public void FinalBossMotion_Durations_AreFramesOverFps()
        {
            Assert.That(FinalBossMotion.RadialCast.Duration, Is.EqualTo(5f / 16f).Within(1e-6f));
            Assert.That(FinalBossMotion.ShockwaveStrike.Duration, Is.EqualTo(4f / 16f).Within(1e-6f));
            Assert.That(FinalBossMotion.ChargeRecover.Duration, Is.EqualTo(2f / 12f).Within(1e-6f));
        }

        [Test]
        public void FinalBossMotion_EveryClipStaysInsideEightFrameSheet_WithUniquePrefixes()
        {
            var prefixes = new System.Collections.Generic.HashSet<string>();
            foreach (var clip in FinalBossMotion.All)
            {
                Assert.That(clip.StartFrame, Is.GreaterThanOrEqualTo(0));
                Assert.That(clip.StartFrame + clip.FrameCount, Is.LessThanOrEqualTo(8), clip.StatePrefix);
                Assert.That(clip.Fps, Is.GreaterThan(0f));
                Assert.That(prefixes.Add(clip.StatePrefix), Is.True, "상태 이름 접두어가 겹치면 안 된다");
            }
        }
    }
}
