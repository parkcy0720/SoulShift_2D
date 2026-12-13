using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>영혼 흡수(#359) 구역 판정·끌림 방향·목표 지점 순수 계산.</summary>
    public sealed class BossSoulAbsorbZoneTests
    {
        private static readonly Vector2 Center = new Vector2(2f, 1f);

        [Test]
        public void Contains_InsideAndOnBoundary_True_Outside_False()
        {
            Assert.That(BossSoulAbsorbZone.Contains(Center, Center + new Vector2(3f, 0f), 6f), Is.True);
            Assert.That(BossSoulAbsorbZone.Contains(Center, Center + new Vector2(6f, 0f), 6f), Is.True, "경계는 안");
            Assert.That(BossSoulAbsorbZone.Contains(Center, Center + new Vector2(6.01f, 0f), 6f), Is.False);
            Assert.That(BossSoulAbsorbZone.Contains(Center, Center + new Vector2(4.3f, 4.3f), 6f), Is.False, "대각선 거리로 판정");
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Contains_InvalidRadius_False(float radius)
        {
            Assert.That(BossSoulAbsorbZone.Contains(Center, Center, radius), Is.False);
        }

        [Test]
        public void Contains_NonFinitePoint_False()
        {
            Assert.That(BossSoulAbsorbZone.Contains(Center, new Vector2(float.NaN, 0f), 6f), Is.False);
            Assert.That(BossSoulAbsorbZone.Contains(new Vector2(float.PositiveInfinity, 0f), Center, 6f), Is.False);
        }

        [Test]
        public void ShouldPull_InZoneAndBeyondStopDistance_True()
        {
            Assert.That(BossSoulAbsorbZone.ShouldPull(Center, Center + new Vector2(3f, 0f), 6f, 1.2f), Is.True);
        }

        [Test]
        public void ShouldPull_WithinStopDistanceOrOutsideZone_False()
        {
            Assert.That(BossSoulAbsorbZone.ShouldPull(Center, Center + new Vector2(1.2f, 0f), 6f, 1.2f), Is.False, "정지 거리 이내");
            Assert.That(BossSoulAbsorbZone.ShouldPull(Center, Center, 6f, 1.2f), Is.False, "같은 위치");
            Assert.That(BossSoulAbsorbZone.ShouldPull(Center, Center + new Vector2(7f, 0f), 6f, 1.2f), Is.False, "구역 밖");
        }

        [Test]
        public void ShouldPull_NegativeStopDistance_TreatedAsZero()
        {
            Assert.That(BossSoulAbsorbZone.ShouldPull(Center, Center + new Vector2(0.5f, 0f), 6f, -3f), Is.True);
        }

        [Test]
        public void PullDirection_PointsFromPlayerTowardCenter()
        {
            var direction = BossSoulAbsorbZone.PullDirection(Center, Center + new Vector2(0f, 4f));
            Assert.That(direction.x, Is.EqualTo(0f).Within(0.0001f));
            Assert.That(direction.y, Is.EqualTo(-1f).Within(0.0001f));
            Assert.That(BossSoulAbsorbZone.PullDirection(Center, Center), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void PullTarget_IsStopDistanceFromCenterOnThePlayersSide()
        {
            var target = BossSoulAbsorbZone.PullTarget(Center, Center + new Vector2(4f, 0f), 1.2f);
            Assert.That(target.x, Is.EqualTo(Center.x + 1.2f).Within(0.0001f));
            Assert.That(target.y, Is.EqualTo(Center.y).Within(0.0001f));
            Assert.That(BossSoulAbsorbZone.PullTarget(Center, Center, 1.2f), Is.EqualTo(Center), "같은 위치면 중심");
        }
    }
}
