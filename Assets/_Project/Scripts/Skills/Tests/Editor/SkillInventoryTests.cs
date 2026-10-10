using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Tests
{
    public sealed class SkillInventoryTests
    {
        private readonly List<Object> created = new List<Object>();
        private SkillInventory inventory;

        [SetUp]
        public void SetUp()
        {
            var owner = new GameObject("SkillInventoryTests");
            created.Add(owner);
            inventory = owner.AddComponent<SkillInventory>();
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = created.Count - 1; i >= 0; i--)
                Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void TenSlots_StartEmpty_AndInvalidIndicesAreRejected()
        {
            Assert.That(inventory.Slots.Count, Is.EqualTo(10));
            Assert.That(inventory.Count, Is.Zero);
            for (var i = 0; i < 10; i++)
            {
                Assert.That(inventory.TryGetSlot(i, out var slot), Is.True);
                Assert.That(slot.IsEmpty, Is.True);
                Assert.That(slot.Level, Is.Zero);
            }
            Assert.That(inventory.TryGetSlot(-1, out _), Is.False);
            Assert.That(inventory.TryGetSlot(10, out _), Is.False);
        }

        [Test]
        public void Store_FindsByStableId_AndReturnsReadOnlySnapshot()
        {
            var skill = CreateSkill("test-a");
            Assert.That(inventory.TryStore(skill, 3, out var index), Is.True);
            Assert.That(index, Is.Zero);
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.FindSlotIndex("test-a"), Is.Zero);
            Assert.That(inventory.FindSlotIndex("missing"), Is.EqualTo(-1));
            var snapshot = inventory.Slots[0];
            Assert.That(snapshot.Definition, Is.SameAs(skill));
            Assert.That(snapshot.Level, Is.EqualTo(3));
            inventory.ResetInventory();
            Assert.That(snapshot.Level, Is.EqualTo(3));
            Assert.That(inventory.Slots[0].IsEmpty, Is.True);
        }

        [TestCase(0)]
        [TestCase(6)]
        public void InvalidLevel_DoesNotChangeInventory(int level)
        {
            Assert.That(inventory.TryStore(CreateSkill("test-a"), level, out var index), Is.False);
            Assert.That(index, Is.EqualTo(-1));
            Assert.That(inventory.Count, Is.Zero);
        }

        [Test]
        public void NullOrMissingId_IsRejected()
        {
            Assert.That(inventory.TryStore(null, 1, out _), Is.False);
            Assert.That(inventory.TryStore(CreateSkill(" "), 1, out _), Is.False);
            Assert.That(inventory.Count, Is.Zero);
        }

        [Test]
        public void SeparateAssetsWithSameId_DoNotCreateDuplicateOrLevelUp()
        {
            inventory.TryStore(CreateSkill("test-a"), 1, out _);
            Assert.That(inventory.TryStore(CreateSkill("test-a"), 2, out _), Is.False);
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
        }

        [Test]
        public void FullInventory_RejectsEleventhSkillWithoutChangingSlots()
        {
            for (var i = 0; i < 10; i++)
            {
                Assert.That(inventory.TryStore(CreateSkill($"test-{i}"), 1, out var index), Is.True);
                Assert.That(index, Is.EqualTo(i));
            }
            Assert.That(inventory.IsFull, Is.True);
            Assert.That(inventory.TryStore(CreateSkill("overflow"), 1, out var rejected), Is.False);
            Assert.That(rejected, Is.EqualTo(-1));
            Assert.That(inventory.Count, Is.EqualTo(10));
            for (var i = 0; i < 10; i++)
                Assert.That(inventory.Slots[i].Definition.Id, Is.EqualTo($"test-{i}"));
        }

        [Test]
        public void Changes_NotifyOnlyAfterSuccessfulMutation_AndResetClearsAllSlots()
        {
            var calls = 0;
            inventory.Changed += () => calls++;
            inventory.TryStore(CreateSkill("test-a"), 1, out _);
            inventory.TryStore(null, 1, out _);
            inventory.ResetInventory();
            inventory.ResetInventory();
            Assert.That(calls, Is.EqualTo(2));
            Assert.That(inventory.Count, Is.Zero);
            foreach (var slot in inventory.Slots) Assert.That(slot.IsEmpty, Is.True);
        }

        [Test]
        public void SharedDefinition_HasIndependentRuntimeLevels_AndDisableKeepsInventory()
        {
            var skill = CreateSkill("test-a");
            var otherOwner = new GameObject("OtherInventory");
            created.Add(otherOwner);
            var other = otherOwner.AddComponent<SkillInventory>();
            inventory.TryStore(skill, 1, out _);
            other.TryStore(skill, 5, out _);
            inventory.gameObject.SetActive(false);
            inventory.gameObject.SetActive(true);
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
            Assert.That(other.Slots[0].Level, Is.EqualTo(5));
            Assert.That(skill.TryGetLevelData(5, out _), Is.True);
        }

        [Test]
        public void Definition_MapsFiveLevels_AndRejectsInvalidEffectId()
        {
            var skill = CreateSkill("test-a");
            var serialized = new SerializedObject(skill);
            var levels = serialized.FindProperty("levels");
            Assert.That(levels.arraySize, Is.EqualTo(5));
            for (var i = 0; i < 5; i++)
            {
                var effects = levels.GetArrayElementAtIndex(i).FindPropertyRelative("effects");
                effects.arraySize = 1;
                effects.GetArrayElementAtIndex(0).FindPropertyRelative("effectId").stringValue = "test-effect";
                effects.GetArrayElementAtIndex(0).FindPropertyRelative("value").floatValue = i + 1;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            for (var level = 1; level <= 5; level++)
            {
                Assert.That(skill.TryGetLevelData(level, out var data), Is.True);
                Assert.That(data.Effects[0].Value, Is.EqualTo(level));
            }
            Assert.That(skill.TryGetLevelData(0, out _), Is.False);
            Assert.That(skill.TryGetLevelData(6, out _), Is.False);
            levels.GetArrayElementAtIndex(0).FindPropertyRelative("effects")
                .GetArrayElementAtIndex(0).FindPropertyRelative("effectId").stringValue = "";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(inventory.TryStore(skill, 1, out _), Is.False);
        }

        private SkillDefinition CreateSkill(string id)
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            created.Add(skill);
            var serialized = new SerializedObject(skill);
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("displayName").stringValue = "테스트 스킬";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return skill;
        }
    }
}
