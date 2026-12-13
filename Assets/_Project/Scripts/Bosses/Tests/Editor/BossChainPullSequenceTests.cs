using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossChainPullSequenceTests
    {
        private static (BossChainPullSequence sequence, List<string> log) Create(
            float range = 6f, float speed = 12f, float retract = 0.25f, float guard = 1.75f)
        {
            var sequence = new BossChainPullSequence(range, speed, retract, guard);
            var log = new List<string>();
            sequence.PullStarted += () => log.Add("P");
            sequence.RetractStarted += () => log.Add("R");
            sequence.Completed += () => log.Add("C");
            return (sequence, log);
        }

        [Test]
        public void Begin_StartsThrowingFromTheBoss()
        {
            var (sequence, log) = Create();

            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Idle));
            sequence.Begin();

            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Throw));
            Assert.That(sequence.TipDistance, Is.Zero);
            Assert.That(log, Is.Empty, "첫 예고는 스케줄러가 맡으므로 시퀀스는 바로 던지기다");
        }

        [Test]
        public void Throw_ExtendsTheTipAtThrowSpeed()
        {
            var (sequence, _) = Create(6f, 12f);
            sequence.Begin();

            sequence.Tick(0.25f);

            Assert.That(sequence.TipDistance, Is.EqualTo(3f).Within(0.0001f));
            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Throw));
        }

        [Test]
        public void Miss_ReachingRangeRetracts_ThenCompletesOnce()
        {
            var (sequence, log) = Create(6f, 12f, 0.25f);
            sequence.Begin();

            for (int i = 0; i < 100 && sequence.Step != BossChainPullStep.Done; i++)
            {
                sequence.Tick(0.05f);
            }

            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Done));
            Assert.That(sequence.DidHit, Is.False);
            Assert.That(log, Is.EqualTo(new[] { "R", "C" }), "놓치면 당김 없이 회수 → 완료 한 번");

            sequence.Tick(5f);
            Assert.That(log, Is.EqualTo(new[] { "R", "C" }), "끝난 뒤에는 이벤트가 다시 나지 않는다");
        }

        [Test]
        public void Hit_DuringThrow_HoldsTheTipAndWaitsForPullToEnd()
        {
            var (sequence, log) = Create(6f, 12f);
            sequence.Begin();
            sequence.Tick(0.2f);
            float tip = sequence.TipDistance;

            sequence.Hit();
            sequence.Tick(0.5f);

            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Pulling));
            Assert.That(sequence.DidHit, Is.True);
            Assert.That(sequence.TipDistance, Is.EqualTo(tip), "당기는 동안 사슬 끝 거리는 그대로다");
            Assert.That(log, Is.EqualTo(new[] { "P" }));
        }

        [Test]
        public void PullEnded_StartsRetract_ThenCompletes()
        {
            var (sequence, log) = Create(6f, 12f, 0.25f);
            sequence.Begin();
            sequence.Tick(0.2f);
            sequence.Hit();

            sequence.PullEnded();
            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Retract));
            sequence.Tick(0.3f);

            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Done));
            Assert.That(log, Is.EqualTo(new[] { "P", "R", "C" }));
        }

        [Test]
        public void Pulling_WithoutEndNotice_GivesUpAfterTheGuardTime()
        {
            var (sequence, log) = Create(6f, 12f, 0.25f, 1f);
            sequence.Begin();
            sequence.Tick(0.1f);
            sequence.Hit();

            sequence.Tick(0.9f);
            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Pulling), "안전 시간 전에는 계속 기다린다");

            sequence.Tick(0.2f);
            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Retract));
            Assert.That(log, Is.EqualTo(new[] { "P", "R" }));
        }

        [Test]
        public void Hit_OutsideThrow_IsIgnored()
        {
            var (sequence, log) = Create();

            sequence.Hit();
            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Idle));

            sequence.Begin();
            sequence.Hit();
            sequence.Hit();
            Assert.That(log, Is.EqualTo(new[] { "P" }), "한 번 맞으면 다시 맞지 않는다");

            sequence.PullEnded();
            sequence.Hit();
            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Retract), "회수 중 맞음은 무시한다");
        }

        [Test]
        public void PullEnded_WhenNotPulling_IsIgnored()
        {
            var (sequence, log) = Create();
            sequence.Begin();

            sequence.PullEnded();

            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Throw));
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void Retract_ShrinksTheTipLinearlyToZero()
        {
            var (sequence, _) = Create(6f, 12f, 0.4f);
            sequence.Begin();
            sequence.Tick(0.25f);
            sequence.Hit();
            sequence.PullEnded();
            float from = sequence.TipDistance;

            Assert.That(sequence.RetractTipDistance, Is.EqualTo(from).Within(0.0001f));
            sequence.Tick(0.2f);
            Assert.That(sequence.RetractTipDistance, Is.EqualTo(from * 0.5f).Within(0.0001f), "절반 시간이 지나면 절반 거리");
        }

        [Test]
        public void LargeDeltaTime_CarriesOverThroughAllSteps()
        {
            var (sequence, log) = Create(6f, 12f, 0.25f);
            sequence.Begin();

            sequence.Tick(10f);

            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Done));
            Assert.That(log, Is.EqualTo(new[] { "R", "C" }));
        }

        [Test]
        public void Cancel_ResetsWithoutEvents_AndCanBeginAgain()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            sequence.Tick(0.2f);
            sequence.Hit();
            log.Clear();

            sequence.Cancel();

            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Idle));
            Assert.That(sequence.TipDistance, Is.Zero);
            Assert.That(sequence.DidHit, Is.False);
            Assert.That(log, Is.Empty, "취소는 이벤트를 내지 않는다");

            sequence.Begin();
            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Throw));
        }

        [Test]
        public void Tick_WhenIdleOrDone_OrNonPositive_DoesNothing()
        {
            var (sequence, log) = Create();
            sequence.Tick(1f);
            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Idle));

            sequence.Begin();
            sequence.Tick(0f);
            sequence.Tick(-1f);
            Assert.That(sequence.TipDistance, Is.Zero);
            Assert.That(log, Is.Empty);
        }

        [Test]
        public void MaxSeconds_CoversThrowGuardAndRetract()
        {
            var (sequence, _) = Create(6f, 12f, 0.25f, 1.75f);

            Assert.That(sequence.MaxSeconds, Is.EqualTo(0.5f + 1.75f + 0.25f).Within(0.0001f));
        }

        [Test]
        public void Constructor_ClampsNonPositiveValues()
        {
            var sequence = new BossChainPullSequence(-1f, 0f, 0f, 0f);

            Assert.That(sequence.Range, Is.GreaterThan(0f));
            sequence.Begin();
            sequence.Tick(100f);
            Assert.That(sequence.Step, Is.EqualTo(BossChainPullStep.Done), "잘못된 값이어도 멈추지 않고 끝난다");
        }
    }

    public sealed class BossChainPullMathTests
    {
        [Test]
        public void SegmentHits_PointOnTheChain_Hits()
        {
            Assert.That(BossChainPullMath.SegmentHits(Vector2.zero, Vector2.right, 6f, 0.35f, new Vector2(3f, 0.2f), 0.3f), Is.True);
        }

        [Test]
        public void SegmentHits_UsesChainHalfWidthPlusPlayerRadius()
        {
            Assert.That(BossChainPullMath.SegmentHits(Vector2.zero, Vector2.right, 6f, 0.35f, new Vector2(3f, 0.64f), 0.3f), Is.True);
            Assert.That(BossChainPullMath.SegmentHits(Vector2.zero, Vector2.right, 6f, 0.35f, new Vector2(3f, 0.66f), 0.3f), Is.False);
        }

        [Test]
        public void SegmentHits_BeyondTheTip_OrBehindTheBoss_Misses()
        {
            Assert.That(BossChainPullMath.SegmentHits(Vector2.zero, Vector2.right, 3f, 0.35f, new Vector2(4f, 0f), 0.3f), Is.False, "아직 사슬이 닿지 않은 곳");
            Assert.That(BossChainPullMath.SegmentHits(Vector2.zero, Vector2.right, 3f, 0.35f, new Vector2(-2f, 0f), 0.3f), Is.False, "보스 뒤쪽");
        }

        [Test]
        public void SegmentHits_TipEndIsRoundedByTheRadius()
        {
            Assert.That(BossChainPullMath.SegmentHits(Vector2.zero, Vector2.right, 3f, 0.35f, new Vector2(3.5f, 0f), 0.3f), Is.True);
        }

        [Test]
        public void SegmentHits_WorksForAnyDirection_AndNormalizesIt()
        {
            Assert.That(BossChainPullMath.SegmentHits(new Vector2(1f, 1f), new Vector2(0f, 5f), 4f, 0.2f, new Vector2(1.1f, 4f), 0.2f), Is.True);
        }

        [Test]
        public void SegmentHits_InvalidArguments_Miss()
        {
            Assert.That(BossChainPullMath.SegmentHits(Vector2.zero, Vector2.zero, 6f, 0.35f, new Vector2(1f, 0f), 0.3f), Is.False);
            Assert.That(BossChainPullMath.SegmentHits(Vector2.zero, Vector2.right, 0f, 0.35f, new Vector2(0f, 0f), 0.3f), Is.False);
            Assert.That(BossChainPullMath.SegmentHits(Vector2.zero, Vector2.right, 6f, -1f, new Vector2(1f, 0f), 0.3f), Is.False);
        }

        [Test]
        public void PullTarget_StopsAtTheStopDistanceOnTheLineToThePlayer()
        {
            var target = BossChainPullMath.PullTarget(new Vector2(1f, 1f), new Vector2(7f, 1f), 1.2f);

            Assert.That(target.x, Is.EqualTo(2.2f).Within(0.0001f));
            Assert.That(target.y, Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void PullTarget_PlayerAlreadyCloserThanStopDistance_StaysPut()
        {
            var player = new Vector2(1f, 0.5f);

            Assert.That(BossChainPullMath.PullTarget(Vector2.zero, player, 1.2f), Is.EqualTo(player));
            Assert.That(BossChainPullMath.PullTarget(Vector2.zero, Vector2.zero, 1.2f), Is.EqualTo(Vector2.zero), "같은 자리여도 NaN이 나오지 않는다");
        }
    }
}
