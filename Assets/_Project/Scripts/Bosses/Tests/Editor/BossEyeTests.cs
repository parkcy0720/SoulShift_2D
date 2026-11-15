using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossEyeSequenceTests
    {
        private static (BossEyeSequence sequence, List<string> log) Create(int volleys = 2, float charge = 1.2f, float interval = 1f, float linger = 0.5f)
        {
            var sequence = new BossEyeSequence(volleys, charge, interval, linger);
            var log = new List<string>();
            sequence.ChargeStarted += i => log.Add("C" + i);
            sequence.VolleyFired += i => log.Add("F" + i);
            sequence.Completed += () => log.Add("done");
            return (sequence, log);
        }

        private static void Run(BossEyeSequence sequence, float seconds, float step = 0.05f)
        {
            for (float t = 0f; t < seconds - 0.0001f && sequence.Step != BossEyeStep.Done; t += step)
            {
                sequence.Tick(step);
            }
        }

        [Test]
        public void Begin_StartsFirstChargeImmediately()
        {
            var (sequence, log) = Create();
            Assert.That(sequence.Step, Is.EqualTo(BossEyeStep.Idle));

            sequence.Begin();

            Assert.That(sequence.Step, Is.EqualTo(BossEyeStep.Charge));
            Assert.That(log, Is.EqualTo(new[] { "C0" }));
        }

        [Test]
        public void RunsChargeFire_ForTheGivenCount_ThenLingersAndCompletesOnce()
        {
            var (sequence, log) = Create(3);
            sequence.Begin();

            Run(sequence, 20f);

            Assert.That(log, Is.EqualTo(new[] { "C0", "F0", "C1", "F1", "C2", "F2", "done" }));
            Assert.That(sequence.Step, Is.EqualTo(BossEyeStep.Done));
            sequence.Tick(5f);
            Assert.That(log.Count, Is.EqualTo(7), "끝난 뒤에는 아무 일도 일어나지 않는다");
        }

        [Test]
        public void Timing_FirstChargeUsesChargeSeconds_AndLaterOnesUseInterval()
        {
            var (sequence, log) = Create(2, 1.2f, 0.8f, 0.5f);
            sequence.Begin();

            sequence.Tick(1.19f);
            Assert.That(log, Is.EqualTo(new[] { "C0" }), "첫 충전은 1.2초");
            sequence.Tick(0.02f);
            Assert.That(log, Is.EqualTo(new[] { "C0", "F0", "C1" }));
            sequence.Tick(0.78f);
            Assert.That(log.Last(), Is.EqualTo("C1"), "두 번째 충전은 0.8초");
            sequence.Tick(0.04f);
            Assert.That(log.Last(), Is.EqualTo("F1"));
            Assert.That(sequence.Step, Is.EqualTo(BossEyeStep.Linger));
            sequence.Tick(0.51f);
            Assert.That(sequence.Step, Is.EqualTo(BossEyeStep.Done));
            Assert.That(sequence.TotalSeconds, Is.EqualTo(2.5f).Within(0.0001f));
        }

        [Test]
        public void VolleyIndex_IsTheIndexBeingChargedOrJustFired()
        {
            var (sequence, _) = Create(3, 0.5f, 0.5f, 0.5f);
            sequence.Begin();
            Assert.That(sequence.VolleyIndex, Is.Zero);

            sequence.Tick(0.51f);
            Assert.That(sequence.VolleyIndex, Is.EqualTo(1));
            sequence.Tick(0.5f);
            Assert.That(sequence.VolleyIndex, Is.EqualTo(2));
        }

        [Test]
        public void LargeDelta_CarriesOverThroughEverything()
        {
            var (sequence, log) = Create(2, 0.2f, 0.2f, 0.2f);
            sequence.Begin();

            sequence.Tick(50f);

            Assert.That(log, Is.EqualTo(new[] { "C0", "F0", "C1", "F1", "done" }));
        }

        [Test]
        public void ZeroLinger_CompletesOnTheNextTick()
        {
            var (sequence, log) = Create(1, 0.2f, 0.2f, 0f);
            sequence.Begin();

            sequence.Tick(0.3f);

            Assert.That(log, Is.EqualTo(new[] { "C0", "F0", "done" }));
        }

        [Test]
        public void Cancel_ResetsWithoutEvents()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            Run(sequence, 1.5f);
            int before = log.Count;

            sequence.Cancel();
            sequence.Tick(10f);

            Assert.That(sequence.Step, Is.EqualTo(BossEyeStep.Idle));
            Assert.That(log.Count, Is.EqualTo(before));
        }

        [Test]
        public void CancelInsideFireHandler_StopsFurtherEvents()
        {
            var sequence = new BossEyeSequence(3, 0.2f, 0.2f, 0.2f);
            int fired = 0;
            bool completed = false;
            sequence.VolleyFired += _ =>
            {
                fired++;
                sequence.Cancel();
            };
            sequence.Completed += () => completed = true;
            sequence.Begin();

            sequence.Tick(10f);

            Assert.That(fired, Is.EqualTo(1));
            Assert.That(completed, Is.False);
            Assert.That(sequence.Step, Is.EqualTo(BossEyeStep.Idle));
        }

        [Test]
        public void VolleyCount_IsClamped()
        {
            Assert.That(new BossEyeSequence(0, 1f, 1f, 0f).VolleyCount, Is.EqualTo(BossEyeSequence.MinVolleys));
            Assert.That(new BossEyeSequence(99, 1f, 1f, 0f).VolleyCount, Is.EqualTo(BossEyeSequence.MaxVolleys));
        }
    }

    public sealed class BossEyePlacementTests
    {
        private static readonly Rect Area = new Rect(-20f, -20f, 40f, 40f);

        private static List<Vector2> Pick(int count, int seed, Vector2? player = null, Vector2? boss = null, bool bounded = true,
            float minRadius = 4f, float maxRadius = 8f, float spacing = 3f, float clearance = 3f, float margin = 1f)
        {
            return BossEyePlacement.Pick(bounded, Area, player ?? Vector2.zero, boss ?? new Vector2(15f, 15f), count,
                minRadius, maxRadius, spacing, clearance, margin, new System.Random(seed));
        }

        [Test]
        public void ReturnsAtMostTheRequestedCount_AndNothingForZeroOrNegative()
        {
            Assert.That(Pick(3, 1).Count, Is.LessThanOrEqualTo(3));
            Assert.That(Pick(0, 1), Is.Empty);
            Assert.That(Pick(-2, 1), Is.Empty);
            Assert.That(BossEyePlacement.Pick(true, Area, Vector2.zero, Vector2.zero, 3, 4f, 8f, 3f, 3f, 1f, null), Is.Empty);
        }

        [Test]
        public void EveryPoint_KeepsAllConstraints_AcrossManySeeds()
        {
            var player = new Vector2(2f, -3f);
            var boss = new Vector2(8f, 6f);
            for (int seed = 1; seed <= 200; seed++)
            {
                var points = Pick(4, seed, player, boss);
                for (int i = 0; i < points.Count; i++)
                {
                    var distance = Vector2.Distance(points[i], player);
                    Assert.That(distance, Is.InRange(4f - 0.001f, 8f + 0.001f), "플레이어 둘레 거리, seed " + seed);
                    Assert.That(Area.xMin + 1f <= points[i].x && points[i].x <= Area.xMax - 1f
                                && Area.yMin + 1f <= points[i].y && points[i].y <= Area.yMax - 1f, Is.True, "맵 안, seed " + seed);
                    Assert.That(Vector2.Distance(points[i], boss), Is.GreaterThanOrEqualTo(3f), "보스에서 떨어짐, seed " + seed);
                    for (int j = i + 1; j < points.Count; j++)
                    {
                        Assert.That(Vector2.Distance(points[i], points[j]), Is.GreaterThanOrEqualTo(3f), "눈알 간격, seed " + seed);
                    }
                }
            }
        }

        [Test]
        public void SameSeed_GivesSamePositions()
        {
            Assert.That(Pick(3, 42), Is.EqualTo(Pick(3, 42)));
        }

        [Test]
        public void PlayerInACorner_NeverPlacesOutsideTheMap()
        {
            var corner = new Vector2(Area.xMax - 1f, Area.yMax - 1f);
            for (int seed = 1; seed <= 100; seed++)
            {
                foreach (var point in Pick(4, seed, corner, Vector2.zero))
                {
                    Assert.That(Area.Contains(point), Is.True, "seed " + seed);
                }
            }
        }

        [Test]
        public void ImpossibleConstraints_ReturnFewerInsteadOfBreakingTheRules()
        {
            // 간격 50은 40×40 맵에서 두 개가 들어갈 수 없다.
            var points = Pick(5, 7, Vector2.zero, new Vector2(15f, 15f), true, 4f, 8f, 50f);

            Assert.That(points.Count, Is.LessThanOrEqualTo(1));
        }

        [Test]
        public void Unbounded_AllowsAnyPositionAroundThePlayer()
        {
            var points = BossEyePlacement.Pick(false, default, new Vector2(500f, 500f), new Vector2(0f, 0f), 3, 4f, 8f, 3f, 3f, 1f, new System.Random(5));

            Assert.That(points.Count, Is.EqualTo(3));
            Assert.That(points.All(p => Vector2.Distance(p, new Vector2(500f, 500f)) <= 8.001f), Is.True);
        }

        [Test]
        public void SwappedRadii_AreHandled()
        {
            var points = Pick(2, 3, minRadius: 8f, maxRadius: 4f);

            Assert.That(points.All(p => Vector2.Distance(p, Vector2.zero) is >= 3.999f and <= 8.001f), Is.True);
        }
    }
}
