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
        [TestCase(SkillDefinition.MaxLevel + 1)]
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
        public void Definition_MapsTenLevels_AndRejectsInvalidEffectId()
        {
            var skill = CreateSkill("test-a");
            var serialized = new SerializedObject(skill);
            var levels = serialized.FindProperty("levels");
            Assert.That(levels.arraySize, Is.EqualTo(SkillDefinition.MaxLevel));
            for (var i = 0; i < SkillDefinition.MaxLevel; i++)
            {
                var effects = levels.GetArrayElementAtIndex(i).FindPropertyRelative("effects");
                effects.arraySize = 1;
                effects.GetArrayElementAtIndex(0).FindPropertyRelative("effectId").stringValue = "test-effect";
                effects.GetArrayElementAtIndex(0).FindPropertyRelative("value").floatValue = i + 1;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            for (var level = 1; level <= SkillDefinition.MaxLevel; level++)
            {
                Assert.That(skill.TryGetLevelData(level, out var data), Is.True);
                Assert.That(data.Effects[0].Value, Is.EqualTo(level));
            }
            Assert.That(skill.TryGetLevelData(0, out _), Is.False);
            Assert.That(skill.TryGetLevelData(SkillDefinition.MaxLevel + 1, out _), Is.False);
            levels.GetArrayElementAtIndex(0).FindPropertyRelative("effects")
                .GetArrayElementAtIndex(0).FindPropertyRelative("effectId").stringValue = "";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(inventory.TryStore(skill, 1, out _), Is.False);
        }

        [Test]
        public void Acquire_NewSkillStartsAtLevelOne_AndNotifiesCommittedStateOnce()
        {
            var skill = CreateSkill("new");
            var calls = 0;
            inventory.Changed += () =>
            {
                calls++;
                Assert.That(inventory.Count, Is.EqualTo(1));
                Assert.That(inventory.Slots[0].Definition, Is.SameAs(skill));
                Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
            };
            Assert.That(inventory.Acquire(skill, out var index), Is.EqualTo(SkillAcquisitionResult.Acquired));
            Assert.That(index, Is.Zero);
            Assert.That(calls, Is.EqualTo(1));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void Acquire_OwnedIdLevelsUpInSameSlot_EvenWithFullInventory(int level)
        {
            for (var i = 0; i < SkillInventory.Capacity; i++)
                inventory.TryStore(CreateSkill($"test-{i}"), i == 6 ? level : 1, out _);
            var original = inventory.Slots[6];
            var calls = 0;
            inventory.Changed += () => calls++;
            // Different asset, same stable ID: preserve the original definition.
            var result = inventory.Acquire(CreateSkill("test-6"), out var index);
            Assert.That(result, Is.EqualTo(SkillAcquisitionResult.LeveledUp));
            Assert.That(index, Is.EqualTo(6));
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(inventory.Slots[6].Definition, Is.SameAs(original.Definition));
            Assert.That(inventory.Slots[6].Level, Is.EqualTo(level + 1));
            Assert.That(original.Level, Is.EqualTo(level));
            Assert.That(calls, Is.EqualTo(1));
            for (var i = 0; i < SkillInventory.Capacity; i++)
                if (i != 6) Assert.That(inventory.Slots[i].Level, Is.EqualTo(1));
        }

        [Test]
        public void Acquire_FullInventoryRequestsReplacement_WithoutMutationOrNotification()
        {
            for (var i = 0; i < SkillInventory.Capacity; i++)
                inventory.TryStore(CreateSkill($"test-{i}"), 1, out _);
            var before = new List<SkillSlot>(inventory.Slots);
            var calls = 0;
            inventory.Changed += () => calls++;
            Assert.That(inventory.Acquire(CreateSkill("new"), out var index),
                Is.EqualTo(SkillAcquisitionResult.ReplacementRequired));
            Assert.That(index, Is.EqualTo(-1));
            Assert.That(inventory.Slots, Is.EqualTo(before));
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(calls, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Acquire_MaxLevelRequestsPolicy_WithoutMutationOrNotification(bool full)
        {
            var skill = CreateSkill("max");
            inventory.TryStore(skill, SkillDefinition.MaxLevel, out _);
            if (full)
                for (var i = 1; i < SkillInventory.Capacity; i++)
                    inventory.TryStore(CreateSkill($"test-{i}"), 1, out _);
            var before = new List<SkillSlot>(inventory.Slots);
            var count = inventory.Count;
            var calls = 0;
            inventory.Changed += () => calls++;
            Assert.That(inventory.Acquire(skill, out var index),
                Is.EqualTo(SkillAcquisitionResult.MaxLevelPolicyRequired));
            Assert.That(index, Is.Zero);
            Assert.That(inventory.Slots, Is.EqualTo(before));
            Assert.That(inventory.Count, Is.EqualTo(count));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void Acquire_InvalidDefinitionsLeaveExistingSkillsUntouched()
        {
            inventory.Acquire(CreateSkill("owned"), out _);
            var invalidEffects = CreateSkill("invalid-effects");
            var serialized = new SerializedObject(invalidEffects);
            var effects = serialized.FindProperty("levels").GetArrayElementAtIndex(0)
                .FindPropertyRelative("effects");
            effects.arraySize = 1; // Empty effect ID is invalid.
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var calls = 0;
            inventory.Changed += () => calls++;
            foreach (var invalid in new[] { null, CreateSkill(" "), invalidEffects })
            {
                Assert.That(inventory.Acquire(invalid, out var index),
                    Is.EqualTo(SkillAcquisitionResult.InvalidDefinition));
                Assert.That(index, Is.EqualTo(-1));
            }
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Definition.Id, Is.EqualTo("owned"));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void Acquire_InvalidOwnedDefinitionCannotBeUpgradedBySameIdAsset()
        {
            var skill = CreateSkill("owned");
            inventory.Acquire(skill, out _);
            var serialized = new SerializedObject(skill);
            var effects = serialized.FindProperty("levels").GetArrayElementAtIndex(1)
                .FindPropertyRelative("effects");
            effects.arraySize = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var calls = 0;
            inventory.Changed += () => calls++;
            Assert.That(inventory.Acquire(CreateSkill("owned"), out var index),
                Is.EqualTo(SkillAcquisitionResult.InvalidDefinition));
            Assert.That(index, Is.EqualTo(-1));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(skill));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void Acquire_LevelUpIsLocalToRun_AndResetAllowsFreshAcquisition()
        {
            var skill = CreateSkill("shared");
            var owner = new GameObject("OtherRun");
            created.Add(owner);
            var other = owner.AddComponent<SkillInventory>();
            inventory.Acquire(skill, out _);
            other.Acquire(skill, out _);
            inventory.Acquire(skill, out _);
            Assert.That(other.Slots[0].Level, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(2));
            inventory.ResetInventory();
            Assert.That(inventory.Acquire(skill, out var index), Is.EqualTo(SkillAcquisitionResult.Acquired));
            Assert.That(index, Is.Zero);
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
        }

        [Test]
        public void LoseRandom_EmptyInventoryDoesNotNotifyOrUseRandom()
        {
            var state = Random.state;
            var calls = 0;
            inventory.Changed += () => calls++;
            Assert.That(inventory.TryLoseRandomSkill(out var index, out var lost), Is.False);
            Assert.That(index, Is.EqualTo(-1));
            Assert.That(lost.IsEmpty, Is.True);
            Assert.That(lost.Level, Is.Zero);
            Assert.That(inventory.Count, Is.Zero);
            Assert.That(calls, Is.Zero);
            Assert.That(Random.state, Is.EqualTo(state));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        public void LoseRandom_OnlySkillIsRemovedEntirely_AndCanBeReacquired(int level)
        {
            var state = Random.state;
            try
            {
                var skill = CreateSkill("lost");
                inventory.TryStore(skill, level, out _);
                var calls = 0;
                System.Action onChanged = () =>
                {
                    calls++;
                    Assert.That(inventory.Count, Is.Zero);
                    Assert.That(inventory.Slots[0].IsEmpty, Is.True);
                    Assert.That(inventory.FindSlotIndex("lost"), Is.EqualTo(-1));
                };
                inventory.Changed += onChanged;
                Assert.That(inventory.TryLoseRandomSkill(out var index, out var lost), Is.True);
                Assert.That(index, Is.Zero);
                Assert.That(lost.Definition, Is.SameAs(skill));
                Assert.That(lost.Level, Is.EqualTo(level));
                Assert.That(calls, Is.EqualTo(1));
                inventory.Changed -= onChanged;
                Assert.That(inventory.TryLoseRandomSkill(out _, out _), Is.False);
                Assert.That(inventory.Acquire(skill, out index), Is.EqualTo(SkillAcquisitionResult.Acquired));
                Assert.That(index, Is.Zero);
                Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
                Assert.That(lost.Level, Is.EqualTo(level));
            }
            finally { Random.state = state; }
        }

        [Test]
        public void LoseRandom_RepeatedLossHandlesHoles_PreservesOtherSlots_AndAllowsRefill()
        {
            var state = Random.state;
            try
            {
                Random.InitState(426);
                for (var i = 0; i < SkillInventory.Capacity; i++)
                    inventory.TryStore(CreateSkill($"test-{i}"), i % 5 + 1, out _);
                var calls = 0;
                inventory.Changed += () => calls++;
                var removed = new HashSet<int>();
                for (var remaining = SkillInventory.Capacity; remaining > 0; remaining--)
                {
                    var before = new List<SkillSlot>(inventory.Slots);
                    Assert.That(inventory.TryLoseRandomSkill(out var index, out var lost), Is.True);
                    Assert.That(removed.Add(index), Is.True, "An empty slot must never be selected.");
                    Assert.That(lost, Is.EqualTo(before[index]));
                    Assert.That(inventory.Slots[index].IsEmpty, Is.True);
                    Assert.That(inventory.Slots[index].Level, Is.Zero);
                    Assert.That(inventory.Count, Is.EqualTo(remaining - 1));
                    Assert.That(inventory.IsFull, Is.False);
                    for (var i = 0; i < SkillInventory.Capacity; i++)
                        if (i != index) Assert.That(inventory.Slots[i], Is.EqualTo(before[i]));
                }
                Assert.That(calls, Is.EqualTo(10));
                Assert.That(inventory.TryLoseRandomSkill(out _, out _), Is.False);
                Assert.That(calls, Is.EqualTo(10));
                for (var i = 0; i < SkillInventory.Capacity; i++)
                {
                    Assert.That(inventory.Acquire(CreateSkill($"refill-{i}"), out var index),
                        Is.EqualTo(SkillAcquisitionResult.Acquired));
                    Assert.That(index, Is.EqualTo(i));
                }
                Assert.That(inventory.IsFull, Is.True);
                inventory.ResetInventory();
                Assert.That(inventory.TryLoseRandomSkill(out _, out _), Is.False);
            }
            finally { Random.state = state; }
        }

        [Test]
        public void Replacement_ConfirmReplacesOnlySelectedSlot_AtLevelOne_AndNotifiesCommittedState()
        {
            FillForReplacement();
            var before = new List<SkillSlot>(inventory.Slots);
            var offered = CreateSkill("offered");
            var calls = 0;
            inventory.Changed += () =>
            {
                calls++;
                Assert.That(inventory.PendingReplacement, Is.Null);
                Assert.That(inventory.Count, Is.EqualTo(10));
                Assert.That(inventory.Slots[6].Definition, Is.SameAs(offered));
                Assert.That(inventory.Slots[6].Level, Is.EqualTo(1));
            };
            Assert.That(inventory.Acquire(offered, out _), Is.EqualTo(SkillAcquisitionResult.ReplacementRequired));
            Assert.That(inventory.TryBeginReplacement(offered), Is.True);
            Assert.That(inventory.PendingReplacement, Is.SameAs(offered));
            Assert.That(inventory.Slots, Is.EqualTo(before));
            Assert.That(calls, Is.Zero);
            Assert.That(inventory.TryConfirmReplacement(6, out var removed), Is.True);
            Assert.That(removed, Is.EqualTo(before[6]));
            Assert.That(inventory.FindSlotIndex(removed.Definition.Id), Is.EqualTo(-1));
            Assert.That(inventory.FindSlotIndex(offered.Id), Is.EqualTo(6));
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(inventory.IsFull, Is.True);
            for (var i = 0; i < SkillInventory.Capacity; i++)
                if (i != 6) Assert.That(inventory.Slots[i], Is.EqualTo(before[i]));
            Assert.That(inventory.TryConfirmReplacement(6, out removed), Is.False);
            Assert.That(removed.IsEmpty, Is.True);
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void Replacement_CancelPreservesAllSlots_AndCannotConfirmCancelledOffer()
        {
            FillForReplacement();
            var before = new List<SkillSlot>(inventory.Slots);
            var calls = 0;
            inventory.Changed += () => calls++;
            var offered = CreateSkill("offered");
            Assert.That(inventory.TryBeginReplacement(offered), Is.True);
            inventory.CancelReplacement();
            inventory.CancelReplacement();
            Assert.That(inventory.PendingReplacement, Is.Null);
            Assert.That(inventory.TryConfirmReplacement(0, out var removed), Is.False);
            Assert.That(removed.IsEmpty, Is.True);
            Assert.That(inventory.Slots, Is.EqualTo(before));
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(calls, Is.Zero);
            Assert.That(inventory.TryBeginReplacement(offered), Is.True);
        }

        [TestCase(-1)]
        [TestCase(10)]
        public void Replacement_InvalidIndexPreservesPendingOffer_AndAllowsRetry(int index)
        {
            FillForReplacement();
            var offered = CreateSkill("offered");
            inventory.TryBeginReplacement(offered);
            var before = new List<SkillSlot>(inventory.Slots);
            var calls = 0;
            inventory.Changed += () => calls++;
            Assert.That(inventory.TryConfirmReplacement(index, out var removed), Is.False);
            Assert.That(removed.IsEmpty, Is.True);
            Assert.That(inventory.PendingReplacement, Is.SameAs(offered));
            Assert.That(inventory.Slots, Is.EqualTo(before));
            Assert.That(calls, Is.Zero);
            Assert.That(inventory.TryConfirmReplacement(0, out _), Is.True);
        }

        [Test]
        public void Replacement_RequiresFullInventory_AndUnownedValidDefinition()
        {
            var offered = CreateSkill("offered");
            Assert.That(inventory.TryBeginReplacement(offered), Is.False);
            FillForReplacement();
            var before = new List<SkillSlot>(inventory.Slots);
            var invalidEffects = CreateSkill("invalid-effects");
            var serialized = new SerializedObject(invalidEffects);
            serialized.FindProperty("levels").GetArrayElementAtIndex(0)
                .FindPropertyRelative("effects").arraySize = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var calls = 0;
            inventory.Changed += () => calls++;
            foreach (var invalid in new[] { null, CreateSkill(" "), invalidEffects, CreateSkill("replace-0") })
                Assert.That(inventory.TryBeginReplacement(invalid), Is.False);
            Assert.That(inventory.PendingReplacement, Is.Null);
            Assert.That(inventory.TryConfirmReplacement(0, out _), Is.False);
            Assert.That(inventory.Slots, Is.EqualTo(before));
            Assert.That(calls, Is.Zero);
            Assert.That(inventory.TryBeginReplacement(offered), Is.True);
            Assert.That(inventory.TryBeginReplacement(CreateSkill("another")), Is.False);
            Assert.That(inventory.PendingReplacement, Is.SameAs(offered));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Replacement_RevalidatesOfferAtConfirmation(bool duplicateId)
        {
            FillForReplacement();
            var offered = CreateSkill("offered");
            inventory.TryBeginReplacement(offered);
            var serialized = new SerializedObject(offered);
            serialized.FindProperty("id").stringValue = duplicateId ? "replace-0" : " ";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var before = new List<SkillSlot>(inventory.Slots);
            var calls = 0;
            inventory.Changed += () => calls++;
            Assert.That(inventory.TryConfirmReplacement(0, out var removed), Is.False);
            Assert.That(removed.IsEmpty, Is.True);
            Assert.That(inventory.Slots, Is.EqualTo(before));
            Assert.That(calls, Is.Zero);
            inventory.CancelReplacement();
            Assert.That(inventory.PendingReplacement, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Replacement_InventoryMutationInvalidatesOffer_BeforeNotification(bool reset)
        {
            FillForReplacement();
            inventory.TryBeginReplacement(CreateSkill("offered"));
            inventory.Changed += () => Assert.That(inventory.PendingReplacement, Is.Null);
            if (reset) inventory.ResetInventory();
            else inventory.Acquire(inventory.Slots[0].Definition, out _);
            var before = new List<SkillSlot>(inventory.Slots);
            Assert.That(inventory.TryConfirmReplacement(0, out _), Is.False);
            Assert.That(inventory.Slots, Is.EqualTo(before));
        }

        [Test]
        public void Replacement_LossInvalidatesOffer_AndNewSkillCanUseVacancy()
        {
            var state = Random.state;
            try
            {
                FillForReplacement();
                var offered = CreateSkill("offered");
                inventory.TryBeginReplacement(offered);
                Assert.That(inventory.TryLoseRandomSkill(out var index, out _), Is.True);
                Assert.That(inventory.PendingReplacement, Is.Null);
                Assert.That(inventory.TryConfirmReplacement(0, out _), Is.False);
                Assert.That(inventory.Count, Is.EqualTo(9));
                Assert.That(inventory.Acquire(offered, out var acquired), Is.EqualTo(SkillAcquisitionResult.Acquired));
                Assert.That(acquired, Is.EqualTo(index));
                Assert.That(inventory.Count, Is.EqualTo(10));
            }
            finally { Random.state = state; }
        }

        private void FillForReplacement()
        {
            for (var i = 0; i < SkillInventory.Capacity; i++)
                Assert.That(inventory.TryStore(CreateSkill($"replace-{i}"), i % 5 + 1, out _), Is.True);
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
