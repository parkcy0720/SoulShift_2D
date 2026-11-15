using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossChainSweepSequenceTests
    {
        [Test]
        public void Begin_StartsAtTheStartAngle_WithEmptyInterval()
        {
            var sequence = new BossChainSweepSequence(30f, 720f, 180f);

            sequence.Begin();

            Assert.That(sequence.Step, Is.EqualTo(BossSweepStep.Sweeping));
            Assert.That(sequence.Angle, Is.EqualTo(30f));
            Assert.That(sequence.PreviousAngle, Is.EqualTo(30f));
        }

        [Test]
        public void Tick_AdvancesByRateTimesTime_AndKeepsThePreviousAngle()
        {
            var sequence = new BossChainSweepSequence(0f, 720f, 180f);
            sequence.Begin();

            sequence.Tick(0.5f);

            Assert.That(sequence.PreviousAngle, Is.EqualTo(0f));
            Assert.That(sequence.Angle, Is.EqualTo(90f).Within(0.001f));
            sequence.Tick(0.25f);
            Assert.That(sequence.PreviousAngle, Is.EqualTo(90f).Within(0.001f));
            Assert.That(sequence.Angle, Is.EqualTo(135f).Within(0.001f));
        }

        [Test]
        public void NegativeRate_RotatesTheOtherWay()
        {
            var sequence = new BossChainSweepSequence(0f, 360f, -90f);
            sequence.Begin();

            sequence.Tick(1f);

            Assert.That(sequence.Angle, Is.EqualTo(-90f).Within(0.001f));
        }

        [Test]
        public void TotalSeconds_IsDegreesOverRate()
        {
            Assert.That(new BossChainSweepSequence(0f, 720f, 180f).TotalSeconds, Is.EqualTo(4f).Within(0.0001f));
            Assert.That(new BossChainSweepSequence(0f, 720f, -180f).TotalSeconds, Is.EqualTo(4f).Within(0.0001f));
        }

        [Test]
        public void CompletesOnce_AfterTheTotalAngle_AndStopsAtTheEndAngle()
        {
            var sequence = new BossChainSweepSequence(0f, 360f, 180f);
            var completed = 0;
            sequence.Completed += () => completed++;
            sequence.Begin();

            for (int i = 0; i < 100; i++)
            {
                sequence.Tick(0.1f);
            }

            Assert.That(completed, Is.EqualTo(1));
            Assert.That(sequence.Step, Is.EqualTo(BossSweepStep.Done));
            Assert.That(sequence.Angle, Is.EqualTo(360f).Within(0.001f), "끝 각도를 넘어 돌지 않는다");
            Assert.That(sequence.SweptDegrees, Is.EqualTo(360f).Within(0.001f));
        }

        [Test]
        public void LargeDelta_ClampsToTheRemainingAngle_AndCompletesOnce()
        {
            var sequence = new BossChainSweepSequence(0f, 360f, 180f);
            var completed = 0;
            sequence.Completed += () => completed++;
            sequence.Begin();

            sequence.Tick(100f);

            Assert.That(sequence.Angle, Is.EqualTo(360f).Within(0.001f));
            Assert.That(sequence.PreviousAngle, Is.EqualTo(0f));
            Assert.That(completed, Is.EqualTo(1));
        }

        [Test]
        public void TickAfterDone_ClearsTheInterval_SoNothingIsJudgedAgain()
        {
            var sequence = new BossChainSweepSequence(0f, 90f, 90f);
            sequence.Begin();
            sequence.Tick(1f);

            sequence.Tick(1f);

            Assert.That(sequence.PreviousAngle, Is.EqualTo(sequence.Angle), "끝난 뒤에는 판정 구간이 비어 있다");
        }

        [Test]
        public void Tick_BeforeBegin_DoesNotMove()
        {
            var sequence = new BossChainSweepSequence(10f, 360f, 180f);

            sequence.Tick(5f);

            Assert.That(sequence.Step, Is.EqualTo(BossSweepStep.Idle));
            Assert.That(sequence.Angle, Is.EqualTo(10f));
        }

        [Test]
        public void Cancel_ReturnsToIdle_WithoutEvents()
        {
            var sequence = new BossChainSweepSequence(10f, 360f, 180f);
            var completed = 0;
            sequence.Completed += () => completed++;
            sequence.Begin();
            sequence.Tick(0.5f);

            sequence.Cancel();
            sequence.Tick(100f);

            Assert.That(sequence.Step, Is.EqualTo(BossSweepStep.Idle));
            Assert.That(sequence.Angle, Is.EqualTo(10f));
            Assert.That(completed, Is.Zero, "취소는 완료 이벤트를 내지 않는다");
        }

        [Test]
        public void TinyRate_IsClampedSoTheSweepStillEnds()
        {
            var sequence = new BossChainSweepSequence(0f, 10f, 0f);

            Assert.That(sequence.TotalSeconds, Is.LessThan(100f));
        }

        // ---- 판정 수학 ----

        [Test]
        public void IsSwept_HitsPointsInsideTheArc_AndMissesOutside()
        {
            var o = Vector2.zero;

            Assert.That(BossChainSweepMath.IsSwept(o, 0f, 90f, 4f, 0.4f, new Vector2(0f, 3f)), Is.True, "90도 방향, 반경 안");
            Assert.That(BossChainSweepMath.IsSwept(o, 0f, 90f, 4f, 0.4f, new Vector2(-3f, 0f)), Is.False, "180도 방향은 구간 밖");
            Assert.That(BossChainSweepMath.IsSwept(o, 0f, 90f, 4f, 0.4f, new Vector2(0f, 6f)), Is.False, "구간 안이어도 사슬 길이 밖");
        }

        [Test]
        public void IsSwept_WorksForNegativeSweepDirection()
        {
            var o = Vector2.zero;

            Assert.That(BossChainSweepMath.IsSwept(o, 0f, -90f, 4f, 0.4f, new Vector2(0f, -3f)), Is.True);
            Assert.That(BossChainSweepMath.IsSwept(o, 0f, -90f, 4f, 0.4f, new Vector2(0f, 3f)), Is.False);
        }

        [Test]
        public void IsSwept_HandlesAnglesBeyond360AndNegative()
        {
            var o = Vector2.zero;

            Assert.That(BossChainSweepMath.IsSwept(o, 350f, 370f, 4f, 0.3f, new Vector2(3f, 0f)), Is.True, "350→370도 구간이 0도를 지난다");
            Assert.That(BossChainSweepMath.IsSwept(o, -20f, -10f, 4f, 0.3f, new Vector2(3f, -0.7f)), Is.True, "-20→-10도 구간(약 -13도 위치)");
            Assert.That(BossChainSweepMath.IsSwept(o, 710f, 730f, 4f, 0.3f, new Vector2(3f, 0f)), Is.True, "두 바퀴째도 같은 판정");
        }

        [Test]
        public void IsSwept_ChainWidthWidensTheArcEdges()
        {
            var o = Vector2.zero;
            var justPastEnd = new Vector2(Mathf.Cos(100f * Mathf.Deg2Rad), Mathf.Sin(100f * Mathf.Deg2Rad)) * 3f; // 구간(0~90도) 끝에서 10도 밖

            Assert.That(BossChainSweepMath.IsSwept(o, 0f, 90f, 4f, 0.05f, justPastEnd), Is.False, "가는 사슬은 닿지 않는다");
            Assert.That(BossChainSweepMath.IsSwept(o, 0f, 90f, 4f, 1f, justPastEnd), Is.True, "굵은 사슬(각도 여유 약 18도)은 닿는다");
        }

        [Test]
        public void IsSwept_EmptyInterval_JudgesTheChainLineItself()
        {
            var o = Vector2.zero;

            Assert.That(BossChainSweepMath.IsSwept(o, 45f, 45f, 4f, 0.4f, new Vector2(2f, 2f)), Is.True, "사슬 위의 점");
            Assert.That(BossChainSweepMath.IsSwept(o, 45f, 45f, 4f, 0.4f, new Vector2(-2f, 2f)), Is.False, "사슬에서 먼 점");
        }

        [Test]
        public void IsSwept_FullTurnOrMore_HitsEverythingInRange()
        {
            Assert.That(BossChainSweepMath.IsSwept(Vector2.zero, 0f, 400f, 4f, 0.1f, new Vector2(-3f, -1f)), Is.True);
            Assert.That(BossChainSweepMath.IsSwept(Vector2.zero, 0f, 400f, 4f, 0.1f, new Vector2(-30f, -1f)), Is.False, "반경 밖은 그대로 안 맞는다");
        }

        [Test]
        public void IsSwept_OnTopOfTheBoss_AlwaysHits()
        {
            Assert.That(BossChainSweepMath.IsSwept(Vector2.zero, 0f, 1f, 4f, 0.4f, new Vector2(0.1f, 0.1f)), Is.True);
        }

        [Test]
        public void IsSwept_ZeroLength_NeverHits()
        {
            Assert.That(BossChainSweepMath.IsSwept(Vector2.zero, 0f, 360f, 0f, 0.4f, Vector2.zero), Is.False);
        }

        [Test]
        public void IsSwept_UsesTheGivenOrigin()
        {
            var o = new Vector2(20f, 5f);

            Assert.That(BossChainSweepMath.IsSwept(o, 0f, 90f, 4f, 0.4f, o + new Vector2(2f, 2f)), Is.True);
            Assert.That(BossChainSweepMath.IsSwept(o, 0f, 90f, 4f, 0.4f, new Vector2(2f, 2f)), Is.False);
        }

        [Test]
        public void SlowSweepAcrossAFastFrame_DoesNotSkipAPoint()
        {
            // 한 프레임에 90도를 건너뛰어도(느린 프레임) 사이에 있는 점이 빠지지 않는다.
            var sequence = new BossChainSweepSequence(0f, 720f, 180f);
            sequence.Begin();
            sequence.Tick(0.5f);

            Assert.That(BossChainSweepMath.IsSwept(Vector2.zero, sequence.PreviousAngle, sequence.Angle, 4f, 0.3f, new Vector2(1.5f, 1.5f)), Is.True);
        }

        [Test]
        public void Direction_And_AngleOf_AreInverse()
        {
            foreach (var angle in new[] { 0f, 45f, 90f, 135f, -90f, 179f })
            {
                Assert.That(BossChainSweepMath.AngleOf(BossChainSweepMath.Direction(angle)), Is.EqualTo(angle).Within(0.01f));
            }

            Assert.That(BossChainSweepMath.AngleOf(Vector2.zero), Is.Zero);
            Assert.That(BossChainSweepMath.AngleOf(new Vector2(1f, 1f), new Vector2(1f, 5f)), Is.EqualTo(90f).Within(0.01f));
        }
    }
}
