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

        // 2026-12-04: 가득 찬 채 빙의하면 선택창 전에 버릴지 먼저 묻는다(빙의 경로가 promptDiscardWhenFull을 켠다).
        [Test]
        public void FullInventory_WithPromptOption_StartsWithDiscardPrompt_OtherwiseChoosing()
        {
            Fill();
            Assert.That(session.TryBegin("knight", Catalog(new[] { Skill("new") })), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing), "옵션이 꺼져 있으면 기존 흐름이다.");
            Assert.That(session.TryBegin("knight", Catalog(new[] { Skill("new") }), true), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.DiscardPromptRequired));
        }

        [Test]
        public void NotFullOrOnlyOwnedCandidates_SkipDiscardPrompt()
        {
            Assert.That(session.TryBegin("knight", Catalog(new[] { Skill("new") }), true), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing), "빈 칸이 있으면 묻지 않는다.");
            var owned = Fill();
            Assert.That(session.TryBegin("knight", Catalog(new[] { owned }), true), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing), "이미 가진 스킬만 후보면 칸이 필요 없어 묻지 않는다.");
        }

        [Test]
        public void DiscardPrompt_Discard_FreesSlot_ThenChoosingAcquiresIntoIt()
        {
            Fill();
            var offered = Skill("new");
            Assert.That(session.TryBegin("knight", Catalog(new[] { offered }), true), Is.True);
            var id = session.SessionId;
            Assert.That(session.TrySelect(id, 0, out _, out _), Is.False, "확인 전에는 선택할 수 없다.");
            Assert.That(session.TryDiscardForSelection(id, 4, out var removed), Is.True);
            Assert.That(removed.Definition.Id, Is.EqualTo("owned4"));
            Assert.That(inventory.Count, Is.EqualTo(9));
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing));
            Assert.That(session.SessionId, Is.EqualTo(id));
            Assert.That(session.TrySelect(id, 0, out var result, out var slot), Is.True);
            Assert.That(result, Is.EqualTo(SkillAcquisitionResult.Acquired));
            Assert.That(slot, Is.EqualTo(4));
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(session.TryDiscardForSelection(id, 3, out _), Is.False, "한 번 넘어가면 다시 버릴 수 없다.");
        }

        [Test]
        public void DiscardPrompt_Cancel_KeepsAllSlots_AndEndsSelection()
        {
            Fill();
            Assert.That(session.TryBegin("knight", Catalog(new[] { Skill("new") }), true), Is.True);
            var id = session.SessionId;
            Assert.That(session.TryCancelDiscardPrompt(id), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Cancelled));
            Assert.That(inventory.Count, Is.EqualTo(10));
            for (int i = 0; i < 10; i++) Assert.That(inventory.Slots[i].Definition.Id, Is.EqualTo("owned" + i));
            Assert.That(session.TrySelect(id, 0, out _, out _), Is.False);
            Assert.That(session.TryCancelDiscardPrompt(id), Is.False);
        }

        [TestCase(-1)]
        [TestCase(10)]
        public void DiscardPrompt_InvalidSlot_CanRetry(int slot)
        {
            Fill();
            Assert.That(session.TryBegin("knight", Catalog(new[] { Skill("new") }), true), Is.True);
            Assert.That(session.TryDiscardForSelection(session.SessionId, slot, out _), Is.False);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.DiscardPromptRequired));
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(session.TryDiscardForSelection(session.SessionId, 0, out _), Is.True);
        }

        [Test]
        public void DiscardPrompt_StaleId_IsRejected_AndExternalInventoryChangeInvalidates()
        {
            Fill();
            Assert.That(session.TryBegin("knight", Catalog(new[] { Skill("new") }), true), Is.True);
            var stale = session.SessionId;
            Assert.That(session.TryBegin("knight", Catalog(new[] { Skill("new") }), true), Is.True);
            Assert.That(session.TryDiscardForSelection(stale, 0, out _), Is.False);
            Assert.That(session.TryCancelDiscardPrompt(stale), Is.False);
            Assert.That(inventory.TryLoseRandomSkill(out _, out _), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Invalidated));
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
        public void MaxLevel_IsExcluded_AndRemainingIndexSelectsOtherCandidate()
        {
            var max = Skill("max");
            var other = Skill("other");
            inventory.TryStore(max, SkillDefinition.MaxLevel, out _);
            Begin(max, other);
            Assert.That(session.Candidates, Is.EqualTo(new[] { other }));
            Assert.That(session.TrySelect(session.SessionId, 1, out _, out _), Is.False);
            Assert.That(session.TrySelect(session.SessionId, 0, out _, out _), Is.True);
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(SkillDefinition.MaxLevel));
            Assert.That(inventory.Slots[1].Definition, Is.SameAs(other));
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

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ThreeSkillPool_FiltersMaxLevelAndPreservesOrder(int maxCount)
        {
            var skills = new[] { Skill("a"), Skill("b"), Skill("c") };
            for (int i = 0; i < maxCount; i++) inventory.TryStore(skills[i], SkillDefinition.MaxLevel, out _);
            var beforeRandom = UnityEngine.Random.state;
            Begin(skills);
            Assert.That(session.Candidates.Count, Is.EqualTo(3 - maxCount));
            for (int i = 0; i < session.Candidates.Count; i++)
                Assert.That(session.Candidates[i], Is.SameAs(skills[maxCount + i]));
            Assert.That(session.HasCoinReward, Is.EqualTo(maxCount == 3));
            Assert.That(UnityEngine.Random.state, Is.EqualTo(beforeRandom));
            Assert.That(inventory.Count, Is.EqualTo(maxCount));
        }

        [Test]
        public void LevelNine_RemainsSelectable_AndReachesTenInSameSlot()
        {
            var skill = Skill("a");
            inventory.TryStore(skill, SkillDefinition.MaxLevel - 1, out _);
            Begin(skill);
            Assert.That(session.HasCoinReward, Is.False);
            Assert.That(session.TrySelect(session.SessionId, 0, out var result, out var index), Is.True);
            Assert.That(result, Is.EqualTo(SkillAcquisitionResult.LeveledUp));
            Assert.That(index, Is.Zero);
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(SkillDefinition.MaxLevel));
        }

        [Test]
        public void MaxLevelFilter_UsesOwnedIdAcrossDifferentDefinitionReferences()
        {
            inventory.TryStore(Skill("a"), SkillDefinition.MaxLevel, out _);
            Begin(Skill("a"));
            Assert.That(session.Candidates, Is.Empty);
            Assert.That(session.HasCoinReward, Is.True);
        }

        [Test]
        public void CoinReward_CompletesAndPaysOnce_WithoutInventoryMutation()
        {
            BeginExhausted();
            var wallet = Wallet();
            var id = session.SessionId;
            var events = 0;
            session.Changed += () => events++;
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed));
            Assert.That(session.HasCoinReward, Is.False);
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.False);
            Assert.That(session.TrySelect(id, 0, out _, out _), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(10));
            Assert.That(events, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(SkillDefinition.MaxLevel));
        }

        [Test]
        public void MissingWalletOrOverflow_PreservesOfferForRetry()
        {
            BeginExhausted();
            var wallet = Wallet();
            wallet.TryAdd(int.MaxValue - 9);
            var id = session.SessionId;
            var events = 0;
            session.Changed += () => events++;
            Assert.That(session.TrySelectCoinReward(id, null), Is.False);
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.False);
            Assert.That(session.HasCoinReward, Is.True);
            Assert.That(events, Is.Zero);
            Assert.That(wallet.Balance, Is.EqualTo(int.MaxValue - 9));
            wallet.ResetForNewRun();
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(10));
        }

        [Test]
        public void DefaultCoinReward_IsTen()
        {
            Assert.That(SkillSelectionSession.DefaultCoinReward, Is.EqualTo(10));
            Assert.That(session.EmptyCandidateCoinReward, Is.EqualTo(10));
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(5)]
        public void CancelSelection_GivesUpOnlyThisOffer_KeepsSkillsAndPaysNothing(int count)
        {
            var pool = new SkillDefinition[count];
            for (int i = 0; i < count; i++) pool[i] = Skill("c" + i);
            var owned = Skill("owned");
            inventory.TryStore(owned, 4, out _);
            Begin(pool);
            var wallet = Wallet();
            var id = session.SessionId;
            var events = 0;
            session.Changed += () => events++;
            Assert.That(session.Candidates.Count, Is.EqualTo(count));
            Assert.That(session.TryCancelSelection(id), Is.True);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Cancelled));
            Assert.That(events, Is.EqualTo(1));
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(owned));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(4));
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(session.HasCoinReward, Is.False);
            // 같은 세션에서는 다시 선택·취소할 수 없다(같은 빙의에서 선택창 재개방 없음).
            Assert.That(session.TrySelect(id, 0, out _, out _), Is.False);
            Assert.That(session.TryCancelSelection(id), Is.False);
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.False);
            Assert.That(events, Is.EqualTo(1));
        }

        [Test]
        public void CancelSelection_RejectsStaleIdCoinOnlyReplacementAndLookupFailure()
        {
            // 코인만 있는 화면은 취소할 수 없다(AD-SK01).
            BeginExhausted();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.EmptyCandidatesPolicyRequired));
            Assert.That(session.TryCancelSelection(session.SessionId), Is.False);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.EmptyCandidatesPolicyRequired));
            Assert.That(session.HasCoinReward, Is.True);

            // 오래된 세션 ID는 새 선택을 취소하지 못한다.
            var staleId = session.SessionId;
            Begin(Skill("fresh"));
            Assert.That(session.TryCancelSelection(staleId), Is.False);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing));
        }

        [Test]
        public void CancelSelection_DoesNotAffectReplacementCancel_AndNewPossessionOffersAgain()
        {
            var first = Skill("first");
            Begin(first);
            Assert.That(session.TryCancelSelection(session.SessionId), Is.True);
            // 새 빙의(새 TryBegin)는 새 선택창을 연다.
            Begin(first);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing));
            Assert.That(session.TrySelect(session.SessionId, 0, out _, out _), Is.True);
            Assert.That(inventory.Count, Is.EqualTo(1));
        }

        [Test]
        public void CustomCoinAmount_IsCapturedAndCanReachExactStorageLimit()
        {
            session.Dispose();
            session = new SkillSelectionSession(inventory, 37);
            BeginExhausted();
            var wallet = Wallet();
            wallet.TryAdd(int.MaxValue - 37);
            Assert.That(session.EmptyCandidateCoinReward, Is.EqualTo(37));
            Assert.That(session.TrySelectCoinReward(session.SessionId, wallet), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(int.MaxValue));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void InvalidRewardAmount_IsRejected(int amount)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SkillSelectionSession(inventory, amount));
        }

        [Test]
        public void EmptyConfiguredPoolAndLookupFailure_DoNotEarnCoins()
        {
            var wallet = Wallet();
            Begin();
            Assert.That(session.HasCoinReward, Is.False);
            Assert.That(session.TrySelectCoinReward(session.SessionId, wallet), Is.False);
            session.TryBegin("missing", Catalog(Skill("a")));
            Assert.That(session.TrySelectCoinReward(session.SessionId, wallet), Is.False);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void AvailableSkill_PreventsCoinReward()
        {
            Begin(Skill("a"));
            var wallet = Wallet();
            Assert.That(session.TrySelectCoinReward(session.SessionId, wallet), Is.False);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing));
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void SupersededAndResetOffer_RejectOldCoinInput()
        {
            BeginExhausted();
            var oldId = session.SessionId;
            var wallet = Wallet();
            Begin(Skill("a"));
            Assert.That(session.TrySelectCoinReward(oldId, wallet), Is.False);
            Begin(Skill("max"));
            var currentId = session.SessionId;
            Assert.That(session.TryResetForNewRun(), Is.True);
            Assert.That(session.TrySelectCoinReward(currentId, wallet), Is.False);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Idle));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void InvalidationOrDispose_RejectCoinInput(bool dispose)
        {
            BeginExhausted();
            var id = session.SessionId;
            if (dispose) session.Dispose();
            else session.TryInvalidate(id);
            var wallet = Wallet();
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.False);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void ExternalInventoryChange_InvalidatesExhaustedOffer()
        {
            BeginExhausted();
            inventory.TryLoseRandomSkill(out _, out _);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Invalidated));
            Assert.That(session.TrySelectCoinReward(session.SessionId, Wallet()), Is.False);
        }

        [Test]
        public void SourceDefinitionEditedAfterOpening_CannotEarnCoins()
        {
            var skill = Skill("max");
            inventory.TryStore(skill, SkillDefinition.MaxLevel, out _);
            Begin(skill);
            SetId(skill, "");
            Assert.That(session.HasCoinReward, Is.False);
            Assert.That(session.TrySelectCoinReward(session.SessionId, Wallet()), Is.False);
        }

        [Test]
        public void ForeignReplacement_BlocksCoinRewardWithoutClearingIt()
        {
            var owned = Fill();
            for (var i = 0; i < 4; i++) inventory.Acquire(owned, out _);
            Begin(owned);
            var foreign = Skill("foreign");
            inventory.TryBeginReplacement(foreign);
            Assert.That(session.TrySelectCoinReward(session.SessionId, Wallet()), Is.False);
            Assert.That(inventory.PendingReplacement, Is.SameAs(foreign));
        }

        [Test]
        public void WalletCallback_SeesCompletedAndCannotReenterSelectionOrReset()
        {
            BeginExhausted();
            var id = session.SessionId;
            var wallet = Wallet();
            wallet.Changed += () =>
            {
                Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed));
                Assert.That(session.TrySelectCoinReward(id, wallet), Is.False);
                Assert.That(session.TryBegin("knight", Catalog(Skill("a"))), Is.False);
                Assert.That(session.TryResetForNewRun(), Is.False);
                Assert.That(session.TryInvalidate(id), Is.False);
            };
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(10));
        }

        [Test]
        public void ThrowingWalletListener_CompletesAndNotifiesWithoutRepayment()
        {
            BeginExhausted();
            var wallet = Wallet();
            var id = session.SessionId;
            var events = 0;
            wallet.Changed += () => throw new InvalidOperationException("Expected wallet listener failure");
            session.Changed += () => events++;
            Assert.Throws<InvalidOperationException>(() => session.TrySelectCoinReward(id, wallet));
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed));
            Assert.That(wallet.Balance, Is.EqualTo(10));
            Assert.That(events, Is.EqualTo(1));
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.False);
            Assert.That(session.TryResetForNewRun(), Is.True);
        }

        [Test]
        public void DestroyedWallet_DoesNotCompleteOffer()
        {
            BeginExhausted();
            var wallet = Wallet();
            Object.DestroyImmediate(wallet);
            Assert.That(session.TrySelectCoinReward(session.SessionId, wallet), Is.False);
            Assert.That(session.HasCoinReward, Is.True);
        }

        [Test]
        public void DestroyedInventory_RejectsCoinCommand()
        {
            BeginExhausted();
            var wallet = Wallet();
            Object.DestroyImmediate(inventory);
            Assert.That(session.HasCoinReward, Is.False);
            Assert.That(session.TrySelectCoinReward(session.SessionId, wallet), Is.False);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void FiveSkillPool_ReturnsAllEligibleCandidatesAndKeepsCommandIndices(int maxCount)
        {
            var skills = new[] { Skill("five-a"), Skill("five-b"), Skill("five-c"), Skill("five-d"), Skill("five-e") };
            for (var i = 0; i < maxCount; i++) inventory.TryStore(skills[i], SkillDefinition.MaxLevel, out _);
            Begin(skills);
            Assert.That(session.Candidates.Count, Is.EqualTo(5 - maxCount));
            Assert.That(session.HasCoinReward, Is.EqualTo(maxCount == 5));
            for (var i = 0; i < session.Candidates.Count; i++)
                Assert.That(session.Candidates[i], Is.SameAs(skills[maxCount + i]));
            if (maxCount < 5)
            {
                Assert.That(session.TrySelect(session.SessionId, session.Candidates.Count - 1, out _, out _), Is.True);
                Assert.That(inventory.FindSlotIndex("five-e"), Is.GreaterThanOrEqualTo(0));
            }
        }

        private void BeginExhausted()
        {
            var skill = Skill("max");
            inventory.TryStore(skill, SkillDefinition.MaxLevel, out _);
            Begin(skill);
        }

        private CoinWallet Wallet() => inventory.gameObject.AddComponent<CoinWallet>();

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
