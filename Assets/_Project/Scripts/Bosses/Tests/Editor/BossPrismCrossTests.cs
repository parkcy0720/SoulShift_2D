using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>교차 광선(PrismCross, 제안, 팀 합의 대기)의 순수 로직: 기하(십자 배치·팔 길이·판정 기준)와 단계·회전 각도.</summary>
    public sealed class BossPrismCrossTests
    {
        private const float Width = 0.6f;

        // ---- 기하 ----

        [Test]
        public void BeamAngle_TwoBeamsArePerpendicular()
        {
            Assert.That(BossPrismCrossMath.BeamCount, Is.EqualTo(2));
            float a = BossPrismCrossMath.BeamAngle(20f, 0);
            float b = BossPrismCrossMath.BeamAngle(20f, 1);
            Assert.That(a, Is.EqualTo(20f));
            Assert.That(b - a, Is.EqualTo(90f));
            Assert.That(Vector2.Dot(BossBeamMath.Direction(a), BossBeamMath.Direction(b)), Is.EqualTo(0f).Within(0.0001f), "두 광선은 수직(십자)");
        }

        [Test]
        public void RotatedAngle_FollowsDirectionAndTotal_AndClampsProgress()
        {
            Assert.That(BossPrismCrossMath.RotatedAngle(10f, 45f, 1, 0f), Is.EqualTo(10f));
            Assert.That(BossPrismCrossMath.RotatedAngle(10f, 45f, 1, 0.5f), Is.EqualTo(32.5f).Within(0.0001f));
            Assert.That(BossPrismCrossMath.RotatedAngle(10f, 45f, 1, 1f), Is.EqualTo(55f).Within(0.0001f));
            Assert.That(BossPrismCrossMath.RotatedAngle(10f, 45f, -1, 1f), Is.EqualTo(-35f).Within(0.0001f), "시계 방향은 각도가 줄어든다");
            Assert.That(BossPrismCrossMath.RotatedAngle(10f, 45f, 1, 3f), Is.EqualTo(55f).Within(0.0001f), "진행은 1에서 멈춘다");
            Assert.That(BossPrismCrossMath.RotatedAngle(10f, 45f, 1, -1f), Is.EqualTo(10f), "음수 진행은 0으로 본다");
            Assert.That(BossPrismCrossMath.RotatedAngle(10f, -45f, 1, 1f), Is.EqualTo(10f), "음수 회전량은 0으로 본다");
        }

        [Test]
        public void IsInsideBeam_OnAxisAndBothArms_AreInside_QuadrantDiagonalsAreSafe()
        {
            const float length = 10f;
            Assert.That(BossPrismCrossMath.IsInsideBeam(Vector2.zero, 0f, Width, length, length, new Vector2(5f, 0f)), Is.True, "앞쪽 팔");
            Assert.That(BossPrismCrossMath.IsInsideBeam(Vector2.zero, 0f, Width, length, length, new Vector2(-5f, 0f)), Is.True, "뒤쪽 팔(같은 직선의 반대편)");
            Assert.That(BossPrismCrossMath.IsInsideBeam(Vector2.zero, 90f, Width, length, length, new Vector2(0f, -5f)), Is.True, "두 번째 광선 뒤쪽 팔");
            foreach (var diagonal in new[] { new Vector2(3f, 3f), new Vector2(-3f, 3f), new Vector2(-3f, -3f), new Vector2(3f, -3f) })
            {
                Assert.That(Inside(0f, diagonal), Is.False, diagonal + "는 사분면 안전 칸");
            }
        }

        [Test]
        public void IsInsideBeam_RespectsWidthAndArmLengths()
        {
            Assert.That(BossPrismCrossMath.IsInsideBeam(Vector2.zero, 0f, Width, 10f, 10f, new Vector2(5f, 0.29f)), Is.True, "폭 안");
            Assert.That(BossPrismCrossMath.IsInsideBeam(Vector2.zero, 0f, Width, 10f, 10f, new Vector2(5f, 0.31f)), Is.False, "폭 밖");
            Assert.That(BossPrismCrossMath.IsInsideBeam(Vector2.zero, 0f, Width, 10f, 4f, new Vector2(-4.5f, 0f)), Is.False, "뒤쪽 팔 길이를 넘음");
            Assert.That(BossPrismCrossMath.IsInsideBeam(Vector2.zero, 0f, Width, 10f, 4f, new Vector2(10.5f, 0f)), Is.False, "앞쪽 팔 길이를 넘음");
        }

        [Test]
        public void ArmLengths_AreCutAtThePlayableBoundary_Independently()
        {
            var playable = new Rect(-10f, -4f, 30f, 8f); // x -10~20, y -4~4
            BossPrismCrossMath.ArmLengths(true, playable, Vector2.zero, 0f, 100f, out float forward, out float backward);
            Assert.That(forward, Is.EqualTo(20f).Within(0.001f), "오른쪽 경계까지");
            Assert.That(backward, Is.EqualTo(10f).Within(0.001f), "왼쪽 경계까지");

            BossPrismCrossMath.ArmLengths(true, playable, Vector2.zero, 90f, 100f, out forward, out backward);
            Assert.That(forward, Is.EqualTo(4f).Within(0.001f));
            Assert.That(backward, Is.EqualTo(4f).Within(0.001f));
        }

        [Test]
        public void ArmLengths_WithoutBoundsOrShortLimit_UsesTheLimit()
        {
            BossPrismCrossMath.ArmLengths(false, default, Vector2.zero, 33f, 12f, out float forward, out float backward);
            Assert.That(forward, Is.EqualTo(12f));
            Assert.That(backward, Is.EqualTo(12f));

            BossPrismCrossMath.ArmLengths(true, new Rect(-100f, -100f, 200f, 200f), Vector2.zero, 0f, 5f, out forward, out backward);
            Assert.That(forward, Is.EqualTo(5f));
            Assert.That(backward, Is.EqualTo(5f));
        }

        [Test]
        public void ArmLengths_CenterOutsideArea_IsZeroOnThatSide()
        {
            BossPrismCrossMath.ArmLengths(true, new Rect(0f, 0f, 10f, 10f), new Vector2(20f, 5f), 0f, 50f, out float forward, out float backward);
            Assert.That(forward, Is.Zero, "경계 밖으로 나가는 쪽은 0");
            Assert.That(backward, Is.EqualTo(20f).Within(0.001f), "안쪽으로 들어가는 쪽은 경계까지(시작점이 밖이면 경계를 지나 반대편까지)");
        }

        [Test]
        public void BeamBox_CoversBothArms_AndMatchesInsideTest()
        {
            BossPrismCrossMath.BeamBox(new Vector2(1f, 2f), 0f, Width, 10f, 4f, out var boxCenter, out var boxSize);
            Assert.That(boxCenter.x, Is.EqualTo(4f).Within(0.0001f), "중심 = 시작 + 방향 × (앞 − 뒤)/2");
            Assert.That(boxCenter.y, Is.EqualTo(2f).Within(0.0001f));
            Assert.That(boxSize, Is.EqualTo(new Vector2(14f, Width)));
        }

        // ---- 단계·회전 ----

        private static (BossPrismCrossSequence sequence, List<string> log) Create(float fire = 1.2f, float rotation = 45f)
        {
            var sequence = new BossPrismCrossSequence(fire, rotation);
            var log = new List<string>();
            sequence.StepStarted += step => log.Add(step.ToString());
            sequence.Completed += () => log.Add("completed");
            return (sequence, log);
        }

        private static void Run(BossPrismCrossSequence sequence, float seconds, float step = 0.02f)
        {
            for (float t = 0f; t < seconds - 0.0001f && sequence.Step != BossPrismCrossStep.Done; t += step)
            {
                sequence.Tick(step);
            }
        }

        [Test]
        public void Sequence_TelegraphFixesAngleAndDirection_FireRotatesToTheEnd_CompletesOnce()
        {
            var (sequence, log) = Create();
            Assert.That(sequence.Step, Is.EqualTo(BossPrismCrossStep.Idle));

            sequence.BeginTelegraph(10f, 1);
            Assert.That(sequence.Step, Is.EqualTo(BossPrismCrossStep.Telegraph));
            Assert.That(sequence.StartDegrees, Is.EqualTo(10f));
            Assert.That(sequence.EndDegrees, Is.EqualTo(55f).Within(0.0001f), "끝 각도는 예고 때부터 알 수 있다");

            Run(sequence, 5f);
            Assert.That(sequence.AngleDegrees, Is.EqualTo(10f), "예고 중에는 회전하지 않고 시간도 흐르지 않는다");
            Assert.That(sequence.Step, Is.EqualTo(BossPrismCrossStep.Telegraph));

            sequence.BeginFire();
            Run(sequence, 5f);
            Assert.That(sequence.Step, Is.EqualTo(BossPrismCrossStep.Done));
            Assert.That(sequence.AngleDegrees, Is.EqualTo(55f).Within(0.0001f));
            Assert.That(log, Is.EqualTo(new[] { "Telegraph", "Fire", "Done", "completed" }));

            sequence.Tick(1f);
            Assert.That(log.Count, Is.EqualTo(4), "끝난 뒤에는 이벤트가 다시 나오지 않는다");
        }

        [Test]
        public void Sequence_Clockwise_RotatesDownward_AndNeverExceedsTheTotal()
        {
            var (sequence, _) = Create(1.2f, 45f);
            sequence.BeginTelegraph(0f, -1);
            sequence.BeginFire();
            float min = 0f;
            for (int i = 0; i < 100 && sequence.Step == BossPrismCrossStep.Fire; i++)
            {
                sequence.Tick(0.02f);
                min = Mathf.Min(min, sequence.AngleDegrees);
                Assert.That(sequence.AngleDegrees, Is.GreaterThanOrEqualTo(-45.0001f), "회전 총량 45도를 넘지 않는다");
                Assert.That(sequence.AngleDegrees, Is.LessThanOrEqualTo(0.0001f));
            }

            Assert.That(sequence.AngleDegrees, Is.EqualTo(-45f).Within(0.0001f));
            Assert.That(min, Is.EqualTo(-45f).Within(0.0001f));
        }

        [Test]
        public void Sequence_Rotation_IsLinearInTime()
        {
            var (sequence, _) = Create(1.2f, 45f);
            sequence.BeginTelegraph(0f, 1);
            sequence.BeginFire();
            sequence.Tick(0.6f);
            Assert.That(sequence.Progress, Is.EqualTo(0.5f).Within(0.0001f));
            Assert.That(sequence.AngleDegrees, Is.EqualTo(22.5f).Within(0.001f), "절반 시간에 절반 회전");
        }

        [Test]
        public void Sequence_LargeDelta_CompletesWithoutOvershoot()
        {
            var (sequence, log) = Create(1.2f, 45f);
            sequence.BeginTelegraph(0f, 1);
            sequence.BeginFire();
            sequence.Tick(10f);
            Assert.That(sequence.AngleDegrees, Is.EqualTo(45f).Within(0.0001f));
            Assert.That(log, Is.EqualTo(new[] { "Telegraph", "Fire", "Done", "completed" }));
        }

        [Test]
        public void Sequence_Cancel_ResetsWithoutEvents_AndZeroDeltaDoesNothing()
        {
            var (sequence, log) = Create();
            sequence.BeginTelegraph(0f, 1);
            sequence.BeginFire();
            sequence.Tick(0.3f);
            log.Clear();

            sequence.Cancel();
            Assert.That(sequence.Step, Is.EqualTo(BossPrismCrossStep.Idle));
            sequence.Tick(5f);
            Assert.That(sequence.Step, Is.EqualTo(BossPrismCrossStep.Idle), "취소 뒤에는 시간이 흘러도 시작하지 않는다");
            Assert.That(log, Is.Empty, "취소는 이벤트를 내지 않는다");

            sequence.BeginTelegraph(0f, 1);
            sequence.BeginFire();
            sequence.Tick(0f);
            Assert.That(sequence.Progress, Is.Zero);
        }

        [Test]
        public void Sequence_DirectionZeroIsTreatedAsCounterClockwise()
        {
            var (sequence, _) = Create();
            sequence.BeginTelegraph(0f, 0);
            Assert.That(sequence.Direction, Is.EqualTo(1));
        }

        // ---- 회전 중 안전 칸 ----

        private static bool Inside(float firstAngle, Vector2 point, float length = 10f)
        {
            for (int i = 0; i < BossPrismCrossMath.BeamCount; i++)
            {
                if (BossPrismCrossMath.IsInsideBeam(Vector2.zero, BossPrismCrossMath.BeamAngle(firstAngle, i), Width, length, length, point))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool EverHit(Vector2 point, int direction)
        {
            var (sequence, _) = Create(1.2f, 45f);
            sequence.BeginTelegraph(0f, direction);
            sequence.BeginFire();
            bool hit = Inside(sequence.AngleDegrees, point);
            while (sequence.Step == BossPrismCrossStep.Fire)
            {
                sequence.Tick(0.005f);
                hit |= Inside(sequence.AngleDegrees, point);
            }

            return hit;
        }

        [Test]
        public void SweepSafety_QuadrantSideBehindTheArms_IsNeverHit_FrontSideIsHit()
        {
            // 반시계로 0 → 45도. 첫 광선(0도)은 위쪽(10~45도)을 쓸고 지나간다. 뒤(-30도)는 끝까지 안전하다.
            var behind = BossBeamMath.Direction(-30f) * 5f;
            var inFront = BossBeamMath.Direction(25f) * 5f;
            var farFront = BossBeamMath.Direction(60f) * 5f;
            Assert.That(EverHit(behind, 1), Is.False, "회전 방향 뒤쪽 사분면은 안전 칸");
            Assert.That(EverHit(inFront, 1), Is.True, "회전 방향 앞쪽은 쓸려 맞는다");
            Assert.That(EverHit(farFront, 1), Is.False, "회전 범위(45도) 밖의 사분면 먼 쪽은 안전");
        }

        [Test]
        public void SweepSafety_ClockwiseMirrorsCounterClockwise()
        {
            Assert.That(EverHit(BossBeamMath.Direction(30f) * 5f, -1), Is.False, "시계 방향이면 위쪽(+30도)이 뒤쪽이라 안전");
            Assert.That(EverHit(BossBeamMath.Direction(-25f) * 5f, -1), Is.True);
        }

        [Test]
        public void SweepSafety_QuadrantCenterAtTheStart_IsSafeBeforeAnyRotation()
        {
            Assert.That(Inside(0f, BossBeamMath.Direction(45f) * 5f), Is.False, "시작 때 사분면 한가운데는 안전");
            Assert.That(Inside(0f, BossBeamMath.Direction(135f) * 5f), Is.False);
        }
    }
}
