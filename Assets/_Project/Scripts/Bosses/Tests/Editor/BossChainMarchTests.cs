using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>철쇄 진군(제안, 팀 합의 대기)의 순수 로직: 단계 시간·충격 순서·경로 기하·맵 경계 자르기·판정 반경.</summary>
    public sealed class BossChainMarchTests
    {
        private static (BossChainMarchSequence sequence, List<string> log) Create(int count = 5, float interval = 0.25f, float recovery = 0.5f)
        {
            var sequence = new BossChainMarchSequence(count, interval, recovery);
            var log = new List<string>();
            sequence.Impact += i => log.Add("I" + i);
            sequence.Completed += () => log.Add("Done");
            return (sequence, log);
        }

        [Test]
        public void Kind_UsesExplicitNumber204()
        {
            Assert.That((int)BossPatternKind.ChainMarch, Is.EqualTo(204));
        }

        [Test]
        public void Begin_FiresImpactZeroImmediately_ThenInOrderAtIntervals()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            Assert.That(log, Is.EqualTo(new[] { "I0" }));
            Assert.That(sequence.Step, Is.EqualTo(BossMarchStep.Marching));

            sequence.Tick(0.24f);
            Assert.That(log, Is.EqualTo(new[] { "I0" }), "간격 전에는 다음 충격이 없다");
            sequence.Tick(0.02f);
            Assert.That(log, Is.EqualTo(new[] { "I0", "I1" }));
            sequence.Tick(0.25f);
            sequence.Tick(0.25f);
            sequence.Tick(0.25f);
            Assert.That(log, Is.EqualTo(new[] { "I0", "I1", "I2", "I3", "I4" }), "번호 순서대로 한 번씩");
            Assert.That(sequence.Step, Is.EqualTo(BossMarchStep.Recovery), "마지막 충격 뒤에는 간격 대신 후딜");
        }

        [Test]
        public void LongFrame_FiresEveryDueImpactOnce_InOrder_WithoutSkipping()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            sequence.Tick(0.6f);
            Assert.That(log, Is.EqualTo(new[] { "I0", "I1", "I2" }));
            sequence.Tick(10f);
            Assert.That(log, Is.EqualTo(new[] { "I0", "I1", "I2", "I3", "I4", "Done" }), "충격은 중복 없이 5번, 완료는 한 번");
        }

        [Test]
        public void Completion_HappensOnce_AfterRecovery()
        {
            var (sequence, log) = Create(count: 2, interval: 0.2f, recovery: 0.3f);
            sequence.Begin();
            sequence.Tick(0.2f);
            Assert.That(log, Is.EqualTo(new[] { "I0", "I1" }));
            sequence.Tick(0.29f);
            Assert.That(sequence.Step, Is.EqualTo(BossMarchStep.Recovery));
            sequence.Tick(0.02f);
            sequence.Tick(5f);
            Assert.That(log, Is.EqualTo(new[] { "I0", "I1", "Done" }));
            Assert.That(sequence.Step, Is.EqualTo(BossMarchStep.Done));
        }

        [Test]
        public void TotalSeconds_IsIntervalsBetweenImpactsPlusRecovery()
        {
            Assert.That(new BossChainMarchSequence(5, 0.25f, 0.5f).TotalSeconds, Is.EqualTo(1.5f).Within(0.0001f));
            Assert.That(new BossChainMarchSequence(1, 0.25f, 0.5f).TotalSeconds, Is.EqualTo(0.5f).Within(0.0001f));
        }

        [Test]
        public void Cancel_StopsWithoutEvents_AndNoFurtherImpacts()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            sequence.Cancel();
            sequence.Tick(5f);
            Assert.That(log, Is.EqualTo(new[] { "I0" }));
            Assert.That(sequence.Step, Is.EqualTo(BossMarchStep.Idle));
            Assert.That(sequence.ImpactsFired, Is.Zero);
        }

        [Test]
        public void ZeroImpacts_JustRecovers_ThenCompletes()
        {
            var (sequence, log) = Create(count: 0);
            sequence.Begin();
            sequence.Tick(1f);
            Assert.That(log, Is.EqualTo(new[] { "Done" }));
        }

        [Test]
        public void Begin_Again_RestartsFromImpactZero()
        {
            var (sequence, log) = Create();
            sequence.Begin();
            sequence.Tick(0.3f);
            sequence.Begin();
            Assert.That(log, Is.EqualTo(new[] { "I0", "I1", "I0" }));
        }

        [Test]
        public void ImpactCenters_AreOrderedFromNearestToFarthest_AlongTheDirection()
        {
            var centers = BossChainMarchMath.ImpactCenters(Vector2.zero, new Vector2(3f, 0f), 5, 1.5f,
                BossChainMarchMath.Spacing(5, 1.5f, 8f), 8f, false, default);
            Assert.That(centers.Count, Is.EqualTo(5));
            Assert.That(centers[0].x, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(centers[4].x, Is.EqualTo(8f).Within(0.001f), "마지막 충격은 경로 끝");
            for (int i = 1; i < centers.Count; i++)
            {
                Assert.That(centers[i].x, Is.GreaterThan(centers[i - 1].x));
                Assert.That(centers[i].y, Is.EqualTo(0f).Within(0.001f), "일직선");
            }
        }

        [Test]
        public void ImpactCenters_DiagonalDirection_IsNormalized()
        {
            var centers = BossChainMarchMath.ImpactCenters(new Vector2(1f, 1f), new Vector2(10f, 10f), 3, 2f, 2f, 8f, false, default);
            Assert.That(Vector2.Distance(new Vector2(1f, 1f), centers[0]), Is.EqualTo(2f).Within(0.001f));
            Assert.That(Vector2.Distance(new Vector2(1f, 1f), centers[2]), Is.EqualTo(6f).Within(0.001f));
            Assert.That(centers[1].x - 1f, Is.EqualTo(centers[1].y - 1f).Within(0.001f));
        }

        [Test]
        public void ImpactCenters_NeverExceedMaxPathLength()
        {
            var centers = BossChainMarchMath.ImpactCenters(Vector2.zero, Vector2.right, 10, 1f, 2f, 6f, false, default);
            Assert.That(centers.Count, Is.EqualTo(3), "거리 1, 3, 5만 들어간다(7은 상한 6 초과)");
            Assert.That(centers.Max(c => c.x), Is.LessThanOrEqualTo(6f));
        }

        [Test]
        public void ImpactCenters_AreCutAtTheMapBoundary_NothingOutside()
        {
            var area = new Rect(-10f, -10f, 20f, 20f);
            var centers = BossChainMarchMath.ImpactCenters(new Vector2(5f, 0f), Vector2.right, 5, 1.5f, 1.625f, 8f, true, area);
            Assert.That(centers.Count, Is.EqualTo(3), "x = 6.5, 8.125, 9.75까지만(11.375부터 맵 밖)");
            Assert.That(centers.All(area.Contains), Is.True);
        }

        [Test]
        public void ImpactCenters_BossAgainstTheWallFacingOut_HasNoImpacts()
        {
            var area = new Rect(-10f, -10f, 20f, 20f);
            var centers = BossChainMarchMath.ImpactCenters(new Vector2(9.9f, 0f), Vector2.right, 5, 1.5f, 1.625f, 8f, true, area);
            Assert.That(centers, Is.Empty);
        }

        [Test]
        public void Direction_ZeroVector_FallsBackToPlusX()
        {
            Assert.That(BossChainMarchMath.Direction(Vector2.zero), Is.EqualTo(Vector2.right));
            Assert.That(BossChainMarchMath.Direction(new Vector2(0f, -4f)), Is.EqualTo(Vector2.down));
        }

        [Test]
        public void Spacing_DividesTheRouteEvenly()
        {
            Assert.That(BossChainMarchMath.Spacing(5, 1.5f, 8f), Is.EqualTo(1.625f).Within(0.0001f));
            Assert.That(BossChainMarchMath.Spacing(1, 1.5f, 8f), Is.Zero);
        }

        [Test]
        public void IsInside_UsesRadius_BoundaryIncluded_ZeroRadiusMisses()
        {
            Assert.That(BossChainMarchMath.IsInside(Vector2.zero, 1f, new Vector2(1f, 0f)), Is.True);
            Assert.That(BossChainMarchMath.IsInside(Vector2.zero, 1f, new Vector2(1.01f, 0f)), Is.False);
            Assert.That(BossChainMarchMath.IsInside(Vector2.zero, 0f, Vector2.zero), Is.False);
        }

        [Test]
        public void PlayerBesideThePath_IsOutsideEveryImpact()
        {
            var centers = BossChainMarchMath.ImpactCenters(Vector2.zero, Vector2.right, 5, 1.5f, 1.625f, 8f, false, default);
            var beside = new Vector2(4f, 2.1f);
            Assert.That(centers.Any(c => BossChainMarchMath.IsInside(c, 1f, beside)), Is.False, "반경 1.0, 경로 옆 2.1은 안전");
        }
    }
}
