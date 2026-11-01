using NUnit.Framework;

namespace SoulShift.UI.Tests
{
    public sealed class CollapseVisionProfileTests
    {
        [TestCase(100f, 9f)]
        [TestCase(50f, 7f)]
        [TestCase(30f, 5f)]
        [TestCase(10f, 3.5f)]
        [TestCase(0f, 2.5f)]
        public void EvaluateRadius_AtAnchor_ReturnsConfiguredRadius(float collapse, float expected)
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(collapse), Is.EqualTo(expected).Within(0.0001f));
        }

        [TestCase(75f, 8f)]
        [TestCase(40f, 6f)]
        [TestCase(20f, 4.25f)]
        [TestCase(5f, 3f)]
        public void EvaluateRadius_BetweenAnchors_InterpolatesContinuously(float collapse, float expected)
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(collapse), Is.EqualTo(expected).Within(0.0001f));
        }

        [TestCase(120f, 9f)]
        [TestCase(-20f, 2.5f)]
        public void EvaluateRadius_OutsideCollapseRange_ClampsToEndpoint(float collapse, float expected)
        {
            Assert.That(CollapseVisionProfile.EvaluateRadius(collapse), Is.EqualTo(expected).Within(0.0001f));
        }
    }
}
