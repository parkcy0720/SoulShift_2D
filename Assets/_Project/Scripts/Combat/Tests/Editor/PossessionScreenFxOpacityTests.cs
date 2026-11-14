using System;
using NUnit.Framework;

namespace SoulShift.Combat.Tests
{
    /// <summary>빙의 화면 플래시의 불투명도 계산(#347). Assembly-CSharp 클래스라 리플렉션으로 호출한다.</summary>
    public sealed class PossessionScreenFxOpacityTests
    {
        private static float Opacity(float remaining, float seconds, float max) =>
            (float)Type.GetType("SoulShift.Combat.PossessionScreenFx, Assembly-CSharp", true)
                .GetMethod("OpacityAt").Invoke(null, new object[] { remaining, seconds, max });

        [Test]
        public void Opacity_FadesLinearlyFromMaxToZero()
        {
            Assert.That(Opacity(0.14f, 0.14f, 0.2f), Is.EqualTo(0.2f).Within(1e-5f));
            Assert.That(Opacity(0.07f, 0.14f, 0.2f), Is.EqualTo(0.1f).Within(1e-5f));
            Assert.That(Opacity(0f, 0.14f, 0.2f), Is.Zero);
        }

        [Test]
        public void Opacity_NeverExceedsAccessibilityCap()
        {
            Assert.That(Opacity(0.14f, 0.14f, 1f), Is.EqualTo(0.35f).Within(1e-5f));
            Assert.That(Opacity(5f, 0.14f, 0.2f), Is.EqualTo(0.2f).Within(1e-5f), "남은 시간이 길어도 최대값을 넘지 않는다.");
        }

        [Test]
        public void Opacity_InvalidInputsGiveZero()
        {
            Assert.That(Opacity(-1f, 0.14f, 0.2f), Is.Zero);
            Assert.That(Opacity(0.1f, 0f, 0.2f), Is.Zero);
            Assert.That(Opacity(float.NaN, 0.14f, 0.2f), Is.Zero);
            Assert.That(Opacity(0.1f, 0.14f, -1f), Is.Zero);
        }
    }
}
