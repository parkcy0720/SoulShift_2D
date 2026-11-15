using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>분신 소환(#361, 제안) 순수 로직: 배치 좌표·돌진 방향·단계·취소.</summary>
    public sealed class BossShadowCloneTests
    {
        private const float Eps = 1e-4f;

        // ---- 배치 ----

        [Test]
        public void TwoClones_SitOnBothSidesOfTheBossFacingDirection()
        {
            var offsets = BossShadowClonePlacement.Offsets(Vector2.right, 2, 2.5f, 90f);

            Assert.That(offsets.Length, Is.EqualTo(2));
            Assert.That(offsets[0].x, Is.EqualTo(0f).Within(Eps));
            Assert.That(offsets[0].y, Is.EqualTo(2.5f).Within(Eps), "+90도 = 왼쪽(위)");
            Assert.That(offsets[1].x, Is.EqualTo(0f).Within(Eps));
            Assert.That(offsets[1].y, Is.EqualTo(-2.5f).Within(Eps), "-90도 = 오른쪽(아래)");
        }

        [Test]
        public void Placement_FollowsTheFacingDirection()
        {
            var positions = BossShadowClonePlacement.Positions(new Vector2(10f, 5f), Vector2.up, 2, 2f, 90f);

            Assert.That(positions[0].x, Is.EqualTo(8f).Within(Eps), "위를 볼 때 +90도 = 왼쪽");
            Assert.That(positions[0].y, Is.EqualTo(5f).Within(Eps));
            Assert.That(positions[1].x, Is.EqualTo(12f).Within(Eps));
        }

        [Test]
        public void SideAngle_IsRespected()
        {
            var offsets = BossShadowClonePlacement.Offsets(Vector2.right, 2, 1f, 45f);

            Assert.That(offsets[0].x, Is.EqualTo(Mathf.Cos(Mathf.PI / 4f)).Within(Eps));
            Assert.That(offsets[0].y, Is.EqualTo(Mathf.Sin(Mathf.PI / 4f)).Within(Eps));
            Assert.That(offsets[1].y, Is.EqualTo(-Mathf.Sin(Mathf.PI / 4f)).Within(Eps));
        }

        [Test]
        public void ThreeClones_SpreadEvenly_AndCountIsClamped()
        {
            var three = BossShadowClonePlacement.Offsets(Vector2.right, 3, 2f, 90f);
            Assert.That(three[1].x, Is.EqualTo(2f).Within(Eps), "가운데는 정면");
            Assert.That(three[1].y, Is.EqualTo(0f).Within(Eps));

            Assert.That(BossShadowClonePlacement.Offsets(Vector2.right, 0, 1f, 90f).Length, Is.EqualTo(1));
            Assert.That(BossShadowClonePlacement.Offsets(Vector2.right, 99, 1f, 90f).Length, Is.EqualTo(BossShadowClonePlacement.MaxCount));
        }

        [Test]
        public void ZeroForward_FallsBackToRight_AndNegativeDistanceIsZero()
        {
            var offsets = BossShadowClonePlacement.Offsets(Vector2.zero, 2, 2f, 90f);
            Assert.That(offsets[0].y, Is.EqualTo(2f).Within(Eps));

            var flat = BossShadowClonePlacement.Offsets(Vector2.right, 2, -3f, 90f);
            Assert.That(flat[0], Is.EqualTo(Vector2.zero));
        }

        // ---- 돌진 방향 ----

        [Test]
        public void DashDirection_PointsFromCloneToTarget_Normalized()
        {
            var dir = BossShadowClonePlacement.DashDirection(new Vector2(0f, 2.5f), new Vector2(3f, 2.5f), Vector2.up);
            Assert.That(dir, Is.EqualTo(Vector2.right));

            var diag = BossShadowClonePlacement.DashDirection(Vector2.zero, new Vector2(3f, 4f), Vector2.up);
            Assert.That(diag.magnitude, Is.EqualTo(1f).Within(Eps));
            Assert.That(diag.x, Is.EqualTo(0.6f).Within(Eps));
        }

        [Test]
        public void DashDirection_SamePosition_UsesFallback()
        {
            Assert.That(BossShadowClonePlacement.DashDirection(Vector2.one, Vector2.one, new Vector2(0f, 5f)), Is.EqualTo(Vector2.up));
            Assert.That(BossShadowClonePlacement.DashDirection(Vector2.one, Vector2.one, Vector2.zero), Is.EqualTo(Vector2.right));
        }

        // ---- 단계 ----

        [Test]
        public void Sequence_StartsIdle_DashesForTheDuration_ThenCompletesOnce()
        {
            var seq = new BossShadowCloneSequence(0.6f);
            int started = 0, completed = 0;
            seq.DashStarted += () => started++;
            seq.Completed += () => completed++;
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Idle));

            seq.Begin();
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Dash));
            Assert.That(started, Is.EqualTo(1));

            seq.Tick(0.5f);
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Dash));
            Assert.That(completed, Is.Zero);

            seq.Tick(0.2f);
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Done));
            Assert.That(completed, Is.EqualTo(1));

            seq.Tick(5f);
            Assert.That(completed, Is.EqualTo(1), "끝난 뒤에는 다시 완료되지 않는다");
        }

        [Test]
        public void Sequence_TickBeforeBegin_DoesNothing()
        {
            var seq = new BossShadowCloneSequence(0.5f);
            int completed = 0;
            seq.Completed += () => completed++;
            seq.Tick(10f);
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Idle));
            Assert.That(completed, Is.Zero);
        }

        [Test]
        public void Sequence_ZeroOrNegativeDelta_DoesNotAdvance()
        {
            var seq = new BossShadowCloneSequence(0.5f);
            seq.Begin();
            seq.Tick(0f);
            seq.Tick(-1f);
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Dash));
        }

        [Test]
        public void Sequence_EndDash_CompletesEarlyOnce_AndIgnoredWhenNotDashing()
        {
            var seq = new BossShadowCloneSequence(1f);
            int completed = 0;
            seq.Completed += () => completed++;

            seq.EndDash();
            Assert.That(completed, Is.Zero, "돌진 중이 아니면 무시");

            seq.Begin();
            seq.EndDash();
            seq.EndDash();
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Done));
            Assert.That(completed, Is.EqualTo(1));
        }

        [Test]
        public void Sequence_Cancel_ResetsWithoutEvents_AndCanRestart()
        {
            var seq = new BossShadowCloneSequence(0.5f);
            int completed = 0;
            seq.Completed += () => completed++;
            seq.Begin();
            seq.Tick(0.2f);

            seq.Cancel();
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Idle));
            seq.Tick(5f);
            Assert.That(completed, Is.Zero, "취소하면 완료 이벤트가 없다");

            seq.Begin();
            seq.Tick(0.4f);
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Dash), "취소 뒤 다시 시작하면 처음 시간부터");
        }

        [Test]
        public void Sequence_Cancel_InsideCompletedHandlerIsSafe()
        {
            var seq = new BossShadowCloneSequence(0.2f);
            seq.Completed += seq.Cancel;
            seq.Begin();
            seq.Tick(1f);
            Assert.That(seq.Step, Is.EqualTo(BossShadowCloneStep.Idle));
        }

        [Test]
        public void ShadowCloneKind_HasExplicitNumber103()
        {
            Assert.That((int)BossPatternKind.ShadowClone, Is.EqualTo(103));
        }
    }
}
