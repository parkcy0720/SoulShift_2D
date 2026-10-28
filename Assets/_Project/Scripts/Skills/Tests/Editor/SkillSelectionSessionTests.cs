using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Tests
{
    public sealed class SkillSelectionSessionTests
    {
        private readonly List<Object> created = new List<Object>();
        private SkillInventory inventory;
        private SkillSelectionSession session;
        private UnityEngine.Random.State randomState;

        [SetUp]
        public void SetUp()
        {
            randomState = UnityEngine.Random.state;
            var owner = new GameObject("Selection tests");
            created.Add(owner);
            inventory = owner.AddComponent<SkillInventory>();
            session = new SkillSelectionSession(inventory);
        }

        [TearDown]
        public void TearDown()
        {
            session.Dispose();
            for (var i = created.Count - 1; i >= 0; i--) Object.DestroyImmediate(created[i]);
            created.Clear();
            UnityEngine.Random.state = randomState;
        }

        [Test]
        public void NewChoice_AcquiresOnce_AndNotifiesAfterCompletion()
        {
            Begin(Skill("a"));
            int inventoryEvents = 0, selectionEvents = 0;
            inventory.Changed += () => inventoryEvents++;
            session.Changed += () => { selectionEvents++; Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed)); };
            var id = session.SessionId;
            Assert.That(session.TrySelect(id, 0, out var result, out var slot), Is.True);
            Assert.That(result, Is.EqualTo(SkillAcquisitionResult.Acquired));
            Assert.That(slot, Is.Zero);
            Assert.That(session.TrySelect(id, 0, out _, out _), Is.False);
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventoryEvents, Is.EqualTo(1));
            Assert.That(selectionEvents, Is.EqualTo(1));
        }

        [Test]
        public void OwnedSkill_LevelsUpInSameSlot_EvenWhenFull()
        {
            var owned = Fill();
            Begin(owned);
            Assert.That(session.TrySelect(session.SessionId, 0, out var result, out var slot), Is.True);
            Assert.That(result, Is.EqualTo(SkillAcquisitionResult.LeveledUp));
            Assert.That(slot, Is.Zero);
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(2));
            Assert.That(inventory.Count, Is.EqualTo(10));
        }

        [Test]
        public void FullInventory_OnlyChosenSlotReplaced_Once()
        {
            Fill();
            var offered = Skill("new");
            Begin(offered);
            var id = session.SessionId;
            Assert.That(session.TrySelect(id, 0, out var result, out _), Is.True);
            Assert.That(result, Is.EqualTo(SkillAcquisitionResult.ReplacementRequired));
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Assert.That(inventory.Slots[4].Definition.Id, Is.EqualTo("owned4"));
            Assert.That(session.TrySelect(id, 0, out _, out _), Is.False);
            Assert.That(session.TryConfirmReplacement(id, 4, out var old), Is.True);
            Assert.That(old.Definition.Id, Is.EqualTo("owned4"));
            Assert.That(inventory.Slots[4].Definition, Is.SameAs(offered));
            Assert.That(inventory.Slots[4].Level, Is.EqualTo(1));
            Assert.That(inventory.Slots[3].Definition.Id, Is.EqualTo("owned3"));
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(session.TryConfirmReplacement(id, 4, out _), Is.False);
        }

        [Test]
        public void CancelReplacement_PreservesAllSlots_WithoutInventoryEvent()
        {
            Fill();
            Begin(Skill("new"));
            var id = session.SessionId;
            session.TrySelect(id, 0, out _, out _);
            int events = 0;
            inventory.Changed += () => events++;
            Assert.That(session.TryCancelReplacement(id), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Cancelled));
            Assert.That(inventory.PendingReplacement, Is.Null);
            for (int i = 0; i < 10; i++) Assert.That(inventory.Slots[i].Definition.Id, Is.EqualTo("owned" + i));
            Assert.That(events, Is.Zero);
            Assert.That(session.TryCancelReplacement(id), Is.False);
        }

        [TestCase(-1)]
        [TestCase(10)]
        public void InvalidReplacementSlot_CanRetry(int slot)
        {
            Fill();
            Begin(Skill("new"));
            session.TrySelect(session.SessionId, 0, out _, out _);
            Assert.That(session.TryConfirmReplacement(session.SessionId, slot, out _), Is.False);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Assert.That(session.TryConfirmReplacement(session.SessionId, 0, out _), Is.True);
        }

        [TestCase(-1)]
        [TestCase(1)]
        public void InvalidCandidateIndex_DoesNotMutate(int index)
        {
            Begin(Skill("a"));
            Assert.That(session.TrySelect(session.SessionId, index, out _, out _), Is.False);
            Assert.That(inventory.Count, Is.Zero);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing));
        }

        [Test]
        public void NewPossession_InvalidatesOldScreen_AndClearsOnlyPendingOffer()
        {
            Fill();
            Begin(Skill("a"));
            var oldId = session.SessionId;
            session.TrySelect(oldId, 0, out _, out _);
            Begin(Skill("b"));
            Assert.That(inventory.PendingReplacement, Is.Null);
            Assert.That(session.TrySelect(oldId, 0, out _, out _), Is.False);
            Assert.That(session.TryCancelReplacement(oldId), Is.False);
            Assert.That(session.TryConfirmReplacement(oldId, 0, out _), Is.False);
            Assert.That(inventory.Count, Is.EqualTo(10));
        }

        [Test]
        public void MaxLevel_HoldsWithoutAutoCompletion_AndAllowsAnotherCandidate()
        {
            var max = Skill("max");
            inventory.TryStore(max, 5, out _);
            Begin(max, Skill("other"));
            Assert.That(session.TrySelect(session.SessionId, 0, out var result, out _), Is.True);
            Assert.That(result, Is.EqualTo(SkillAcquisitionResult.MaxLevelPolicyRequired));
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.MaxLevelPolicyRequired));
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(session.TrySelect(session.SessionId, 1, out _, out _), Is.True);
            Assert.That(inventory.Count, Is.EqualTo(2));
        }

        [Test]
        public void EmptyCandidates_RequirePolicy_WithoutRandomConsumption()
        {
            var random = UnityEngine.Random.state;
            Begin();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.EmptyCandidatesPolicyRequired));
            Assert.That(session.LookupResult, Is.EqualTo(SkillCandidateLookupResult.Success));
            Assert.That(session.TrySelect(session.SessionId, 0, out _, out _), Is.False);
            Assert.That(UnityEngine.Random.state, Is.EqualTo(random));
        }

        [Test]
        public void LookupFailures_AreExposed_WithoutFallback()
        {
            var catalog = Catalog(Skill("a"));
            session.TryBegin("missing", catalog);
            Assert.That(session.LookupResult, Is.EqualTo(SkillCandidateLookupResult.BodyNotConfigured));
            session.TryBegin(" ", catalog);
            Assert.That(session.LookupResult, Is.EqualTo(SkillCandidateLookupResult.InvalidBodyId));
            session.TryBegin("knight", null);
            Assert.That(session.LookupResult, Is.EqualTo(SkillCandidateLookupResult.InvalidConfiguration));
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.LookupFailed));
            Assert.That(session.Candidates, Is.Empty);
            Assert.That(inventory.Count, Is.Zero);
        }

        [Test]
        public void DefinitionBecomesInvalid_RejectsChoiceWithoutCompleting()
        {
            var skill = Skill("a");
            Begin(skill);
            SetId(skill, "");
            Assert.That(session.TrySelect(session.SessionId, 0, out _, out _), Is.False);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing));
            Assert.That(inventory.Count, Is.Zero);
        }

        [Test]
        public void ExternalInventoryMutation_InvalidatesPendingScreen()
        {
            Fill();
            Begin(Skill("a"));
            session.TrySelect(session.SessionId, 0, out _, out _);
            inventory.TryLoseRandomSkill(out _, out _);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Invalidated));
            Assert.That(session.TryConfirmReplacement(session.SessionId, 0, out _), Is.False);
            Assert.That(inventory.Count, Is.EqualTo(9));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Reset_InvalidatesOldInput_EvenWithEmptyInventory(bool full)
        {
            if (full) Fill();
            Begin(Skill("a"));
            var id = session.SessionId;
            if (full) session.TrySelect(id, 0, out _, out _);
            Assert.That(session.TryResetForNewRun(), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Idle));
            Assert.That(session.Candidates, Is.Empty);
            Assert.That(inventory.Count, Is.Zero);
            Assert.That(inventory.PendingReplacement, Is.Null);
            Assert.That(session.TrySelect(id, 0, out _, out _), Is.False);
            Assert.That(session.TryConfirmReplacement(id, 0, out _), Is.False);
        }

        [Test]
        public void ForeignReplacement_IsNotOverwrittenOrCancelled()
        {
            Fill();
            var foreign = Skill("foreign");
            inventory.TryBeginReplacement(foreign);
            Assert.That(session.TryBegin("knight", Catalog(Skill("a"))), Is.False);
            session.Dispose();
            Assert.That(inventory.PendingReplacement, Is.SameAs(foreign));
        }

        [Test]
        public void ExternallyCancelledAndReplacedOffer_CannotBeConfirmedByOldSession()
        {
            Fill();
            Begin(Skill("a"));
            session.TrySelect(session.SessionId, 0, out _, out _);
            inventory.CancelReplacement();
            var foreign = Skill("foreign");
            inventory.TryBeginReplacement(foreign);
            Assert.That(session.TryConfirmReplacement(session.SessionId, 0, out _), Is.False);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Invalidated));
            Assert.That(inventory.PendingReplacement, Is.SameAs(foreign));
        }

        [TestCase("confirm")]
        [TestCase("cancel")]
        [TestCase("dispose")]
        [TestCase("invalidate")]
        [TestCase("begin")]
        public void SameSkillReplacementRecreatedExternally_PreservesForeignRequest(string command)
        {
            Fill();
            var offered = Skill("a");
            Begin(offered);
            var id = session.SessionId;
            Assert.That(session.TrySelect(id, 0, out _, out _), Is.True);
            var oldVersion = inventory.ReplacementRequestVersion;
            inventory.CancelReplacement();
            Assert.That(inventory.TryBeginReplacement(offered), Is.True);
            var foreignVersion = inventory.ReplacementRequestVersion;
            Assert.That(foreignVersion, Is.GreaterThan(oldVersion));
            int inventoryEvents = 0;
            inventory.Changed += () => inventoryEvents++;

            switch (command)
            {
                case "confirm":
                    Assert.That(session.TryConfirmReplacement(id, 0, out var removed), Is.False);
                    Assert.That(removed.IsEmpty, Is.True);
                    Assert.That(session.State, Is.EqualTo(SkillSelectionState.Invalidated));
                    break;
                case "cancel":
                    Assert.That(session.TryCancelReplacement(id), Is.False);
                    Assert.That(session.State, Is.EqualTo(SkillSelectionState.Invalidated));
                    break;
                case "dispose": session.Dispose(); break;
                case "invalidate": Assert.That(session.TryInvalidate(id), Is.True); break;
                case "begin": Assert.That(session.TryBegin("knight", Catalog(offered)), Is.False); break;
            }

            Assert.That(inventory.PendingReplacement, Is.SameAs(offered));
            Assert.That(inventory.ReplacementRequestVersion, Is.EqualTo(foreignVersion));
            Assert.That(inventoryEvents, Is.Zero);
            Assert.That(inventory.Count, Is.EqualTo(10));
            for (int i = 0; i < 10; i++)
            {
                Assert.That(inventory.Slots[i].Definition.Id, Is.EqualTo("owned" + i));
                Assert.That(inventory.Slots[i].Level, Is.EqualTo(1));
            }
            // The owner of the new request can still complete it.
            Assert.That(inventory.TryConfirmReplacement(0, out _), Is.True);
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(offered));
        }

        [Test]
        public void ReplacementVersion_IsNotReusedAfterNewRunReset()
        {
            Fill();
            var offered = Skill("a");
            Assert.That(inventory.TryBeginReplacement(offered), Is.True);
            var oldVersion = inventory.ReplacementRequestVersion;
            inventory.ResetInventory();
            Fill();
            Assert.That(inventory.TryBeginReplacement(offered), Is.True);
            Assert.That(inventory.ReplacementRequestVersion, Is.GreaterThan(oldVersion));
        }

        [Test]
        public void InventoryNotification_CannotReenterSelectionOrReset()
        {
            Begin(Skill("a"));
            inventory.Changed += () =>
            {
                Assert.That(session.TrySelect(session.SessionId, 0, out _, out _), Is.False);
                Assert.That(session.TryBegin("knight", null), Is.False);
                Assert.That(session.TryResetForNewRun(), Is.False);
            };
            Assert.That(session.TrySelect(session.SessionId, 0, out _, out _), Is.True);
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed));
        }

        [Test]
        public void Dispose_UnsubscribesAndRejectsCommands()
        {
            Begin(Skill("a"));
            int events = 0;
            session.Changed += () => events++;
            session.Dispose();
            inventory.TryStore(Skill("external"), 1, out _);
            Assert.That(events, Is.Zero);
            Assert.That(session.TryBegin("knight", null), Is.False);
            Assert.That(session.TrySelect(session.SessionId, 0, out _, out _), Is.False);
            Assert.That(session.TryResetForNewRun(), Is.False);
        }

        [Test]
        public void OwnerStateInvalidation_RejectsChoiceWithEmptyInventory()
        {
            Begin(Skill("a"));
            var id = session.SessionId;
            Assert.That(session.TryInvalidate(id), Is.True);
            Assert.That(session.TryInvalidate(id), Is.False);
            Assert.That(session.TrySelect(id, 0, out _, out _), Is.False);
            Assert.That(inventory.Count, Is.Zero);
        }

        private void Begin(params SkillDefinition[] skills)
        {
            Assert.That(session.TryBegin("knight", Catalog(skills)), Is.True);
        }

        private SkillDefinition Fill()
        {
            SkillDefinition first = null;
            for (int i = 0; i < 10; i++)
            {
                var skill = Skill("owned" + i);
                inventory.TryStore(skill, 1, out _);
                if (i == 0) first = skill;
            }
            return first;
        }

        private SkillDefinition Skill(string id)
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            created.Add(skill);
            SetId(skill, id);
            return skill;
        }

        private static void SetId(SkillDefinition skill, string id)
        {
            typeof(SkillDefinition).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(skill, id);
        }

        private BodySkillCandidateCatalog Catalog(params SkillDefinition[] skills)
        {
            var catalog = ScriptableObject.CreateInstance<BodySkillCandidateCatalog>();
            created.Add(catalog);
            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("bodies");
            entries.arraySize = 1;
            var entry = entries.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("bodyId").stringValue = "knight";
            var candidates = entry.FindPropertyRelative("candidates");
            candidates.arraySize = skills.Length;
            for (int i = 0; i < skills.Length; i++) candidates.GetArrayElementAtIndex(i).objectReferenceValue = skills[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }
    }
}
