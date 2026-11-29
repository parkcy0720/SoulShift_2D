using System;
using NUnit.Framework;

namespace SoulShift.UI.Tests
{
    /// <summary>#558: HUD 배경 투명도 기본값·범위·적용 대상 규칙.</summary>
    public class HudBackgroundOpacityTests
    {
        private static Type Settings => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true);
        private static Type Opacity => Type.GetType("SoulShift.UI.HudBackgroundOpacity, Assembly-CSharp", true);

        private static T Static<T>(Type type, string method, params object[] args) =>
            (T)type.GetMethod(method).Invoke(null, args);

        [Test]
        public void DefaultTransparencyIsSeventyPercent_SoOpacityIsThirty()
        {
            var value = (float)Settings.GetField("DefaultHudBackgroundTransparency").GetValue(null);
            Assert.That(value, Is.EqualTo(0.7f).Within(1e-6f), "#633 결정: 배경 판 투명도 70%");
            Assert.That(1f - value, Is.EqualTo(0.3f).Within(1e-6f));
        }

        [TestCase(-1f, 0f)]
        [TestCase(0.45f, 0.45f)]
        [TestCase(2f, 1f)]
        [TestCase(float.NaN, 0.7f)]
        public void TransparencyIsClampedToZeroOne_AndNaNMeansDefault(float input, float expected)
        {
            Assert.That(Static<float>(Settings, "ClampTransparency", input), Is.EqualTo(expected).Within(1e-6f));
        }

        [TestCase(1f, 0.7f, 0.7f)]
        [TestCase(0.5f, 0.7f, 0.35f)]
        [TestCase(1f, 0f, 0f)]
        [TestCase(0f, 0.7f, 0f)]
        public void ScaleMultipliesTheOriginalAlpha(float original, float opacity, float expected)
        {
            Assert.That(Static<float>(Opacity, "Scale", original, opacity), Is.EqualTo(expected).Within(1e-6f));
        }

        [TestCase("BottomPanel", true)] [TestCase("PlayTimePanel", true)] [TestCase("KillCounter", true)]
        [TestCase("ShopButton", true)] [TestCase("PlayerStatus", true)] [TestCase("RunTime", true)] [TestCase("Frame", true)]
        [TestCase("Item_3", true)] [TestCase("Slot_09", true)]
        [TestCase("Icon", false)] [TestCase("Fill", false)] [TestCase("HpBar", false)] [TestCase("CollapseBar", false)]
        [TestCase("SoulTimeBar", false)] [TestCase("Portrait", false)] [TestCase("HpText", false)] [TestCase("", false)]
        public void OnlyBackgroundPlatesAreDimmed_NotIconsGaugesOrText(string name, bool expected)
        {
            Assert.That(Static<bool>(Opacity, "IsBackground", name), Is.EqualTo(expected));
        }
    }
}
