using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>영혼 사냥꾼 이동 입력 반전(#555, AD-Q25) 시험값과 재사용·범위 정책.</summary>
    public sealed class BossInputReversalPolicyTests
    {
        [Test]
        public void ApprovedTestValues_AreRadius2_Telegraph1s_Reuse10s_Reverse3s()
        {
            Assert.That(BossInputReversalPolicy.DefaultRadius, Is.EqualTo(2f));
            Assert.That(BossInputReversalPolicy.DefaultTelegraphSeconds, Is.EqualTo(1f));
            Assert.That(BossInputReversalPolicy.DefaultMinReuseSeconds, Is.EqualTo(10f));
            Assert.That(BossInputReversalPolicy.DefaultReverseSeconds, Is.EqualTo(3f));
        }

        [Test]
        public void Reuse_FirstUseIsAlwaysReady()
        {
            Assert.That(BossInputReversalPolicy.IsReuseReady(float.NegativeInfinity, 0f, 10f), Is.True);
            Assert.That(BossInputReversalPolicy.IsReuseReady(float.NaN, 0f, 10f), Is.True);
        }

        [Test]
        public void Reuse_BlockedUntilTenSecondsPass_BoundaryInclusive()
        {
            Assert.That(BossInputReversalPolicy.IsReuseReady(5f, 5f, 10f), Is.False, "발동 직후");
            Assert.That(BossInputReversalPolicy.IsReuseReady(5f, 14.99f, 10f), Is.False, "9.99초");
            Assert.That(BossInputReversalPolicy.IsReuseReady(5f, 15f, 10f), Is.True, "정확히 10초");
            Assert.That(BossInputReversalPolicy.IsReuseReady(5f, 30f, 10f), Is.True);
        }

        [Test]
        public void Range_InsideIncludingEdge_OutsideMisses()
        {
            var center = new Vector2(3f, 1f);
            Assert.That(BossGroundSlamMath.IsInside(center, BossInputReversalPolicy.DefaultRadius, center), Is.True);
            Assert.That(BossGroundSlamMath.IsInside(center, 2f, center + new Vector2(2f, 0f)), Is.True, "경계 포함");
            Assert.That(BossGroundSlamMath.IsInside(center, 2f, center + new Vector2(2.01f, 0f)), Is.False, "범위 밖");
        }

        [Test]
        public void NewKind_IsHunterModuleNumber105_AndDoesNotShiftExistingNumbers()
        {
            Assert.That((int)BossPatternKind.InputReversal, Is.EqualTo(105));
            Assert.That((int)BossPatternKind.SoulBomb, Is.EqualTo(104));
            Assert.That((int)BossPatternKind.ChainPull, Is.EqualTo(200));
            Assert.That((int)BossPatternKind.TrackingBeam, Is.EqualTo(300));
        }
    }
}
