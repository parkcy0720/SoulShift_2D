using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossBodyFitTests
    {
        [TestCase(3.7f, 2.59f)]
        [TestCase(5.7f, 3.99f)]
        [TestCase(0f, 0f)]
        [TestCase(-1f, 0f)]
        public void ColliderSize_Is70PercentOfVisibleBody(float visible, float expected) =>
            Assert.AreEqual(expected, BossBodyFit.ColliderSize(visible), 0.001f);

        [TestCase(2.6f, 2.55f)]
        [TestCase(2.7f, 2.65f)]
        [TestCase(4.0f, 3.55f)]
        public void AttackRange_CoversDiagonalContactPlusMargin(float collider, float expected) =>
            Assert.AreEqual(expected, BossBodyFit.AttackRange(collider), 0.0001f);

        [TestCase(2.6f)]
        [TestCase(2.7f)]
        [TestCase(4.0f)]
        public void AttackRange_IsNeverShorterThanDiagonalContact(float collider)
        {
            var diagonal = (collider * 0.5f + BossBodyFit.PlayerHalfSize) * 1.41421356f;
            Assert.GreaterOrEqual(BossBodyFit.AttackRange(collider), diagonal);
        }

        [Test] public void AttackRange_ZeroForInvalidCollider() => Assert.AreEqual(0f, BossBodyFit.AttackRange(0f));

        // 맵 x -10~10, y 50~70, 충돌체 반폭 2.0(Final).
        private static readonly Rect Area = new Rect(-10f, 50f, 20f, 20f);
        private static readonly Vector2 Half = new Vector2(2f, 2f);

        [TestCase(0f, 60f, true)]    // 한가운데
        [TestCase(8f, 60f, true)]    // 오른쪽 면이 정확히 경계
        [TestCase(8.01f, 60f, false)] // 오른쪽 면이 경계를 넘음
        [TestCase(-8.01f, 60f, false)]
        [TestCase(0f, 68f, true)]    // 윗면이 정확히 경계
        [TestCase(0f, 68.01f, false)] // 윗면이 경계를 넘음(점 하나만 검사하면 놓친다)
        [TestCase(0f, 51.99f, false)]
        [TestCase(8.01f, 68.01f, false)] // 모서리
        public void IsInsideArea_ChecksEveryFaceOfTheCollider(float x, float y, bool expected) =>
            Assert.AreEqual(expected, BossBodyFit.IsInsideArea(Area, new Vector2(x, y), Half));

        [Test]
        public void IsInsideArea_ShallowAngleAlongTopWall_IsCaughtEvenWhenCenterPointIsInside()
        {
            // 방향 (0.995, 0.1)로 윗벽을 따라 돌진: 앞쪽 점은 맵 안이어도 윗면이 경계를 넘는 위치가 있어야 거절된다.
            var center = new Vector2(0f, 67.5f);
            var step = new Vector2(0.995f, 0.1f);
            var frontPoint = center + step * 0.1f + step.normalized * 2f * 0.1f;
            Assert.IsTrue(Area.Contains(frontPoint), "점 하나는 맵 안");
            var next = center + new Vector2(0f, 1.0f); // 몇 걸음 뒤
            Assert.IsFalse(BossBodyFit.IsInsideArea(Area, next, Half), "충돌체 윗면은 경계를 넘는다");
        }

        [Test]
        public void IsInsideArea_ColliderLargerThanArea_IsAlwaysOutside() =>
            Assert.IsFalse(BossBodyFit.IsInsideArea(new Rect(0f, 0f, 3f, 3f), new Vector2(1.5f, 1.5f), Half));
    }
}
