using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    /// <summary>보스 공격 모션의 타격 시각·길이 계산(순수 함수)을 README 기준 값으로 확인한다.</summary>
    public sealed class BossAttackTimingTests
    {
        [TestCase(4, 12f, 1f / 3f)]   // 집행관: 타격 4번 프레임은 12FPS에서 0.3333초
        [TestCase(4, 16f, 0.25f)]     // 감찰관: 16FPS에서 0.25초
        [TestCase(0, 12f, 0f)]
        [TestCase(7, 16f, 0.4375f)]
        public void FrameStartTime_IsFrameOverFps(int frame, float fps, float expected)
        {
            Assert.That(BossAttackTiming.FrameStartTime(frame, fps), Is.EqualTo(expected).Within(1e-6f));
        }

        [TestCase(-1, 12f)]
        [TestCase(4, 0f)]
        [TestCase(4, -3f)]
        public void FrameStartTime_InvalidInput_IsZero(int frame, float fps)
        {
            Assert.That(BossAttackTiming.FrameStartTime(frame, fps), Is.EqualTo(0f));
        }

        [TestCase(8, 12f, 8f / 12f)]  // 집행관 약 0.67초
        [TestCase(8, 16f, 0.5f)]      // 감찰관 0.5초
        public void ClipDuration_IsFramesOverFps(int frames, float fps, float expected)
        {
            Assert.That(BossAttackTiming.ClipDuration(frames, fps), Is.EqualTo(expected).Within(1e-6f));
        }

        [TestCase(0, 12f)]
        [TestCase(8, 0f)]
        public void ClipDuration_InvalidInput_IsZero(int frames, float fps)
        {
            Assert.That(BossAttackTiming.ClipDuration(frames, fps), Is.EqualTo(0f));
        }

        [Test]
        public void HitFrame_IsInsideClip()
        {
            Assert.That(BossAttackTiming.FrameStartTime(4, 12f), Is.LessThan(BossAttackTiming.ClipDuration(8, 12f)));
            Assert.That(BossAttackTiming.FrameStartTime(4, 16f), Is.LessThan(BossAttackTiming.ClipDuration(8, 16f)));
        }

        [Test]
        public void IsHitDue_FalseBeforeAndTrueAtOrAfterHitTime()
        {
            Assert.That(BossAttackTiming.IsHitDue(0.30f, 1f / 3f), Is.False);
            Assert.That(BossAttackTiming.IsHitDue(1f / 3f, 1f / 3f), Is.True);
            Assert.That(BossAttackTiming.IsHitDue(0.5f, 1f / 3f), Is.True);
        }

        [TestCase(true, true, 1f, true)]
        [TestCase(false, true, 1f, false)]   // 사망
        [TestCase(true, false, 1f, false)]   // 비활성
        [TestCase(true, true, 0f, false)]    // 일시정지
        [TestCase(true, true, 0.5f, true)]   // 느려진 시간은 정지가 아니다
        public void CanDealHit_RequiresAliveEnabledAndRunningTime(bool alive, bool enabled, float timeScale, bool expected)
        {
            Assert.That(BossAttackTiming.CanDealHit(alive, enabled, timeScale), Is.EqualTo(expected));
        }
    }
}
