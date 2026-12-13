using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.AssassinTests
{
    public sealed class DaggerRuntimeSource : AutoSkillSource
    {
        public bool Playing;
        public override bool CanSimulate => Playing;
    }

    public sealed class FanDaggersLifecycleTests
    {
        private readonly List<Object> created = new List<Object>();
        private GameObject owner;
        private SkillInventory inventory;
        private DaggerRuntimeSource source;
        private FanDaggersSkill skill;
        private SkillDefinition definition;

        [SetUp]
        public void SetUp()
        {
            owner = NewObject("FanDaggers lifecycle owner");
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<DaggerRuntimeSource>();
            skill = owner.AddComponent<FanDaggersSkill>();
            definition = ScriptableObject.CreateInstance<SkillDefinition>();
            created.Add(definition);
            const string level = "{\"description\":\"Lifecycle fixture\",\"effects\":["
                + "{\"effectId\":\"damage\",\"value\":30},"
                + "{\"effectId\":\"interval\",\"value\":2.5},"
                + "{\"effectId\":\"range\",\"value\":5},"
                + "{\"effectId\":\"count\",\"value\":4},"
                + "{\"effectId\":\"pierce\",\"value\":1},"
                + "{\"effectId\":\"width\",\"value\":0.2}]}";
            JsonUtility.FromJsonOverwrite("{\"id\":\"assassin.lifecycle.fixture\",\"levels\":["
                + string.Join(",", System.Linq.Enumerable.Repeat(level, SkillDefinition.MaxLevel)) + "]}", definition);
            Assert.That(definition.IsValid, Is.True);
            skill.Configure(inventory, source, definition);
            Assert.That(inventory.TryStore(definition, 1, out _), Is.True);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var item in created)
                if (item != null) Object.Destroy(item);
            created.Clear();
            yield return null;
        }

        [UnityTest]
        public IEnumerator DisablingAndReenablingComponent_ClearsDaggersAndRestartsFullInterval()
        {
            yield return null;
            source.Playing = true;
            skill.Step(2.5f);
            Assert.That(skill.ActiveCount, Is.EqualTo(4));
            source.Playing = false;
            skill.enabled = false;
            Assert.That(skill.ActiveCount, Is.Zero, "Real OnDisable must clear immediately in PlayMode.");
            skill.enabled = true;
            yield return null;
            source.Playing = true;
            skill.Step(2.49f);
            Assert.That(skill.ActiveCount, Is.Zero, "Old cooldown must not survive disable.");
            skill.Step(0.02f);
            Assert.That(skill.ActiveCount, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator DeactivatingOwner_ClearsDaggersAndAllowsFreshReactivation()
        {
            yield return null;
            source.Playing = true;
            skill.Step(2.5f);
            Assert.That(skill.ActiveCount, Is.EqualTo(4));
            owner.SetActive(false);
            Assert.That(skill.ActiveCount, Is.Zero);
            source.Playing = false;
            owner.SetActive(true);
            yield return null;
            Assert.That(skill.ActiveCount, Is.Zero);
            source.Playing = true;
            skill.Step(2.5f);
            Assert.That(skill.ActiveCount, Is.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator DestroyingSeparateSource_ClearsExistingDaggersOnFollowingUpdate()
        {
            var separateOwner = NewObject("Separate dagger source");
            var separateSource = separateOwner.AddComponent<DaggerRuntimeSource>();
            skill.Configure(inventory, separateSource, definition);
            yield return null;
            separateSource.Playing = true;
            skill.Step(2.5f);
            Assert.That(skill.ActiveCount, Is.EqualTo(4));
            Object.Destroy(separateOwner);
            yield return null;
            yield return null;
            Assert.That(skill.ActiveCount, Is.Zero);
        }

        private GameObject NewObject(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }
    }
}
