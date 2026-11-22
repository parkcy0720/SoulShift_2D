using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>막힘 감지 + 접선 조향(#582)의 순수 규칙. 물리 없이 dt·속도·이동량만 넣어 확인한다.</summary>
    public sealed class BossBlockedSteeringTests
    {
        private const float Dt = 0.02f;
        private static readonly Vector2 Right = new Vector2(3f, 0f);

        private static BossBlockedSteering Make() => new BossBlockedSteering(0.25f, 0.3f, 0.5f, 2f);

        [Test]
        public void MovingFreely_NeverCountsAsBlocked()
        {
            var steering = Make();
            for (var i = 0; i < 200; i++)
            {
                Assert.That(steering.TickSteer(Dt, Right, Right, Vector2.right, true, true, out _), Is.False);
            }

            Assert.That(steering.BlockedTime, Is.Zero);
        }

        [Test]
        public void NoIntendedMovement_DoesNotAccumulateBlockedTime()
        {
            var steering = Make();
            for (var i = 0; i < 200; i++) steering.TickDetect(Dt, Vector2.zero, Vector2.zero);
            Assert.That(steering.BlockedTime, Is.Zero, "멈추라는 의도이면 막힌 것이 아니다(정지 중 시간 누적 금지)");
        }

        [Test]
        public void Blocked_StartsSlidingAfterBlockedSeconds_NotBefore()
        {
            var steering = Make();
            var slid = false;
            var time = 0f;
            while (!slid && time < 2f)
            {
                time += Dt;
                slid = steering.TickSteer(Dt, Right, Vector2.zero, Vector2.right, true, true, out _);
            }

            Assert.That(slid, Is.True);
            Assert.That(time, Is.InRange(0.25f - 1e-4f, 0.25f + Dt + 1e-4f), "정지 시간 상한은 blockedSeconds");
        }

        [Test]
        public void Slide_IsTangentToIntendedDirection_AndKeepsSpeed()
        {
            var steering = Make();
            Vector2 slide = default;
            for (var i = 0; i < 20; i++) steering.TickSteer(Dt, Right, Vector2.zero, Vector2.right, true, true, out slide);
            Assert.That(Vector2.Dot(slide.normalized, Right.normalized), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(slide.magnitude, Is.EqualTo(Right.magnitude).Within(1e-4f));
        }

        [Test]
        public void PickTangent_PrefersSideCloserToTarget()
        {
            // 의도 방향 +x. 목표가 위(+y)이면 왼쪽(+y), 아래이면 오른쪽(-y).
            var up = BossBlockedSteering.PickTangent(Vector2.right, new Vector2(1f, 3f), true, true, 0, out var sideUp);
            var down = BossBlockedSteering.PickTangent(Vector2.right, new Vector2(1f, -3f), true, true, 0, out var sideDown);
            Assert.That(up.y, Is.GreaterThan(0.9f));
            Assert.That(down.y, Is.LessThan(-0.9f));
            Assert.That(sideUp, Is.EqualTo(1));
            Assert.That(sideDown, Is.EqualTo(-1));
        }

        [Test]
        public void PickTangent_UsesFreeSide_WhenOnlyOneIsOpen()
        {
            var dir = BossBlockedSteering.PickTangent(Vector2.right, new Vector2(1f, 3f), false, true, 0, out _);
            Assert.That(dir.y, Is.LessThan(-0.9f), "목표 쪽(위)이 막혀 있으면 열린 아래로");
        }

        [Test]
        public void PickTangent_HeadOn_KeepsPreviousSide_NoFlipFlop()
        {
            var first = BossBlockedSteering.PickTangent(Vector2.right, Vector2.right * 5f, true, true, 0, out var side1);
            var again = BossBlockedSteering.PickTangent(Vector2.right, Vector2.right * 5f, true, true, side1, out var side2);
            Assert.That(side2, Is.EqualTo(side1));
            Assert.That(again, Is.EqualTo(first));
            BossBlockedSteering.PickTangent(Vector2.right, new Vector2(5f, -0.2f), true, true, 1, out var nearly);
            Assert.That(nearly, Is.EqualTo(1), "거의 정면이면 앞서 쓰던 쪽 유지");
        }

        [Test]
        public void Slide_HoldsDirection_ForSlideSeconds_ThenReturnsToNormal()
        {
            var steering = Make();
            Vector2 first = default;
            var guard = 0;
            while (!steering.TickSteer(Dt, Right, Vector2.zero, new Vector2(1f, 3f), true, true, out first) && guard++ < 100) { }

            // 미끄러지는 동안 목표가 반대로 바뀌어도 방향을 유지한다.
            var steps = 0;
            var current = first;
            while (steering.TickSteer(Dt, Right, first, new Vector2(1f, -3f), true, true, out current) && steps < 100)
            {
                Assert.That(current, Is.EqualTo(first), "미끄러지는 중 방향 유지");
                steps++;
            }

            Assert.That(steps * Dt, Is.InRange(0.5f - 3 * Dt, 0.5f + Dt), "slideSeconds 만큼 유지");
            Assert.That(steering.IsSliding, Is.False);
        }

        [Test]
        public void Slide_Continues_WhileForwardStillBlocked_UpToMax()
        {
            var steering = Make();
            var guard = 0;
            while (!steering.TickSteer(Dt, Right, Vector2.zero, Vector2.right, true, true, false, out _) && guard++ < 100) { }
            var time = 0f;
            while (steering.TickSteer(Dt, Right, Vector2.zero, Vector2.right, true, true, false, out _) && time < 10f) time += Dt;
            Assert.That(time, Is.InRange(BossBlockedSteering.MaxSlideSeconds - 0.1f, BossBlockedSteering.MaxSlideSeconds + 0.1f), "앞이 계속 막혀 있어도 최대 시간에서 끝난다");

            guard = 0;
            while (!steering.TickSteer(Dt, Right, Vector2.zero, Vector2.right, true, true, false, out _) && guard++ < 100) { }
            time = 0f;
            var opened = false;
            while (steering.TickSteer(Dt, Right, Vector2.zero, Vector2.right, true, true, opened, out _) && time < 10f)
            {
                time += Dt;
                opened = time > 1f;
            }

            Assert.That(time, Is.InRange(1f - Dt, 1f + 3 * Dt), "최소 시간 뒤 앞이 열리면 바로 끝난다");
        }

        [Test]
        public void SlideTime_IsNotCountedAsBlockedTime()
        {
            var steering = Make();
            var guard = 0;
            while (!steering.TickSteer(Dt, Right, Vector2.zero, Vector2.right, true, true, out _) && guard++ < 100) { }
            while (steering.TickSteer(Dt, Right, Vector2.zero, Vector2.right, true, true, out _)) { }
            Assert.That(steering.BlockedTime, Is.Zero, "미끄러짐이 끝나면 막힘을 처음부터 센다");
        }

        [Test]
        public void Reset_ClearsEverything()
        {
            var steering = Make();
            for (var i = 0; i < 20; i++) steering.TickSteer(Dt, Right, Vector2.zero, Vector2.right, true, true, out _);
            Assert.That(steering.IsSliding, Is.True);
            steering.Reset();
            Assert.That(steering.IsSliding, Is.False);
            Assert.That(steering.BlockedTime, Is.Zero);
            Assert.That(steering.TickSteer(Dt, Right, Right, Vector2.right, true, true, out _), Is.False);
        }

        [Test]
        public void SlowButProgressing_IsNotBlocked()
        {
            var steering = Make();
            // 의도 3, 실제 1.2(40%) → progressRatio 0.3 이상이므로 막힌 것이 아니다.
            for (var i = 0; i < 200; i++) Assert.That(steering.TickDetect(Dt, Right, new Vector2(1.2f, 0f)), Is.False);
        }

        [Test]
        public void Detect_ProgressOnlyAlongIntendedDirectionCounts()
        {
            var steering = Make();
            // 옆으로만 움직이면(막힌 채 미끄러짐) 의도 방향 진행은 0이므로 막힘.
            var blocked = false;
            for (var i = 0; i < 20; i++) blocked = steering.TickDetect(Dt, Right, new Vector2(0f, 3f));
            Assert.That(blocked, Is.True);
        }
    }
}
