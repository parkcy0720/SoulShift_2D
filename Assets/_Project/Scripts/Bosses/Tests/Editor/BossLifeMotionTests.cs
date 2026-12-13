using NUnit.Framework;

namespace SoulShift.Bosses.Tests
{
    /// <summary>보스 피격 재생 조건·사망 연출 시간·시트 규격 상수를 A의 README 값으로 확인한다(순수 함수).</summary>
    public sealed class BossLifeMotionTests
    {
        [Test]
        public void ShouldPlayHit_AliveIdleAndFirstHit_IsTrue()
        {
            Assert.That(BossLifeMotion.ShouldPlayHit(true, false, -1f, 0.3f), Is.True);
        }

        [Test]
        public void ShouldPlayHit_Dead_IsFalse_DeathHasPriority()
        {
            Assert.That(BossLifeMotion.ShouldPlayHit(false, false, -1f, 0.3f), Is.False);
        }

        [Test]
        public void ShouldPlayHit_WhileAttackOrPatternMotionPlays_IsFalse()
        {
            Assert.That(BossLifeMotion.ShouldPlayHit(true, true, 5f, 0.3f), Is.False);
        }

        [TestCase(0.0f, false)]
        [TestCase(0.29f, false)]
        [TestCase(0.3f, true)]
        [TestCase(1.0f, true)]
        public void ShouldPlayHit_RespectsMinimumInterval(float sinceLast, bool expected)
        {
            Assert.That(BossLifeMotion.ShouldPlayHit(true, false, sinceLast, 0.3f), Is.EqualTo(expected));
        }

        [TestCase(14f / 12f, 0.5f, 14f / 12f + 0.5f)]
        [TestCase(1f, 0f, 1f)]
        [TestCase(-1f, 0.5f, 0.5f)]
        [TestCase(1f, -2f, 1f)]
        public void DeathPresentationDuration_IsClipPlusHold_IgnoringNegatives(float clip, float hold, float expected)
        {
            Assert.That(BossLifeMotion.DeathPresentationDuration(clip, hold), Is.EqualTo(expected).Within(1e-6f));
        }

        [Test]
        public void SheetConstants_MatchReadme()
        {
            Assert.That(BossLifeMotion.HitDuration, Is.EqualTo(6f / 18f).Within(1e-6f), "피격 약 0.33초");
            Assert.That(BossLifeMotion.DeathClipDuration, Is.EqualTo(14f / 12f).Within(1e-6f), "사망 약 1.17초");
            Assert.That(BossLifeMotion.EntranceDuration, Is.EqualTo(1f).Within(1e-6f), "등장 1초(12프레임 12FPS)");
            Assert.That(BossLifeMotion.MinHitInterval, Is.LessThanOrEqualTo(BossLifeMotion.HitDuration), "최소 간격이 모션보다 길면 모션이 끝난 뒤에도 못 재생한다");
            Assert.That(BossLifeMotion.DeathPrefix, Is.EqualTo("Death_"), "EnemyAnimator2D가 사망 때 재생하는 이름과 같아야 한다");
            Assert.That(BossLifeMotion.CorpsePrefix, Is.EqualTo("Corpse_"));
        }
    }
}
