using System;
using NUnit.Framework;

namespace SoulShift.Player.Tests
{
    /// <summary>죽을 때·죽일 때 2초 슬로우(#705, AD4-21)의 순수 규칙. Player 코드는 기본 어셈블리라 리플렉션으로 부른다.</summary>
    public sealed class SlowMotionFxTests
    {
        private static readonly Type Fx = Type.GetType("SoulShift.Player.SlowMotionFx, Assembly-CSharp", true);
        private static readonly Type Kill = Type.GetType("SoulShift.Player.BossKillSlow, Assembly-CSharp", true);

        private static float Intensity(float elapsed, float total, float fadeIn, float fadeOut)
            => (float)Fx.GetMethod("IntensityAt").Invoke(null, new object[] { elapsed, total, fadeIn, fadeOut });

        [Test]
        public void KillSlowDefaults_AreScale0_15AndTwoSeconds()
        {
            Assert.AreEqual(0.15f, (float)Kill.GetField("DefaultScale").GetValue(null));
            Assert.AreEqual(2f, (float)Kill.GetField("DefaultSeconds").GetValue(null));
        }

        [Test]
        public void Intensity_RisesHoldsThenFadesOverTheLast0_3Seconds()
        {
            Assert.AreEqual(0f, Intensity(0f, 2f, 0.15f, 0.3f), 1e-4f);
            Assert.AreEqual(0.5f, Intensity(0.075f, 2f, 0.15f, 0.3f), 1e-4f);
            Assert.AreEqual(1f, Intensity(1f, 2f, 0.15f, 0.3f), 1e-4f);
            Assert.AreEqual(1f, Intensity(1.7f, 2f, 0.15f, 0.3f), 1e-4f);
            Assert.AreEqual(0.5f, Intensity(1.85f, 2f, 0.15f, 0.3f), 1e-4f);
        }

        [Test]
        public void Intensity_IsZeroOutsideTheEffect()
        {
            Assert.AreEqual(0f, Intensity(-0.1f, 2f, 0.15f, 0.3f));
            Assert.AreEqual(0f, Intensity(2f, 2f, 0.15f, 0.3f));
            Assert.AreEqual(0f, Intensity(3f, 2f, 0.15f, 0.3f));
        }

        private static float Pulse(float elapsed, float seconds)
            => (float)Fx.GetMethod("EdgePulseAt").Invoke(null, new object[] { elapsed, seconds });

        [Test]
        public void EdgePulse_RisesOnceThenEnds_AndClampsDuration()
        {
            Assert.AreEqual(0f, Pulse(0f, 0.65f));
            Assert.AreEqual(1f, Pulse(0.325f, 0.65f), 1e-4f);
            Assert.AreEqual(0f, Pulse(0.65f, 0.65f));
            Assert.AreEqual(0f, Pulse(2f, 100f));
            Assert.AreEqual(1f, Pulse(0.175f, 0f), 1e-4f);
            for (var t = 0f; t < 2f; t += 0.01f) Assert.That(Pulse(t, 0.65f), Is.InRange(0f, 1f));
        }

        [Test]
        public void SlowSoundPitch_IsLowerUntilLastPointThreeSeconds_ThenRecovers()
        {
            float Pitch(float elapsed, float low) => (float)Fx.GetMethod("SlowPitchAt").Invoke(null, new object[] { elapsed, 2f, 0.3f, low });
            Assert.AreEqual(0.5f, Pitch(0f, 0.5f));
            Assert.AreEqual(0.5f, Pitch(1.7f, 0.5f), 1e-4f);
            Assert.AreEqual(0.75f, Pitch(1.85f, 0.5f), 1e-4f);
            Assert.AreEqual(1f, Pitch(2f, 0.5f));
            Assert.AreEqual(0.3f, Pitch(0f, -10f));
            Assert.AreEqual(1f, Pitch(0f, 10f));
        }

        [Test]
        public void SafetyCaps_AreNotAboveTheLimits()
        {
            Assert.LessOrEqual((float)Fx.GetField("MaxAllowedVignette").GetValue(null), 0.6f);
            Assert.LessOrEqual((float)Fx.GetField("MaxAllowedEdgeGlow").GetValue(null), 0.3f);
            Assert.GreaterOrEqual((float)Fx.GetField("MinPulseInterval").GetValue(null), 1f / 3f);
        }
    }
}
