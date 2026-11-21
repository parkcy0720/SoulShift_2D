using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>철쇄 집행관 도약 착지(#554)의 순수 로직: 단계 시간(공중 0.8 → 회복 0.5)·착지 위치 보정·범위 판정.</summary>
    public sealed class BossLeapLandingTests
    {
        private static readonly Rect Area = new Rect(0f, 0f, 20f, 20f);
        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        [Test]
        public void Kind_UsesExplicitNumber205()
        {
            Assert.That((int)BossPatternKind.LeapLanding, Is.EqualTo(205));
        }

        [Test]
        public void Sequence_AirThenLandedThenRecovery_WithApprovedTimes()
        {
            var sequence = new BossLeapLandingSequence(0.8f, 0.5f);
            var log = new List<string>();
            sequence.LeapStarted += () => log.Add("Leap");
            sequence.Landed += () => log.Add("Land");
            sequence.Completed += () => log.Add("Done");

            Assert.That(sequence.TotalSeconds, Is.EqualTo(1.3f).Within(0.0001f));
            sequence.Begin();
            Assert.That(sequence.Step, Is.EqualTo(BossLeapStep.Air));
            sequence.Tick(0.79f);
            Assert.That(log, Is.EqualTo(new[] { "Leap" }), "0.8초 전에는 착지하지 않는다");
            sequence.Tick(0.02f);
            Assert.That(log, Is.EqualTo(new[] { "Leap", "Land" }));
            Assert.That(sequence.Step, Is.EqualTo(BossLeapStep.Recovery));
            sequence.Tick(0.48f);
            Assert.That(log, Is.EqualTo(new[] { "Leap", "Land" }), "회복 0.5초 전에는 끝나지 않는다");
            sequence.Tick(0.03f);
            Assert.That(log, Is.EqualTo(new[] { "Leap", "Land", "Done" }));
            Assert.That(sequence.Step, Is.EqualTo(BossLeapStep.Done));
        }

        [Test]
        public void Sequence_OneBigTick_FiresLandedThenCompletedInOrder_Once()
        {
            var sequence = new BossLeapLandingSequence(0.8f, 0.5f);
            var log = new List<string>();
            sequence.Landed += () => log.Add("Land");
            sequence.Completed += () => log.Add("Done");
            sequence.Begin();
            sequence.Tick(10f);
            sequence.Tick(10f);
            Assert.That(log, Is.EqualTo(new[] { "Land", "Done" }));
        }

        [Test]
        public void Sequence_AirProgress_GoesFromZeroToOne_AndCancelResets()
        {
            var sequence = new BossLeapLandingSequence(0.8f, 0.5f);
            Assert.That(sequence.AirProgress, Is.Zero);
            sequence.Begin();
            sequence.Tick(0.4f);
            Assert.That(sequence.AirProgress, Is.EqualTo(0.5f).Within(0.001f));
            sequence.Tick(0.4f);
            Assert.That(sequence.AirProgress, Is.EqualTo(1f));
            sequence.Cancel();
            Assert.That(sequence.Step, Is.EqualTo(BossLeapStep.Idle));
            sequence.Tick(5f);
            Assert.That(sequence.Step, Is.EqualTo(BossLeapStep.Idle), "취소 뒤에는 시간이 흘러도 아무 일도 없다");
        }

        [Test]
        public void IsInside_RadiusTwo_InsideBoundaryAndOutside()
        {
            Assert.That(BossLeapLandingMath.IsInside(Vector2.zero, 2f, new Vector2(1.9f, 0f)), Is.True);
            Assert.That(BossLeapLandingMath.IsInside(Vector2.zero, 2f, new Vector2(2f, 0f)), Is.True, "경계 포함");
            Assert.That(BossLeapLandingMath.IsInside(Vector2.zero, 2f, new Vector2(2.1f, 0f)), Is.False);
            Assert.That(BossLeapLandingMath.IsInside(Vector2.zero, 0f, Vector2.zero), Is.False);
        }

        [Test]
        public void Resolve_FreeSpotInsideArea_IsUnchanged()
        {
            Assert.That(BossLeapLandingMath.TryResolveLanding(new Vector2(10f, 10f), true, Area, Half, _ => false, out var landing), Is.True);
            Assert.That(landing, Is.EqualTo(new Vector2(10f, 10f)));
        }

        [Test]
        public void Resolve_OutsideArea_IsPulledInsideByBodyExtents()
        {
            BossLeapLandingMath.TryResolveLanding(new Vector2(-5f, 30f), true, Area, Half, _ => false, out var landing);
            Assert.That(landing, Is.EqualTo(new Vector2(0.5f, 19.5f)));
        }

        [Test]
        public void Resolve_NoArea_DoesNotClamp()
        {
            BossLeapLandingMath.TryResolveLanding(new Vector2(-5f, 30f), false, default, Half, _ => false, out var landing);
            Assert.That(landing, Is.EqualTo(new Vector2(-5f, 30f)));
        }

        [Test]
        public void Resolve_InsideBlockingProp_MovesToNearestFreePoint()
        {
            var prop = new Rect(9f, 9f, 2f, 2f); // 중심 (10,10)
            System.Func<Vector2, bool> blocked = p => prop.Overlaps(new Rect(p - Half, Half * 2f));
            Assert.That(BossLeapLandingMath.TryResolveLanding(new Vector2(10f, 10f), true, Area, Half, blocked, out var landing), Is.True);
            Assert.That(blocked(landing), Is.False, "보정된 자리는 막는 소품 밖");
            Assert.That(Vector2.Distance(landing, new Vector2(10f, 10f)), Is.LessThan(3f), "가까운 빈 자리를 고른다");
        }

        [Test]
        public void Resolve_CorrectedSpot_StaysInsideArea()
        {
            // 영역 모서리에서 막혀도 보정 결과는 영역 밖으로 나가지 않는다.
            var prop = new Rect(0f, 0f, 3f, 3f);
            System.Func<Vector2, bool> blocked = p => prop.Overlaps(new Rect(p - Half, Half * 2f));
            Assert.That(BossLeapLandingMath.TryResolveLanding(new Vector2(1f, 1f), true, Area, Half, blocked, out var landing), Is.True);
            Assert.That(landing.x, Is.InRange(0.5f, 19.5f));
            Assert.That(landing.y, Is.InRange(0.5f, 19.5f));
            Assert.That(blocked(landing), Is.False);
        }

        [Test]
        public void Resolve_EverythingBlocked_ReturnsFalse()
        {
            Assert.That(BossLeapLandingMath.TryResolveLanding(new Vector2(10f, 10f), true, Area, Half, _ => true, out _), Is.False);
        }

        [Test]
        public void AirPosition_InterpolatesLinearly_AndClampsProgress()
        {
            var a = new Vector2(0f, 0f);
            var b = new Vector2(10f, 4f);
            Assert.That(BossLeapLandingMath.AirPosition(a, b, 0f), Is.EqualTo(a));
            Assert.That(BossLeapLandingMath.AirPosition(a, b, 0.5f), Is.EqualTo(new Vector2(5f, 2f)));
            Assert.That(BossLeapLandingMath.AirPosition(a, b, 2f), Is.EqualTo(b));
        }
    }
}
