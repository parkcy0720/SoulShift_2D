using NUnit.Framework;
using UnityEngine;

namespace SoulShift.UI.Tests
{
    public sealed class CollapseVisionProfileTests
    {
        private const float FullScreen = 13f;
        private const float Softness = 4.5f;
        private const float Blackout = -2.25f;

        [TestCase(100f, FullScreen)]
        [TestCase(50f, 10.5f)]
        [TestCase(30f, 7.5f)]
        [TestCase(10f, 5.25f)]
        [TestCase(1f, Blackout)]
        [TestCase(0f, Blackout)]
        public void EvaluateRadius_AtAnchor_ReturnsConfiguredRadius(float collapse, float expected)
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(collapse, FullScreen, Softness), Is.EqualTo(expected).Within(0.0001f));
        }

        [TestCase(75f, 11.75f)]
        [TestCase(40f, 9f)]
        [TestCase(20f, 6.375f)]
        [TestCase(5.5f, 1.5f)]
        public void EvaluateRadius_BetweenAnchors_InterpolatesContinuously(float collapse, float expected)
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(collapse, FullScreen, Softness), Is.EqualTo(expected).Within(0.0001f));
        }

        [TestCase(120f, FullScreen)]
        [TestCase(-20f, Blackout)]
        public void EvaluateRadius_OutsideCollapseRange_ClampsToEndpoint(float collapse, float expected)
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(collapse, FullScreen, Softness), Is.EqualTo(expected).Within(0.0001f));
        }

        [TestCase(1f)]
        [TestCase(0f)]
        public void EvaluateRadius_AtBlackout_GradientEndsAtPlayer(float collapse)
        {
            // 셰이더는 "반경 + 폭의 절반"부터 완전히 검다. 0 이하이면 플레이어 위치까지 전부 검다.
            var radius = CollapseVisionProfile.EvaluateRadius(collapse, FullScreen, Softness);
            Assert.That(radius + Softness * 0.5f, Is.LessThanOrEqualTo(0.0001f));
        }

        [TestCase(0f, 0f)]
        [TestCase(0.05f, 0.5f)]
        [TestCase(0.1f, 1f)]
        [TestCase(0.25f, 0.5f)]
        [TestCase(0.4f, 0f)]
        [TestCase(1f, 0f)]
        public void TransitionFade_RisesThenFalls(float elapsed, float expected)
        {
            Assert.That(CollapseVisionProfile.TransitionFade(elapsed, 0.1f, 0.3f), Is.EqualTo(expected).Within(0.0001f));
        }

        // 리뷰 재현: 피크(0.1초) 직전 0.075초에서 한 프레임 0.05초가 지나도,
        // 그 프레임은 어둡기 0.75로 그려지므로 시야를 풀면 안 된다.
        [Test]
        public void IsPastFadePeak_FrameCrossingPeak_KeepsViewUntilFullyDark()
        {
            const float rise = 0.1f;
            const float fall = 0.3f;
            const float step = 0.05f;
            var elapsed = 0.075f;

            var shown = elapsed;
            var fade = CollapseVisionProfile.TransitionFade(shown, rise, fall);
            elapsed += step; // 이 프레임에서 피크를 넘김

            Assert.That(fade, Is.EqualTo(0.75f).Within(0.0001f));
            Assert.That(CollapseVisionProfile.IsPastFadePeak(shown, rise), Is.False);
            Assert.That(CollapseVisionProfile.IsPastFadePeak(elapsed, rise), Is.True,
                "증가 후 값으로 판단하면 이 프레임에 가장자리가 먼저 드러난다");
        }

        // 피크를 풀기 시작한 프레임부터는 어둡기가 내려가기만 하고 다시 올라가지 않는다.
        [Test]
        public void IsPastFadePeak_ReleasesOnlyAfterFadeStartsFalling()
        {
            const float rise = 0.1f;
            const float fall = 0.3f;
            var previousFade = 0f;
            var released = false;
            for (var shown = 0f; shown <= 0.4f; shown += 0.025f)
            {
                var fade = CollapseVisionProfile.TransitionFade(shown, rise, fall);
                var pastPeak = CollapseVisionProfile.IsPastFadePeak(shown, rise);
                if (!pastPeak) Assert.That(fade, Is.GreaterThanOrEqualTo(previousFade - 0.0001f));
                else released = true;
                if (released) Assert.That(pastPeak, Is.True);
                previousFade = fade;
            }

            Assert.That(released, Is.True);
        }

        [Test]
        public void TransitionFade_NoRise_StartsBlack()
        {
            Assert.That(CollapseVisionProfile.TransitionFade(0f, 0f, 0.3f), Is.EqualTo(1f).Within(0.0001f));
        }

        [Test]
        public void EvaluateRadius_AsCollapseFalls_NeverGrows()
        {
            var previous = float.MaxValue;
            for (var collapse = 100f; collapse >= 0f; collapse -= 0.5f)
            {
                var radius = CollapseVisionProfile.EvaluateRadius(collapse, FullScreen, Softness);
                Assert.That(radius, Is.LessThanOrEqualTo(previous), $"붕괴 {collapse}에서 시야가 넓어졌다.");
                previous = radius;
            }
        }

        // #757: 영혼 30초 중 처음 10초(남은 30~20초)는 전체 화면, 남은 20초부터 줄어 0초에 암전.
        [TestCase(30f, 100f)]
        [TestCase(25f, 100f)]
        [TestCase(20f, 100f)]
        [TestCase(10f, 50f)]
        [TestCase(6f, 30f)]
        [TestCase(2f, 10f)]
        [TestCase(0f, 0f)]
        public void SoulVisionValue_ShrinksOnlyInLastTwentySeconds(float remaining, float expected)
        {
            Assert.That(CollapseVisionProfile.SoulVisionValue(remaining, 30f, 20f), Is.EqualTo(expected).Within(0.0001f));
        }

        [Test]
        public void SoulVision_FirstTenSecondsFullScreen_ThenRadiusAnchorsAtTenSixTwoSeconds()
        {
            float Radius(float remaining) =>
                CollapseVisionProfile.EvaluateRadius(CollapseVisionProfile.SoulVisionValue(remaining, 30f, 20f), FullScreen, Softness);
            Assert.That(Radius(29f), Is.EqualTo(FullScreen).Within(0.0001f));
            Assert.That(Radius(20f), Is.EqualTo(FullScreen).Within(0.0001f));
            Assert.That(Radius(19f), Is.LessThan(FullScreen), "20초 아래로 내려가면 줄기 시작한다.");
            Assert.That(Radius(10f), Is.EqualTo(10.5f).Within(0.0001f));
            Assert.That(Radius(6f), Is.EqualTo(7.5f).Within(0.0001f));
            Assert.That(Radius(2f), Is.EqualTo(5.25f).Within(0.0001f));
            Assert.That(Radius(0.2f), Is.EqualTo(Blackout).Within(0.0001f), "0.2초에 암전된다.");
        }

        [Test]
        public void SoulVisionValue_UsesSecondsNotRatio_WhenLimitChanges()
        {
            Assert.That(CollapseVisionProfile.SoulVisionValue(25f, 40f, 20f), Is.EqualTo(100f), "제한 40초여도 20초 남기 전에는 줄지 않는다.");
            Assert.That(CollapseVisionProfile.SoulVisionValue(10f, 40f, 20f), Is.EqualTo(50f).Within(0.0001f));
            Assert.That(CollapseVisionProfile.SoulVisionValue(5f, 10f, 20f), Is.EqualTo(50f).Within(0.0001f), "제한이 20초보다 짧으면 전체 시간에 걸쳐 준다.");
            Assert.That(CollapseVisionProfile.SoulVisionValue(5f, 0f, 20f), Is.EqualTo(100f), "제한 시간이 없으면 전체 화면.");
        }

        [Test]
        public void EvaluateRadius_FullScreenSmallerThanNextAnchor_NeverGrows()
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(100f, 3f, Softness), Is.EqualTo(10.5f).Within(0.0001f));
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
