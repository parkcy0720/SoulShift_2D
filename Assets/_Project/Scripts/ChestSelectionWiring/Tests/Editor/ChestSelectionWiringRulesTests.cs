using System;
using System.Reflection;
using NUnit.Framework;
using SoulShift.ShopSlotWiring;

namespace SoulShift.ChestWiring.Tests
{
    /// <summary>환경 공격 지급 결과 → 상자·선택창 행동 변환(#421 #423 #461). 규칙 클래스는 Assembly-CSharp에 있어 리플렉션으로 부른다.</summary>
    public sealed class ChestSelectionWiringRulesTests
    {
        private static Type Rules => Type.GetType("SoulShift.ChestWiring.ChestSelectionWiringRules, Assembly-CSharp", true);
        private static Type ActionType => Type.GetType("SoulShift.ChestWiring.ChestGrantAction, Assembly-CSharp", true);
        private static Type OutcomeType => Type.GetType("SoulShift.UI.ChestChoiceOutcome, Assembly-CSharp", true);

        private static string Decide(EnvironmentGrantResult result) =>
            Rules.GetMethod("Decide", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { result }).ToString();

        private static string Outcome(string action) =>
            Rules.GetMethod("ToOutcome", BindingFlags.Public | BindingFlags.Static).Invoke(null, new[] { Enum.Parse(ActionType, action) }).ToString();

        [TestCase(EnvironmentGrantResult.Granted, "Complete")]
        [TestCase(EnvironmentGrantResult.KindFull, "KeepKindFull")]
        [TestCase(EnvironmentGrantResult.SlotsFull, "KeepSlotsFull")]
        [TestCase(EnvironmentGrantResult.Invalid, "Defer")]
        public void DecideMapsGrantResultToAction(EnvironmentGrantResult result, string expected) =>
            Assert.That(Decide(result), Is.EqualTo(expected));

        [TestCase("Complete", "Granted")]
        [TestCase("KeepKindFull", "KindFull")]
        [TestCase("KeepSlotsFull", "SlotsFull")]
        [TestCase("Defer", "SlotsFull")]
        public void ToOutcomeMapsActionToChoiceOutcome(string action, string expected) =>
            Assert.That(Outcome(action), Is.EqualTo(expected));

        [Test]
        public void OnlyCompleteConsumesTheChest()
        {
            foreach (EnvironmentGrantResult result in Enum.GetValues(typeof(EnvironmentGrantResult)))
            {
                var consumes = Decide(result) == "Complete";
                Assert.That(consumes, Is.EqualTo(result == EnvironmentGrantResult.Granted), result.ToString());
            }

            Assert.That(OutcomeType.IsEnum, Is.True);
        }
    }
}
