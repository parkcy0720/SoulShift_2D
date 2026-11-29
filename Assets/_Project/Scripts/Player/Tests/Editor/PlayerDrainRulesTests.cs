using System;
using NUnit.Framework;

namespace SoulShift.Player.Tests
{
    /// <summary>
    /// 최종 보스전 붕괴·영혼 시간 소모 배율 규칙(#553, AD-MP07). Player 코드는 기본 어셈블리라 리플렉션으로 부른다.
    /// </summary>
    public sealed class PlayerDrainRulesTests
    {
        private static readonly Type Rules = Type.GetType("SoulShift.Player.PlayerDrainRules, Assembly-CSharp", true);

        private static object Call(string name, params object[] args) => Rules.GetMethod(name).Invoke(null, args);
        private static float Const(string name) => (float)Rules.GetField(name).GetValue(null);

        [Test]
        public void FinalBossMultiplierIs1_1AndNormalIs1()
        {
            Assert.AreEqual(1.1f, Const("FinalBossFightMultiplier"));
            Assert.AreEqual(1f, Const("NormalMultiplier"));
        }

        [Test]
        public void Soul30SecondsEmptiesInAbout27_3SecondsNot27()
        {
            var seconds = (float)Call("SecondsUntilEmpty", 30f, Const("FinalBossFightMultiplier"));
            Assert.AreEqual(27.273f, seconds, 0.01f);
            Assert.Greater(seconds, 27.1f, "10% 차감한 27초 고정이 아니다.");
            Assert.AreEqual(30f, (float)Call("SecondsUntilEmpty", 30f, 1f), 1e-4f, "평소에는 30초.");
        }

        [Test]
        public void PausedFramesDrainNothingRegardlessOfMultiplier()
        {
            Assert.AreEqual(0f, (float)Call("Drain", 0f, 1.1f));
            Assert.AreEqual(0.11f, (float)Call("Drain", 0.1f, 1.1f), 1e-5f);
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void InvalidMultiplierStopsTheDrain(float multiplier)
        {
            Assert.AreEqual(0f, (float)Call("Sanitize", multiplier));
            Assert.IsTrue(float.IsPositiveInfinity((float)Call("SecondsUntilEmpty", 60f, multiplier)));
        }
    }
}
