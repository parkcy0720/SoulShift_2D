using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    public sealed class BossChargeStepMathTests
    {
        private static readonly Rect Area = new Rect(0f, 0f, 20f, 20f);

        [Test]
        public void Velocity_IsDirectionTimesSpeedTimesMultipliers()
        {
            Assert.That(BossChargeStepMath.Velocity(Vector2.right, 2f, 3f, 1f), Is.EqualTo(new Vector2(6f, 0f)));
            Assert.That(BossChargeStepMath.Velocity(Vector2.up, 2f, 3f, 0.5f), Is.EqualTo(new Vector2(0f, 3f)), "둔화 반영");
        }

        [Test]
        public void NextOffset_IsOneStepPlusMargin()
        {
            var offset = BossChargeStepMath.NextOffset(Vector2.right, 2f, 3f, 0.02f);
            Assert.That(offset.x, Is.EqualTo(6f * 0.02f + BossChargeStepMath.Margin).Within(1e-5f));
            Assert.That(offset.y, Is.Zero);
        }

        [Test]
        public void WithoutCollider_ChecksTheCenterPointOnly()
        {
            Assert.That(BossChargeStepMath.IsStepInside(Area, new Vector2(10f, 10f), Vector2.right, 2f, 3f, 0.02f, false, default, default), Is.True);
            Assert.That(BossChargeStepMath.IsStepInside(Area, new Vector2(19.95f, 10f), Vector2.right, 2f, 3f, 0.02f, false, default, default), Is.False,
                "다음 위치(+0.22)가 경계(20) 밖");
        }

        [Test]
        public void WithCollider_ChecksBothAxesOfTheShiftedBounds()
        {
            var extents = new Vector2(1f, 1f);
            // 벽을 비스듬히 따라 갈 때 옆면이 경계를 넘는 경우(PR #253): 중심 y가 경계에 붙어 있으면 위로 넘는다.
            Assert.That(BossChainStepInside(new Vector2(10f, 10f), Vector2.right, extents), Is.True);
            Assert.That(BossChainStepInside(new Vector2(10f, 19.5f), Vector2.right, extents), Is.False, "충돌체 위쪽 면이 경계를 넘는다");
            Assert.That(BossChainStepInside(new Vector2(19f, 10f), Vector2.right, extents), Is.False, "오른쪽 면이 경계를 넘는다");
        }

        private static bool BossChainStepInside(Vector2 center, Vector2 direction, Vector2 extents) =>
            BossChargeStepMath.IsStepInside(Area, center, direction, 2f, 3f, 0.02f, true, center, extents);
    }
}
