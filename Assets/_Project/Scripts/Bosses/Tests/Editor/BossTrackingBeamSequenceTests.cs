using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossTrackingBeamSequenceTests
    {
        private static (BossTrackingBeamSequence sequence, List<string> log) Create(float track = 1f, float lockSeconds = 0.5f,
            float fire = 0.9f, float tick = 0.3f, float turn = 90f)
        {
            var sequence = new BossTrackingBeamSequence(track, lockSeconds, fire, tick, turn);
            var log = new List<string>();
            sequence.StepStarted += step => log.Add(step.ToString());
            sequence.FireTick += index => log.Add("tick" + index);
            sequence.Completed += () => log.Add("completed");
            return (sequence, log);
        }

        private static void Run(BossTrackingBeamSequence sequence, float seconds, float target = 0f, float step = 0.05f)
        {
            for (float t = 0f; t < seconds - 0.0001f && sequence.Step != BossBeamStep.Done; t += step)
            {
                sequence.Tick(step, target);
            }
        }

        [Test]
        public void Begin_StartsTrackingAtTheGivenAngle()
        {
            var (sequence, log) = Create();
            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Idle));

            sequence.Begin(30f);

            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Track));
            Assert.That(sequence.AimDegrees, Is.EqualTo(30f));
            Assert.That(log, Is.EqualTo(new[] { "Track" }));
        }

        [Test]
        public void RunsTrackLockFireDone_InOrder_WithTicksAndOneCompletion()
        {
            var (sequence, log) = Create(1f, 0.5f, 0.9f, 0.3f);
            sequence.Begin(0f);

            Run(sequence, 5f);

            Assert.That(log, Is.EqualTo(new[] { "Track", "Lock", "Fire", "tick0", "tick1", "tick2", "Done", "completed" }),
                "발사 틱은 0, 0.3, 0.6초에 나오고 0.9초(발사 시간)에는 나오지 않는다");
            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Done));
            Assert.That(sequence.TicksEmitted, Is.EqualTo(3));
            Assert.That(sequence.TotalTicks, Is.EqualTo(3));
            Assert.That(sequence.TotalSeconds, Is.EqualTo(2.4f).Within(0.0001f));

            sequence.Tick(5f, 0f);
            Assert.That(log.Count, Is.EqualTo(8), "끝난 뒤에는 아무 일도 일어나지 않는다");
        }

        [Test]
        public void FirstTick_FiresTheMomentFireStarts_NotAfterAnInterval()
        {
            var (sequence, log) = Create(0.2f, 0.2f, 1f, 0.5f);
            sequence.Begin(0f);

            sequence.Tick(0.2f, 0f);
            sequence.Tick(0.2f, 0f);

            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Fire));
            Assert.That(log, Is.EqualTo(new[] { "Track", "Lock", "Fire", "tick0" }));
        }

        [TestCase(0.9f, 0.3f, 3)]
        [TestCase(1f, 0.3f, 4)]
        [TestCase(0.5f, 1f, 1)]
        [TestCase(1f, 0.25f, 4)]
        public void TotalTicks_IsCeilingOfFireOverInterval_AndMatchesEmittedTicks(float fire, float interval, int expected)
        {
            var (sequence, _) = Create(0.1f, 0.1f, fire, interval);
            Assert.That(sequence.TotalTicks, Is.EqualTo(expected));

            sequence.Begin(0f);
            Run(sequence, 10f, 0f, 0.01f);

            Assert.That(sequence.TicksEmitted, Is.EqualTo(expected));
        }

        [Test]
        public void Tracking_TurnsTowardTargetNoFasterThanTurnSpeed()
        {
            var (sequence, _) = Create(1f, 0.5f, 0.9f, 0.3f, 90f);
            sequence.Begin(0f);

            Run(sequence, 0.5f, 180f);
            Assert.That(sequence.AimDegrees, Is.EqualTo(45f).Within(0.01f), "0.5초 × 90도/초");

            Run(sequence, 0.5f, 180f);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(sequence.AimDegrees, 180f)), Is.EqualTo(90f).Within(0.01f));
        }

        [Test]
        public void Tracking_StopsAtTheTarget_AndTakesTheShortWayAround()
        {
            var (sequence, _) = Create(2f, 0.5f, 0.9f, 0.3f, 360f);
            sequence.Begin(170f);

            Run(sequence, 1f, -170f); // 짧은 쪽은 +20도(170 → 190)

            Assert.That(Mathf.Abs(Mathf.DeltaAngle(sequence.AimDegrees, -170f)), Is.LessThan(0.01f));
        }

        [Test]
        public void Lock_FreezesTheAimEvenIfTheTargetMoves()
        {
            var (sequence, _) = Create(0.5f, 0.5f, 0.9f, 0.3f, 1000f);
            sequence.Begin(0f);
            Run(sequence, 0.5f, 90f);
            Assert.That(sequence.AimDegrees, Is.EqualTo(90f).Within(0.01f));
            sequence.Tick(0.01f, 90f);
            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Lock));

            Run(sequence, 0.4f, -90f);

            Assert.That(sequence.AimDegrees, Is.EqualTo(90f).Within(0.01f), "고정 중에는 방향이 바뀌지 않는다");
        }

        [Test]
        public void LargeDelta_CarriesOverIntoLaterSteps()
        {
            var (sequence, log) = Create(0.2f, 0.2f, 0.6f, 0.3f);
            sequence.Begin(0f);

            sequence.Tick(10f, 0f);

            Assert.That(log, Is.EqualTo(new[] { "Track", "Lock", "Fire", "tick0", "tick1", "Done", "completed" }));
        }

        [Test]
        public void ZeroLengthTrackAndLock_GoStraightToFire()
        {
            var (sequence, log) = Create(0f, 0f, 0.3f, 0.3f);
            sequence.Begin(0f);

            sequence.Tick(0.01f, 0f);

            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Fire));
            Assert.That(log, Is.EqualTo(new[] { "Track", "Lock", "Fire", "tick0" }));
        }

        [Test]
        public void Cancel_ResetsWithoutEvents_AndNothingHappensAfter()
        {
            var (sequence, log) = Create();
            sequence.Begin(0f);
            Run(sequence, 1.6f);
            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Fire));
            int before = log.Count;

            sequence.Cancel();
            sequence.Tick(5f, 0f);

            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Idle));
            Assert.That(sequence.TicksEmitted, Is.Zero);
            Assert.That(log.Count, Is.EqualTo(before), "취소는 이벤트를 내지 않고, 취소 뒤에는 시간이 흘러도 틱이 나오지 않는다");
        }

        [Test]
        public void CancelInsideTickHandler_StopsFurtherTicksAndCompletion()
        {
            var sequence = new BossTrackingBeamSequence(0.1f, 0.1f, 1f, 0.2f, 90f);
            int ticks = 0;
            bool completed = false;
            sequence.FireTick += _ =>
            {
                ticks++;
                sequence.Cancel();
            };
            sequence.Completed += () => completed = true;
            sequence.Begin(0f);

            sequence.Tick(5f, 0f);

            Assert.That(ticks, Is.EqualTo(1));
            Assert.That(completed, Is.False);
            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Idle));
        }

        [Test]
        public void Begin_WhileRunning_RestartsFromTrack()
        {
            var (sequence, log) = Create();
            sequence.Begin(0f);
            Run(sequence, 2f);

            sequence.Begin(45f);

            Assert.That(sequence.Step, Is.EqualTo(BossBeamStep.Track));
            Assert.That(sequence.AimDegrees, Is.EqualTo(45f));
            Assert.That(sequence.TicksEmitted, Is.Zero);
            Assert.That(log[log.Count - 1], Is.EqualTo("Track"));
        }

        [Test]
        public void InvalidValues_AreClamped_SoTheSequenceStillFinishes()
        {
            var sequence = new BossTrackingBeamSequence(-1f, -1f, 0f, 0f, -5f);
            bool completed = false;
            sequence.Completed += () => completed = true;
            sequence.Begin(0f);

            sequence.Tick(5f, 90f);

            Assert.That(completed, Is.True);
            Assert.That(sequence.AimDegrees, Is.EqualTo(0f), "음수 회전 속도는 0으로 본다");
        }
    }

    public sealed class BossBeamMathTests
    {
        [TestCase(1f, 0f, 0f)]
        [TestCase(0f, 1f, 90f)]
        [TestCase(-1f, 0f, 180f)]
        [TestCase(0f, -1f, -90f)]
        public void AngleDegrees_MatchesDirection(float x, float y, float expected)
        {
            Assert.That(BossBeamMath.AngleDegrees(new Vector2(x, y)), Is.EqualTo(expected).Within(0.001f));
        }

        [Test]
        public void AngleDegrees_ZeroVector_IsZero()
        {
            Assert.That(BossBeamMath.AngleDegrees(Vector2.zero), Is.Zero);
        }

        [Test]
        public void Direction_IsUnitLength_AndInvertsAngle()
        {
            foreach (var degrees in new[] { 0f, 30f, 90f, 135f, -60f, 180f })
            {
                var direction = BossBeamMath.Direction(degrees);
                Assert.That(direction.magnitude, Is.EqualTo(1f).Within(0.0001f));
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(BossBeamMath.AngleDegrees(direction), degrees)), Is.LessThan(0.001f));
            }
        }

        [Test]
        public void RotateToward_NeverOvershootsAndIgnoresNegativeDelta()
        {
            Assert.That(BossBeamMath.RotateToward(0f, 10f, 30f), Is.EqualTo(10f).Within(0.001f));
            Assert.That(BossBeamMath.RotateToward(0f, 100f, 30f), Is.EqualTo(30f).Within(0.001f));
            Assert.That(BossBeamMath.RotateToward(0f, 100f, -30f), Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void Length_IsCutAtThePlayableEdge_OrFullWhenUnbounded()
        {
            var area = new Rect(-10f, -10f, 20f, 20f);

            Assert.That(BossBeamMath.Length(true, area, Vector2.zero, Vector2.right, 16f), Is.EqualTo(10f).Within(0.001f));
            Assert.That(BossBeamMath.Length(true, area, new Vector2(4f, 0f), Vector2.right, 16f), Is.EqualTo(6f).Within(0.001f));
            Assert.That(BossBeamMath.Length(true, area, Vector2.zero, Vector2.right, 4f), Is.EqualTo(4f).Within(0.001f));
            Assert.That(BossBeamMath.Length(false, default, Vector2.zero, Vector2.right, 16f), Is.EqualTo(16f));
            Assert.That(BossBeamMath.Length(true, area, new Vector2(20f, 0f), Vector2.right, 16f), Is.Zero, "이미 밖이면 0");
            Assert.That(BossBeamMath.Length(true, area, Vector2.zero, Vector2.right, 0f), Is.Zero);
        }
    }
}
