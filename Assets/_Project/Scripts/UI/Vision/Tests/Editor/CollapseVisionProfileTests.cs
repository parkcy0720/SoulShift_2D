using NUnit.Framework;
using UnityEngine;

namespace SoulShift.UI.Tests
{
    public sealed class CollapseVisionProfileTests
    {
        private const float FullScreen = 13f;

        [TestCase(100f, FullScreen)]
        [TestCase(50f, 7f)]
        [TestCase(30f, 5f)]
        [TestCase(10f, 3.5f)]
        [TestCase(0f, 2.5f)]
        public void EvaluateRadius_AtAnchor_ReturnsConfiguredRadius(float collapse, float expected)
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(collapse, FullScreen), Is.EqualTo(expected).Within(0.0001f));
        }

        [TestCase(75f, 10f)]
        [TestCase(40f, 6f)]
        [TestCase(20f, 4.25f)]
        [TestCase(5f, 3f)]
        public void EvaluateRadius_BetweenAnchors_InterpolatesContinuously(float collapse, float expected)
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(collapse, FullScreen), Is.EqualTo(expected).Within(0.0001f));
        }

        [TestCase(120f, FullScreen)]
        [TestCase(-20f, 2.5f)]
        public void EvaluateRadius_OutsideCollapseRange_ClampsToEndpoint(float collapse, float expected)
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(collapse, FullScreen), Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void EvaluateRadius_AsCollapseFalls_NeverGrows()
        {
            var previous = float.MaxValue;
            for (var collapse = 100f; collapse >= 0f; collapse -= 0.5f)
            {
                var radius = CollapseVisionProfile.EvaluateRadius(collapse, FullScreen);
                Assert.That(radius, Is.LessThanOrEqualTo(previous), $"붕괴 {collapse}에서 시야가 넓어졌다.");
                previous = radius;
            }
        }

        [Test]
        public void EvaluateRadius_FullScreenSmallerThanNextAnchor_NeverGrows()
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(100f, 3f), Is.EqualTo(7f).Within(0.0001f));
        }

        [Test]
        public void FullScreenRadius_PlayerAtCenter_ReachesCornerPlusHalfSoftness()
        {
            // 화면 20x10, 중앙에서 모서리까지 √(10²+5²).
            var radius = CollapseVisionProfile.FullScreenRadius(new Vector2(0.5f, 0.5f), 2f, 10f, 4f);
            Assert.That(radius, Is.EqualTo(Mathf.Sqrt(125f) + 2f).Within(0.0001f));
        }

        [Test]
        public void FullScreenRadius_PlayerOffCenter_UsesFarthestCorner()
        {
            // 플레이어가 왼쪽 아래 구석이면 가장 먼 모서리는 오른쪽 위: √(20²+10²).
            var radius = CollapseVisionProfile.FullScreenRadius(Vector2.zero, 2f, 10f, 0f);
            Assert.That(radius, Is.EqualTo(Mathf.Sqrt(500f)).Within(0.0001f));
        }

        [Test]
        public void LimitFullScreenRadius_CandidateGrows_KeepsSmallestValue()
        {
            var limit = float.MaxValue;
            Assert.That(CollapseVisionProfile.LimitFullScreenRadius(13f, ref limit), Is.EqualTo(13f));
            // 맵 끝으로 걸어가 계산값이 17로 커져도 시야가 넓어지지 않는다.
            Assert.That(CollapseVisionProfile.LimitFullScreenRadius(17f, ref limit), Is.EqualTo(13f));
            // 중앙으로 돌아와 작아지면 따라간다.
            Assert.That(CollapseVisionProfile.LimitFullScreenRadius(12f, ref limit), Is.EqualTo(12f));
        }

        [Test]
        public void LimitFullScreenRadius_AfterReset_UsesNewCandidate()
        {
            var limit = 12f;
            limit = float.MaxValue; // 새 육체·새 런
            Assert.That(CollapseVisionProfile.LimitFullScreenRadius(17f, ref limit), Is.EqualTo(17f));
        }
    }
}
