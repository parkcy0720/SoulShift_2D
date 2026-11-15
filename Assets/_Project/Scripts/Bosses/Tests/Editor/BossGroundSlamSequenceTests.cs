using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossGroundSlamSequenceTests
    {
        private static (BossGroundSlamSequence sequence, List<string> log) Create(float recovery = 0.6f)
        {
            var sequence = new BossGroundSlamSequence(recovery);
            var log = new List<string>();
            sequence.Impact += () => log.Add("I");
            sequence.Completed += () => log.Add("C");
            return (sequence, log);
        }

        [Test]
        public void Begin_ImpactsImmediatelyOnce_ThenRecovers()
        {
            var (sequence, log) = Create();

            Assert.That(sequence.Step, Is.EqualTo(BossSlamStep.Idle));
            sequence.Begin();

            Assert.That(sequence.Step, Is.EqualTo(BossSlamStep.Recovery));
            Assert.That(log, Is.EqualTo(new[] { "I" }), "예고는 스케줄러가 맡으므로 시퀀스는 바로 내리찍는다");
        }

        [Test]
        public void Recovery_CompletesOnce_AndNeverImpactsAgain()
        {
            var (sequence, log) = Create(0.6f);
            sequence.Begin();

            sequence.Tick(0.5f);
            Assert.That(sequence.Step, Is.EqualTo(BossSlamStep.Recovery));
            sequence.Tick(0.2f);
            Assert.That(sequence.Step, Is.EqualTo(BossSlamStep.Done));
            sequence.Tick(5f);

            Assert.That(log, Is.EqualTo(new[] { "I", "C" }), "판정은 한 번, 완료도 한 번이다(놓쳐도 다시 시도하지 않는다)");
        }

        [Test]
        public void LargeDelta_CompletesInOneTick_WithoutExtraImpact()
        {
            var (sequence, log) = Create(0.6f);
            sequence.Begin();

            sequence.Tick(10f);

            Assert.That(log, Is.EqualTo(new[] { "I", "C" }));
        }

        [Test]
        public void Tick_BeforeBegin_DoesNothing()
        {
            var (sequence, log) = Create();

            sequence.Tick(5f);

            Assert.That(log, Is.Empty);
            Assert.That(sequence.Step, Is.EqualTo(BossSlamStep.Idle));
        }

        [Test]
        public void Cancel_ReturnsToIdle_WithoutEvents_AndStopsTheClock()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            sequence.Tick(0.3f);

            sequence.Cancel();
            sequence.Tick(5f);

            Assert.That(sequence.Step, Is.EqualTo(BossSlamStep.Idle));
            Assert.That(log, Is.EqualTo(new[] { "I" }), "취소는 완료 이벤트를 내지 않는다");
        }

        [Test]
        public void Begin_AfterCancel_ImpactsAgain()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            sequence.Cancel();

            sequence.Begin();

            Assert.That(log, Is.EqualTo(new[] { "I", "I" }));
        }

        [Test]
        public void ZeroRecovery_IsClampedToAMinimum()
        {
            var sequence = new BossGroundSlamSequence(0f);

            Assert.That(sequence.TotalSeconds, Is.GreaterThan(0f));
        }

        [TestCase(2.5f, 2.5f, 0f, true, TestName = "Inside_OnBoundary")]
        [TestCase(2.5f, 2.51f, 0f, false, TestName = "Inside_JustOutside")]
        [TestCase(2.5f, 0f, 0f, true, TestName = "Inside_AtCenter")]
        [TestCase(0f, 0f, 0f, false, TestName = "Inside_ZeroRadiusNeverHits")]
        [TestCase(-1f, 0f, 0f, false, TestName = "Inside_NegativeRadiusNeverHits")]
        public void IsInside_UsesDistanceFromCenter(float radius, float x, float y, bool expected)
        {
            Assert.That(BossGroundSlamMath.IsInside(Vector2.zero, radius, new Vector2(x, y)), Is.EqualTo(expected));
        }

        [Test]
        public void IsInside_UsesTheGivenCenter_NotTheOrigin()
        {
            var center = new Vector2(10f, -4f);

            Assert.That(BossGroundSlamMath.IsInside(center, 2f, new Vector2(11f, -4f)), Is.True);
            Assert.That(BossGroundSlamMath.IsInside(center, 2f, Vector2.zero), Is.False);
        }

        [Test]
        public void DamageIsScaledLikeOtherPatterns()
        {
            Assert.That(BossPatternMath.ScaledDamage(20f, 1.5f, 1.2f), Is.EqualTo(20f * 1.5f * 1.2f), "피해 = 공격력 × 배율 × 난이도(곱하는 순서 그대로)");
        }
    }
}
