#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class SkillSetTestSource : AutoSkillSource
    {
        public bool Allowed = true;
        public bool External;
        public override bool CanSimulate => Allowed;
        public override bool UsesExternalSkillLevel => External;
    }

    public sealed class AutoSkillSetBindingTests
    {
        private const string PrefabPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/PlayerAutomaticSkills.prefab";
        private readonly List<GameObject> objects = new List<GameObject>();
        private GameObject root;
        private AutoSkillSetBinding binding;
        private AutoSkillBehaviour[] skills;
        private SkillInventory inventory;
        private SkillSetTestSource source;
        private float previousScale;

        [SetUp]
        public void Setup()
        {
            previousScale = Time.timeScale;
            Time.timeScale = 1f;
            root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            objects.Add(root);
            binding = root.GetComponent<AutoSkillSetBinding>();
            skills = root.GetComponentsInChildren<AutoSkillBehaviour>(true);
            var owner = New("SkillSetOwner");
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<SkillSetTestSource>();
            Assert.That(skills.Length, Is.EqualTo(20)); // 12 + #294 heal veil + #297 shadow dash + #299 rampage + #292 indomitable will + #298 thorn armor + #293 battle roar + #296 dead footsteps + #295 mind control
        }

        [TearDown]
        public void Teardown()
        {
            for (var i = objects.Count - 1; i >= 0; i--)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Time.timeScale = previousScale;
        }

        [Test]
        public void PrefabKeepsFourNestedSourcesAndTwentyOriginalDefinitions()
        {
            Assert.That(root.transform.childCount, Is.EqualTo(5)); // + PlayerOnlySkills (#294)
            var ids = new HashSet<string>();
            var dependencies = AssetDatabase.GetDependencies(PrefabPath);
            var characters = new[] { "Knight", "Mage", "Assassin", "Golem" };
            var originals = new List<AutoSkillBehaviour>();
            for (var i = 0; i < characters.Length; i++)
            {
                var path = "Assets/_Project/Scripts/Skills/Automatic/Characters/" + characters[i] + "/" + characters[i] + "AutomaticSkills.prefab";
                CollectionAssert.Contains(dependencies, path, "Keep the original nested Prefab dependency.");
                var original = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                originals.AddRange(original.GetComponents<AutoSkillBehaviour>());
                Assert.That(root.transform.GetChild(i).GetComponents<AutoSkillBehaviour>().Length, Is.EqualTo(3));
            }
            originals.AddRange(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath).transform.Find("PlayerOnlySkills").GetComponents<AutoSkillBehaviour>());
            Assert.That(originals.Count, Is.EqualTo(20));
            for (var i = 0; i < skills.Length; i++)
            {
                var skill = skills[i];
                Assert.That(skill.ConfiguredDefinition, Is.SameAs(originals[i].ConfiguredDefinition));
                Assert.That(skill.ConfiguredDefinition.IsValid, Is.True);
                Assert.That(ids.Add(skill.ConfiguredDefinition.Id), Is.True);
                Assert.That(Read(skill, "source"), Is.Null);
                Assert.That(Read(skill, "inventory"), Is.Null);
                Assert.That(new SerializedObject(skill).FindProperty("targetLayers").intValue, Is.Zero);
            }
            Assert.That(binding.IsBound, Is.False);
            Assert.That(binding.BoundSkillCount, Is.Zero);
        }

        [Test]
        public void OneConfigurationWiresEverySkillButOnlyOwnedSkillAdvances()
        {
            Assert.That(inventory.TryStore(skills[0].ConfiguredDefinition, 3, out _), Is.True);
            Assert.That(binding.Configure(inventory, source, 1 << 9), Is.True);
            Assert.That(binding.IsBound, Is.True);
            Assert.That(binding.BoundSkillCount, Is.EqualTo(20));
            foreach (var skill in skills)
            {
                Assert.That(Read(skill, "source"), Is.SameAs(source));
                Assert.That(Read(skill, "inventory"), Is.SameAs(inventory));
                Assert.That(new SerializedObject(skill).FindProperty("targetLayers").intValue, Is.EqualTo(1 << 9));
                skill.Step(0.01f);
            }
            Assert.That(Elapsed(skills[0]), Is.EqualTo(0.01f).Within(0.0001f));
            for (var i = 1; i < skills.Length; i++) Assert.That(Elapsed(skills[i]), Is.Zero);
            Assert.That(inventory.Count, Is.EqualTo(1), "Binding must not grant any skills.");
        }

        [TestCase("Inventory")]
        [TestCase("Source")]
        [TestCase("Layers")]
        [TestCase("External")]
        [TestCase("Definition")]
        [TestCase("Duplicate")]
        [TestCase("Nested")]
        public void InvalidConfigurationClearsAllPreviousBindings(string invalid)
        {
            inventory.TryStore(skills[0].ConfiguredDefinition, 1, out _);
            Assert.That(binding.Configure(inventory, source, 1), Is.True);
            skills[0].Step(0.01f);
            if (invalid == "External") source.External = true;
            if (invalid == "Definition") SetDefinition(skills[0], null);
            if (invalid == "Duplicate") SetDefinition(skills[1], skills[0].ConfiguredDefinition);
            if (invalid == "Nested") root.transform.GetChild(0).gameObject.AddComponent<AutoSkillSetBinding>();
            Assert.That(binding.Configure(invalid == "Inventory" ? null : inventory,
                invalid == "Source" ? null : source, invalid == "Layers" ? 0 : 1), Is.False);
            AssertUnbound();
            foreach (var skill in skills) { skill.Step(1f); Assert.That(Elapsed(skill), Is.Zero); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DisableAndReenableClearEffectsAndBindOnceWithFreshCooldowns(bool wholeObject)
        {
            inventory.TryStore(skills[0].ConfiguredDefinition, 1, out _);
            Assert.That(binding.Configure(inventory, source, 1), Is.True);
            skills[0].Step(0.01f);
            if (wholeObject) root.SetActive(false); else binding.enabled = false;
            AssertUnbound();
            Assert.That(Elapsed(skills[0]), Is.Zero);
            Assert.That(binding.Configure(inventory, source, 1), Is.False, "Disabled sets store configuration without activating skills.");
            if (wholeObject) root.SetActive(true); else binding.enabled = true;
            Assert.That(binding.IsBound, Is.True);
            skills[0].Step(0.01f);
            Assert.That(Elapsed(skills[0]), Is.EqualTo(0.01f).Within(0.0001f));
        }

        [Test]
        public void PausePreservesCooldownAndNewRunResetDoesNotChangeInventory()
        {
            inventory.TryStore(skills[0].ConfiguredDefinition, 1, out _);
            binding.Configure(inventory, source, 1);
            skills[0].Step(0.01f);
            source.Allowed = false;
            skills[0].Step(100f);
            Assert.That(Elapsed(skills[0]), Is.EqualTo(0.01f).Within(0.0001f));
            Assert.That(binding.IsBound, Is.True);
            source.Allowed = true;
            skills[0].Step(0.01f);
            Assert.That(Elapsed(skills[0]), Is.EqualTo(0.02f).Within(0.0001f));
            source.RequestReset();
            Assert.That(Elapsed(skills[0]), Is.Zero);
            Assert.That(inventory.Count, Is.EqualTo(1), "D owns inventory reset; the set must not duplicate it.");
        }

        [Test]
        public void RebindingDetachesOldOwnerAndResetSubscription()
        {
            var definition = skills[0].ConfiguredDefinition;
            inventory.TryStore(definition, 1, out _);
            binding.Configure(inventory, source, 1);
            var newOwner = New("SecondSkillSetOwner");
            var nextInventory = newOwner.AddComponent<SkillInventory>();
            var nextSource = newOwner.AddComponent<SkillSetTestSource>();
            nextInventory.TryStore(definition, 2, out _);
            Assert.That(binding.Configure(nextInventory, nextSource, 1), Is.True);
            skills[0].Step(0.01f);
            inventory.ResetInventory();
            source.RequestReset();
            Assert.That(Elapsed(skills[0]), Is.EqualTo(0.01f).Within(0.0001f));
            nextSource.RequestReset();
            Assert.That(Elapsed(skills[0]), Is.Zero);
        }

        [Test]
        public void DestroyingOnlyBindingDetachesSurvivingChildSkills()
        {
            binding.Configure(inventory, source, 1);
            Object.DestroyImmediate(binding);
            foreach (var skill in skills)
            {
                Assert.That(Read(skill, "source"), Is.Null);
                Assert.That(Read(skill, "inventory"), Is.Null);
            }
        }

        [UnityTest]
        public IEnumerator RealPlayerSourceAndGameFlowDriveAllOwnedSkillTimersAcrossFrames()
        {
            var flow = New("SkillSetRealFlow").AddComponent(GameType("SoulShift.Core.GameFlow"));
            var player = New("SkillSetRealPlayer");
            LogAssert.Expect(LogType.Error, "SkillSetRealPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            var realSource = (AutoSkillSource)player.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            realSource.GetType().GetMethod("Configure").Invoke(realSource, new object[] { flow });
            var realInventory = player.AddComponent<SkillInventory>();
            // Capacity remains ten; choose one from each original body to verify cross-body ownership.
            for (var i = 0; i < skills.Length; i += 3)
                Assert.That(realInventory.TryStore(skills[i].ConfiguredDefinition, 1, out _), Is.True);
            Assert.That(binding.Configure(realInventory, realSource, 1 << 9), Is.True);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            var frame = Time.frameCount;
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(Time.frameCount, Is.GreaterThan(frame));
            for (var i = 0; i < skills.Length; i += 3) Assert.That(Elapsed(skills[i]), Is.GreaterThan(0f));
            Assert.That((bool)Call(flow, "Pause"), Is.True);
            var paused = Elapsed(skills[0]);
            for (var i = 0; i < 3; i++) yield return null;
            Assert.That(Elapsed(skills[0]), Is.EqualTo(paused));
            Assert.That((bool)Call(flow, "Resume"), Is.True);
            yield return null;
            Assert.That(Elapsed(skills[0]), Is.GreaterThan(paused));
            Assert.That((bool)Call(flow, "GameOver"), Is.True);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            foreach (var skill in skills) Assert.That(Elapsed(skill), Is.Zero);
        }

        private void AssertUnbound()
        {
            Assert.That(binding.IsBound, Is.False);
            Assert.That(binding.BoundSkillCount, Is.Zero);
            foreach (var skill in skills)
            {
                Assert.That(Read(skill, "source"), Is.Null);
                Assert.That(Read(skill, "inventory"), Is.Null);
                Assert.That(new SerializedObject(skill).FindProperty("targetLayers").intValue, Is.Zero);
            }
        }
        private GameObject New(string name) { var go = new GameObject(name); objects.Add(go); return go; }
        private static Object Read(AutoSkillBehaviour skill, string field) => (Object)typeof(AutoSkillBehaviour).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(skill);
        private static float Elapsed(AutoSkillBehaviour skill) => (float)typeof(AutoSkillBehaviour).GetField("elapsed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(skill);
        private static void SetDefinition(AutoSkillBehaviour skill, SkillDefinition definition)
        {
            var data = new SerializedObject(skill);
            data.FindProperty("definition").objectReferenceValue = definition;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Call(object target, string method) => target.GetType().GetMethod(method, Type.EmptyTypes).Invoke(target, null);
    }
}
#endif
