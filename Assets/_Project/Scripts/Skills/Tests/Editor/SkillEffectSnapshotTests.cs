using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Tests
{
    public sealed class SkillEffectSnapshotTests
    {
        private readonly List<Object> created = new List<Object>();
        private SkillInventory inventory;
        private Random.State randomState;

        [SetUp]
        public void SetUp()
        {
            randomState = Random.state;
            var owner = new GameObject("SkillEffectSnapshotTests");
            created.Add(owner);
            inventory = owner.AddComponent<SkillInventory>();
        }

        [TearDown]
        public void TearDown()
        {
            Random.state = randomState;
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void EmptyAndPlaceholderSkills_SucceedWithoutEffects()
        {
            Assert.That(inventory.TryCaptureEffects(out var empty), Is.True);
            Assert.That(empty, Is.Empty);
            var placeholder = CreateSkill("placeholder");
            var serialized = new SerializedObject(placeholder);
            serialized.FindProperty("levels").GetArrayElementAtIndex(0)
                .FindPropertyRelative("effects").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            inventory.Acquire(placeholder, out _);
            Assert.That(inventory.TryCaptureEffects(out var effects), Is.True);
            Assert.That(effects, Is.Empty);
            Assert.That(inventory.Count, Is.EqualTo(1));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void CurrentLevel_PreservesSourceAndEffectOrderWithoutAggregation(int level)
        {
            inventory.TryStore(CreateSkill("first"), level, out _);
            inventory.TryStore(CreateSkill("second"), 1, out _);
            Assert.That(inventory.TryCaptureEffects(out var effects), Is.True);
            Assert.That(effects.Count, Is.EqualTo(4));
            AssertEffect(effects[0], 0, "first", level, "shared", level * 10);
            AssertEffect(effects[1], 0, "first", level, "other", -level);
            AssertEffect(effects[2], 1, "second", 1, "shared", 10);
            AssertEffect(effects[3], 1, "second", 1, "other", -1);
        }

        [Test]
        public void LevelUp_NotifiesQueryableCommittedStateAndKeepsOldSnapshot()
        {
            var skill = CreateSkill("owned");
            inventory.Acquire(skill, out _);
            inventory.TryCaptureEffects(out var before);
            var calls = 0;
            inventory.Changed += () =>
            {
                calls++;
                Assert.That(inventory.TryCaptureEffects(out var current), Is.True);
                AssertEffect(current[0], 0, "owned", 2, "shared", 20);
            };
            inventory.Acquire(skill, out _);
            Assert.That(calls, Is.EqualTo(1));
            AssertEffect(before[0], 0, "owned", 1, "shared", 10);
        }

        [Test]
        public void Replacement_ExcludesPendingAndCancelledOffer_ThenCopiesConfirmedSlot()
        {
            for (var i = 0; i < SkillInventory.Capacity; i++)
                inventory.TryStore(CreateSkill("owned-" + i), 3, out _);
            inventory.TryCaptureEffects(out var before);
            var offer = CreateSkill("offer");
            Assert.That(inventory.TryBeginReplacement(offer), Is.True);
            inventory.TryCaptureEffects(out var pending);
            Assert.That(pending, Is.EqualTo(before));
            inventory.CancelReplacement();
            inventory.TryCaptureEffects(out var cancelled);
            Assert.That(cancelled, Is.EqualTo(before));
            inventory.TryBeginReplacement(offer);
            inventory.TryConfirmReplacement(4, out _);
            inventory.TryCaptureEffects(out var confirmed);
            AssertEffect(confirmed[8], 4, "offer", 1, "shared", 10);
            for (var i = 0; i < confirmed.Count; i++)
                if (i / 2 != 4) Assert.That(confirmed[i], Is.EqualTo(before[i]));
            AssertEffect(before[8], 4, "owned-4", 3, "shared", 30);
        }

        [Test]
        public void LossAndRefill_PreserveActualSlotIndicesAndEarlierSnapshot()
        {
            for (var i = 0; i < SkillInventory.Capacity; i++)
                inventory.Acquire(CreateSkill("owned-" + i), out _);
            inventory.TryCaptureEffects(out var before);
            inventory.TryLoseRandomSkill(out var lostIndex, out _);
            inventory.TryCaptureEffects(out var after);
            Assert.That(after.Count, Is.EqualTo(18));
            foreach (var effect in after)
            {
                Assert.That(effect.SlotIndex, Is.Not.EqualTo(lostIndex));
                Assert.That(effect.SkillId, Is.EqualTo("owned-" + effect.SlotIndex));
            }
            inventory.Acquire(CreateSkill("refill"), out var index);
            Assert.That(index, Is.EqualTo(lostIndex));
            inventory.TryCaptureEffects(out var refilled);
            AssertEffect(refilled[lostIndex * 2], lostIndex, "refill", 1, "shared", 10);
            Assert.That(before.Count, Is.EqualTo(20));
        }

        [Test]
        public void DisabledReset_RemovesEffectsWhileOldResultSurvivesAssetDestruction()
        {
            var skill = CreateSkill("owned");
            inventory.Acquire(skill, out _);
            inventory.TryCaptureEffects(out var before);
            inventory.gameObject.SetActive(false);
            inventory.ResetInventory();
            Object.DestroyImmediate(skill);
            Assert.That(inventory.TryCaptureEffects(out var after), Is.True);
            Assert.That(after, Is.Empty);
            AssertEffect(before[0], 0, "owned", 1, "shared", 10);
            inventory.gameObject.SetActive(true);
            Assert.That(inventory.TryCaptureEffects(out after), Is.True);
            Assert.That(after, Is.Empty);
        }

        [Test]
        public void AssetEdits_OnlyAffectNewCaptures_AndResultCannotBeMutated()
        {
            var skill = CreateSkill("owned");
            inventory.Acquire(skill, out _);
            inventory.TryCaptureEffects(out var before);
            SetEffects(skill, 1, 42);
            inventory.TryCaptureEffects(out var after);
            Assert.That(after[0].Value, Is.EqualTo(42));
            Assert.That(before[0].Value, Is.EqualTo(10));
            var list = (IList<SkillEffectSnapshot>)before;
            Assert.Throws<System.NotSupportedException>(() => list.Clear());
            Assert.Throws<System.NotSupportedException>(() => list[0] = default);
        }

        [TestCase("id")]
        [TestCase("effect")]
        [TestCase("duplicate")]
        [TestCase("nan")]
        [TestCase("destroyed")]
        public void InvalidOwnedData_FailsWholeCaptureWithoutChangingInventory(string kind)
        {
            inventory.Acquire(CreateSkill("valid"), out _);
            var invalid = CreateSkill("invalid");
            inventory.Acquire(invalid, out _);
            inventory.TryCaptureEffects(out var before);
            if (kind == "destroyed") Object.DestroyImmediate(invalid);
            else
            {
                var serialized = new SerializedObject(invalid);
                var effects = serialized.FindProperty("levels").GetArrayElementAtIndex(0)
                    .FindPropertyRelative("effects");
                if (kind == "id") serialized.FindProperty("id").stringValue = " ";
                if (kind == "effect") effects.GetArrayElementAtIndex(0).FindPropertyRelative("effectId").stringValue = "";
                if (kind == "duplicate") effects.GetArrayElementAtIndex(1).FindPropertyRelative("effectId").stringValue = "shared";
                if (kind == "nan") effects.GetArrayElementAtIndex(0).FindPropertyRelative("value").floatValue = float.NaN;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            var calls = 0;
            inventory.Changed += () => calls++;
            var state = Random.state;
            Assert.That(inventory.TryCaptureEffects(out var failed), Is.False);
            Assert.That(failed, Is.Empty, "Do not expose the valid first slot as a partial result.");
            Assert.That(inventory.Count, Is.EqualTo(2));
            Assert.That(calls, Is.Zero);
            Assert.That(Random.state, Is.EqualTo(state));
            AssertEffect(before[2], 1, "invalid", 1, "shared", 10);
        }

        [Test]
        public void SuccessfulRepeatedReads_DoNotNotifyConsumeRandomOrChangePendingOffer()
        {
            for (var i = 0; i < SkillInventory.Capacity; i++)
                inventory.Acquire(CreateSkill("owned-" + i), out _);
            var offer = CreateSkill("offer");
            inventory.TryBeginReplacement(offer);
            var version = inventory.ReplacementRequestVersion;
            var calls = 0;
            inventory.Changed += () => calls++;
            var state = Random.state;
            Assert.That(inventory.TryCaptureEffects(out var first), Is.True);
            Assert.That(inventory.TryCaptureEffects(out var second), Is.True);
            Assert.That(second, Is.EqualTo(first));
            Assert.That(inventory.PendingReplacement, Is.SameAs(offer));
            Assert.That(inventory.ReplacementRequestVersion, Is.EqualTo(version));
            Assert.That(calls, Is.Zero);
            Assert.That(Random.state, Is.EqualTo(state));
        }

        private SkillDefinition CreateSkill(string id)
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            created.Add(skill);
            var serialized = new SerializedObject(skill);
            serialized.FindProperty("id").stringValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            for (var level = 1; level <= 5; level++) SetEffects(skill, level, level * 10);
            return skill;
        }

        private static void SetEffects(SkillDefinition skill, int level, float value)
        {
            var serialized = new SerializedObject(skill);
            var effects = serialized.FindProperty("levels").GetArrayElementAtIndex(level - 1)
                .FindPropertyRelative("effects");
            effects.arraySize = 2;
            effects.GetArrayElementAtIndex(0).FindPropertyRelative("effectId").stringValue = "shared";
            effects.GetArrayElementAtIndex(0).FindPropertyRelative("value").floatValue = value;
            effects.GetArrayElementAtIndex(1).FindPropertyRelative("effectId").stringValue = "other";
            effects.GetArrayElementAtIndex(1).FindPropertyRelative("value").floatValue = -level;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AssertEffect(SkillEffectSnapshot effect, int slot, string skill,
            int level, string id, float value)
        {
            Assert.That(effect.SlotIndex, Is.EqualTo(slot));
            Assert.That(effect.SkillId, Is.EqualTo(skill));
            Assert.That(effect.Level, Is.EqualTo(level));
            Assert.That(effect.EffectId, Is.EqualTo(id));
            Assert.That(effect.Value, Is.EqualTo(value));
        }
    }
}
