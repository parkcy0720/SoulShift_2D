using System;
using NUnit.Framework;

namespace SoulShift.Player.Tests
{
    /// <summary>
    /// 사냥꾼 전투 붕괴 시간 규칙(#687, AD-Q52). #553의 1.1배 소모는 폐기됐다. Player 코드는 기본 어셈블리라 리플렉션으로 부른다.
    /// </summary>
    public sealed class PlayerDrainRulesTests
    {
        private static readonly Type Rules = Type.GetType("SoulShift.Player.PlayerDrainRules, Assembly-CSharp", true);

        private static object Call(string name, params object[] args) => Rules.GetMethod(name).Invoke(null, args);
        private static float Const(string name) => (float)Rules.GetField(name).GetValue(null);

        [Test]
        public void FinalBossSignalIsAboveNormalSoItCountsAsHunterFight()
        {
            Assert.AreEqual(1f, Const("NormalMultiplier"));
            Assert.IsTrue((bool)Call("IsHunterFight", Const("FinalBossFightMultiplier")), "B가 넣는 기존 신호 값은 사냥꾼 전투다.");
            Assert.IsFalse((bool)Call("IsHunterFight", 1f), "평소는 사냥꾼 전투가 아니다.");
            Assert.IsFalse((bool)Call("IsHunterFight", float.NaN));
        }

        [Test]
        public void HunterFightCollapseTakes30SecondsAndOtherPartsKeepNormal()
        {
            var hunter = Const("DefaultHunterFightCollapseSeconds");
            Assert.AreEqual(30f, hunter);
            Assert.AreEqual(30f, (float)Call("CollapseSeconds", 60f, hunter, true), "사냥꾼 전투에서 붕괴 100→0은 30초.");
            Assert.AreEqual(60f, (float)Call("CollapseSeconds", 60f, hunter, false), "다른 구간은 평소 값 그대로.");
            Assert.AreEqual(1f, (float)Call("CollapseSeconds", 60f, 0f, true), "1초 미만은 1초로 자른다.");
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
