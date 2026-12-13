using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace SoulShift.MapEffects.Tests
{
    public sealed class InspectorPlateRulesTests
    {
        private object rules;
        private Type type;

        [SetUp]
        public void Create()
        {
            type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift.MapEffects.InspectorPlateBoost")).FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, "#549 requires an independent movement-only boost timer.");
            rules = Activator.CreateInstance(type);
        }

        private bool Trigger(MapEffectBody body) => (bool)type.GetMethod("TryTrigger").Invoke(rules, new object[] { body });
        private void Step(float seconds) => type.GetMethod("Advance").Invoke(rules, new object[] { seconds });
        private float Read(string name) => (float)type.GetProperty(name).GetValue(rules);

        [TestCase(MapEffectBody.Knight)]
        [TestCase(MapEffectBody.Mage)]
        [TestCase(MapEffectBody.Golem)]
        public void VulnerableBodies_TriggerThreeTimesForFiveSeconds(MapEffectBody body)
        {
            Assert.That(Trigger(body), Is.True);
            Assert.That(Read("Multiplier"), Is.EqualTo(3f));
            Assert.That(Read("Remaining"), Is.EqualTo(5f));
            Step(4.9f);
            Assert.That(Read("Multiplier"), Is.EqualTo(3f));
            Step(.11f);
            Assert.That(Read("Multiplier"), Is.EqualTo(1f));
        }

        [TestCase(MapEffectBody.Assassin)]
        [TestCase(MapEffectBody.Soul)]
        public void ImmuneBodies_DoNotTriggerOrRefresh(MapEffectBody body)
        {
            Assert.That(Trigger(body), Is.False);
            Assert.That(Read("Multiplier"), Is.EqualTo(1f));
            Trigger(MapEffectBody.Knight); Step(2f);
            Assert.That(Trigger(body), Is.False);
            Assert.That(Read("Remaining"), Is.EqualTo(3f));
        }

        [Test]
        public void Retrigger_RefreshesFiveSeconds_WithoutStacking()
        {
            Trigger(MapEffectBody.Knight); Step(4f); Trigger(MapEffectBody.Golem);
            Assert.That(Read("Remaining"), Is.EqualTo(5f));
            Assert.That(Read("Multiplier"), Is.EqualTo(3f));
        }

        [Test]
        public void Reset_ClearsMovementBoost_AndNegativeDeltaCannotExtendIt()
        {
            Trigger(MapEffectBody.Knight); Step(-100f);
            Assert.That(Read("Remaining"), Is.EqualTo(5f));
            type.GetMethod("Reset").Invoke(rules, null);
            Assert.That(Read("Remaining"), Is.Zero);
            Assert.That(Read("Multiplier"), Is.EqualTo(1f));
        }
    }
}
