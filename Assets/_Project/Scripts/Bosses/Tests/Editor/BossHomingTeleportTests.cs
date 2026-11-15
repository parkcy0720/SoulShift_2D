using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossHomingMathTests
    {
        [Test]
        public void Steer_TurnsNoFasterThanTurnSpeed()
        {
            var next = BossHomingMath.Steer(Vector2.right, Vector2.left, 60f, 0.5f);

            Assert.That(next.magnitude, Is.EqualTo(1f).Within(0.0001f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, BossBeamMath.AngleDegrees(next))), Is.EqualTo(30f).Within(0.01f), "0.5초 × 60도/초");
        }

        [Test]
        public void Steer_DoesNotOvershootTheTarget()
        {
            var next = BossHomingMath.Steer(Vector2.right, Vector2.up, 360f, 1f);

            Assert.That(Vector2.Distance(next, Vector2.up), Is.LessThan(0.001f));
        }

        [Test]
        public void Steer_ZeroTurnSpeedOrZeroDelta_KeepsDirection()
        {
            Assert.That(Vector2.Distance(BossHomingMath.Steer(Vector2.right, Vector2.up, 0f, 1f), Vector2.right), Is.LessThan(0.001f));
            Assert.That(Vector2.Distance(BossHomingMath.Steer(Vector2.right, Vector2.up, 60f, 0f), Vector2.right), Is.LessThan(0.001f));
            Assert.That(Vector2.Distance(BossHomingMath.Steer(Vector2.right, Vector2.up, -60f, 1f), Vector2.right), Is.LessThan(0.001f), "음수 속도는 0으로 본다");
        }

        [Test]
        public void Steer_OnTheTarget_KeepsDirection_AndHandlesZeroCurrent()
        {
            Assert.That(Vector2.Distance(BossHomingMath.Steer(Vector2.up, Vector2.zero, 60f, 1f), Vector2.up), Is.LessThan(0.001f));
            Assert.That(Vector2.Distance(BossHomingMath.Steer(Vector2.zero, new Vector2(0f, 3f), 60f, 1f), Vector2.up), Is.LessThan(0.001f));
            Assert.That(BossHomingMath.Steer(Vector2.zero, Vector2.zero, 60f, 1f), Is.EqualTo(Vector2.right));
        }

        [Test]
        public void Steer_TakesTheShortWay()
        {
            var next = BossHomingMath.Steer(BossBeamMath.Direction(170f), BossBeamMath.Direction(-170f), 10f, 1f);

            Assert.That(Mathf.Abs(Mathf.DeltaAngle(180f, BossBeamMath.AngleDegrees(next))), Is.LessThan(0.01f), "170 → 180 (짧은 쪽 +10도)");
        }

        [Test]
        public void FanAngles_AreEvenlySpreadAroundTheCenter()
        {
            var angles = BossHomingMath.FanAngles(4, 90f, 10f);

            Assert.That(angles.Count, Is.EqualTo(4));
            Assert.That(angles[0], Is.EqualTo(-35f).Within(0.001f));
            Assert.That(angles[3], Is.EqualTo(55f).Within(0.001f));
            Assert.That(angles[1] - angles[0], Is.EqualTo(30f).Within(0.001f));
            Assert.That(angles.Average(), Is.EqualTo(10f).Within(0.001f));
        }

        [Test]
        public void FanAngles_OneShotIsTheCenter_AndNonPositiveCountIsEmpty()
        {
            Assert.That(BossHomingMath.FanAngles(1, 90f, 33f), Is.EqualTo(new List<float> { 33f }));
            Assert.That(BossHomingMath.FanAngles(0, 90f, 0f), Is.Empty);
            Assert.That(BossHomingMath.FanAngles(-3, 90f, 0f), Is.Empty);
            Assert.That(BossHomingMath.FanAngles(3, -10f, 5f), Is.EqualTo(new List<float> { 5f, 5f, 5f }), "음수 각도는 0으로 본다");
        }
    }

    public sealed class BossTeleportSequenceTests
    {
        private static (BossTeleportSequence sequence, List<string> log) Create(float vanish = 0.4f, float hidden = 0.6f, float warn = 0.6f, float recover = 0.3f)
        {
            var sequence = new BossTeleportSequence(vanish, hidden, warn, recover);
            var log = new List<string>();
            sequence.StepStarted += step => log.Add(step.ToString());
            sequence.Struck += () => log.Add("strike");
            sequence.Completed += () => log.Add("completed");
            return (sequence, log);
        }

        private static void Run(BossTeleportSequence sequence, float seconds, float step = 0.05f)
        {
            for (float t = 0f; t < seconds - 0.0001f && sequence.Step != BossTeleportStep.Done; t += step)
            {
                sequence.Tick(step);
            }
        }

        [Test]
        public void RunsVanishHiddenWarnStrikeRecoverDone_InOrder_WithOneStrike()
        {
            var (sequence, log) = Create();
            Assert.That(sequence.Step, Is.EqualTo(BossTeleportStep.Idle));
            sequence.Begin();

            Run(sequence, 10f);

            Assert.That(log, Is.EqualTo(new[] { "Vanish", "Hidden", "Warn", "strike", "Recover", "Done", "completed" }));
            Assert.That(sequence.TotalSeconds, Is.EqualTo(1.9f).Within(0.0001f));
            sequence.Tick(5f);
            Assert.That(log.Count, Is.EqualTo(7), "끝난 뒤에는 아무 일도 일어나지 않는다");
        }

        [Test]
        public void StrikeComesOnlyAfterTheWarnTime()
        {
            var (sequence, log) = Create(0.2f, 0.2f, 0.5f, 0.2f);
            sequence.Begin();

            sequence.Tick(0.41f);
            Assert.That(sequence.Step, Is.EqualTo(BossTeleportStep.Warn));
            sequence.Tick(0.45f);
            Assert.That(log, Does.Not.Contain("strike"), "경고 시간 안에는 타격하지 않는다");
            sequence.Tick(0.1f);
            Assert.That(log, Does.Contain("strike"));
            Assert.That(sequence.Step, Is.EqualTo(BossTeleportStep.Recover));
        }

        [Test]
        public void LargeDelta_CarriesOverThroughEverything()
        {
            var (sequence, log) = Create(0.1f, 0.1f, 0.1f, 0.1f);
            sequence.Begin();

            sequence.Tick(50f);

            Assert.That(log, Is.EqualTo(new[] { "Vanish", "Hidden", "Warn", "strike", "Recover", "Done", "completed" }));
        }

        [Test]
        public void ZeroVanishHiddenRecover_StillRunsEveryStep()
        {
            var (sequence, log) = Create(0f, 0f, 0.1f, 0f);
            sequence.Begin();

            sequence.Tick(0.2f);

            Assert.That(log, Is.EqualTo(new[] { "Vanish", "Hidden", "Warn", "strike", "Recover", "Done", "completed" }));
        }

        [Test]
        public void Cancel_ResetsWithoutEvents_AndNothingHappensAfter()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            Run(sequence, 1.1f);
            Assert.That(sequence.Step, Is.EqualTo(BossTeleportStep.Warn));
            int before = log.Count;

            sequence.Cancel();
            sequence.Tick(10f);

            Assert.That(sequence.Step, Is.EqualTo(BossTeleportStep.Idle));
            Assert.That(log.Count, Is.EqualTo(before), "취소 뒤에는 타격도 완료도 없다");
        }

        [Test]
        public void CancelInsideStrikeHandler_StopsRecoverAndCompletion()
        {
            var sequence = new BossTeleportSequence(0.1f, 0.1f, 0.1f, 0.1f);
            bool completed = false;
            int strikes = 0;
            sequence.Struck += () =>
            {
                strikes++;
                sequence.Cancel();
            };
            sequence.Completed += () => completed = true;
            sequence.Begin();

            sequence.Tick(10f);

            Assert.That(strikes, Is.EqualTo(1));
            Assert.That(completed, Is.False);
            Assert.That(sequence.Step, Is.EqualTo(BossTeleportStep.Idle));
        }

        [Test]
        public void CancelInsideHiddenStart_StopsFurtherSteps()
        {
            var sequence = new BossTeleportSequence(0.1f, 0.1f, 0.1f, 0.1f);
            var steps = new List<BossTeleportStep>();
            sequence.StepStarted += step =>
            {
                steps.Add(step);
                if (step == BossTeleportStep.Hidden)
                {
                    sequence.Cancel();
                }
            };
            sequence.Begin();

            sequence.Tick(10f);

            Assert.That(steps, Is.EqualTo(new[] { BossTeleportStep.Vanish, BossTeleportStep.Hidden }));
            Assert.That(sequence.Step, Is.EqualTo(BossTeleportStep.Idle));
        }
    }

    public sealed class BossTeleportMathTests
    {
        private static readonly Rect Area = new Rect(-20f, -20f, 40f, 40f);
        private static readonly Vector2 Extents = new Vector2(1.9f, 1.4f);

        [Test]
        public void Destination_IsAroundThePlayer_AndTheWholeBodyIsInsideTheMap_AcrossSeeds()
        {
            var player = new Vector2(5f, -4f);
            for (int seed = 1; seed <= 300; seed++)
            {
                bool found = BossTeleportMath.TryPickDestination(true, Area, player, 2.5f, 5f, Extents, null, new System.Random(seed), out var point);

                Assert.That(found, Is.True, "seed " + seed);
                Assert.That(Vector2.Distance(point, player), Is.InRange(2.499f, 5.001f), "seed " + seed);
                Assert.That(BossBodyFit.IsInsideArea(Area, point, Extents), Is.True, "몸체가 맵 안, seed " + seed);
            }
        }

        [Test]
        public void PlayerInACorner_NeverPlacesTheBodyOutsideTheMap()
        {
            var corner = new Vector2(Area.xMax - 0.5f, Area.yMax - 0.5f);
            int found = 0;
            for (int seed = 1; seed <= 300; seed++)
            {
                if (BossTeleportMath.TryPickDestination(true, Area, corner, 2.5f, 5f, Extents, null, new System.Random(seed), out var point))
                {
                    found++;
                    Assert.That(BossBodyFit.IsInsideArea(Area, point, Extents), Is.True, "seed " + seed);
                }
            }

            Assert.That(found, Is.GreaterThan(0), "모서리에서도 안쪽 후보는 찾는다");
        }

        [Test]
        public void BlockedPositions_AreNeverReturned()
        {
            // 오른쪽 절반(x > 0)은 장애물이다.
            for (int seed = 1; seed <= 200; seed++)
            {
                bool found = BossTeleportMath.TryPickDestination(true, Area, Vector2.zero, 2.5f, 5f, Extents, p => p.x > 0f, new System.Random(seed), out var point);
                if (found)
                {
                    Assert.That(point.x, Is.LessThanOrEqualTo(0f), "장애물 안에는 놓지 않는다, seed " + seed);
                }
            }
        }

        [Test]
        public void EverythingBlocked_ReturnsFalse_SoTheBossStaysPut()
        {
            Assert.That(BossTeleportMath.TryPickDestination(true, Area, Vector2.zero, 2.5f, 5f, Extents, _ => true, new System.Random(1), out _), Is.False);
        }

        [Test]
        public void MapTooSmallForTheBody_ReturnsFalse()
        {
            var tiny = new Rect(-2f, -2f, 4f, 4f);

            Assert.That(BossTeleportMath.TryPickDestination(true, tiny, Vector2.zero, 2.5f, 5f, Extents, null, new System.Random(1), out _), Is.False);
        }

        [Test]
        public void Unbounded_AllowsAnyPositionAroundThePlayer()
        {
            bool found = BossTeleportMath.TryPickDestination(false, default, new Vector2(500f, 500f), 2.5f, 5f, Extents, null, new System.Random(3), out var point);

            Assert.That(found, Is.True);
            Assert.That(Vector2.Distance(point, new Vector2(500f, 500f)), Is.InRange(2.499f, 5.001f));
        }

        [Test]
        public void NullRandom_ReturnsFalse_AndSwappedDistancesAreHandled()
        {
            Assert.That(BossTeleportMath.TryPickDestination(true, Area, Vector2.zero, 2.5f, 5f, Extents, null, null, out _), Is.False);
            Assert.That(BossTeleportMath.TryPickDestination(true, Area, Vector2.zero, 5f, 2.5f, Extents, null, new System.Random(1), out var point), Is.True);
            Assert.That(Vector2.Distance(point, Vector2.zero), Is.InRange(2.499f, 5.001f));
        }

        [Test]
        public void SameSeed_GivesTheSamePosition()
        {
            BossTeleportMath.TryPickDestination(true, Area, Vector2.zero, 2.5f, 5f, Extents, null, new System.Random(9), out var a);
            BossTeleportMath.TryPickDestination(true, Area, Vector2.zero, 2.5f, 5f, Extents, null, new System.Random(9), out var b);

            Assert.That(a, Is.EqualTo(b));
        }
    }
}
