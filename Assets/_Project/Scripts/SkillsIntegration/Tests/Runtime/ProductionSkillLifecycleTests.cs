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
    // Editor PlayMode only: load production assets without shipping test copies in Resources.
    public sealed class ProductionSkillLifecycleTests
    {
        private const string Root = "Assets/_Project/Scripts/Skills/Automatic/Characters/";
        private readonly List<GameObject> objects = new List<GameObject>();
        private GameObject owner;
        private float previousScale;
        private UnityEngine.Random.State previousRandom;
        private Component flow, player, possession, binding;
        private SkillInventory inventory;
        private CoinWallet wallet;
        private AutoSkillSource source;
        private BodySkillCandidateCatalog catalog;
        private SkillSelectionSession Session => (SkillSelectionSession)binding.GetType().GetProperty("Session").GetValue(binding);

        [SetUp]
        public void Setup()
        {
            previousScale = Time.timeScale;
            previousRandom = UnityEngine.Random.state;
            catalog = AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(Root + "BodySkillCandidates_All.asset");
            Assert.That(catalog, Is.Not.Null);
            flow = New("ProductionSkillFlow").AddComponent(GameType("SoulShift.Core.GameFlow"));
            owner = New("ProductionSkillPlayer");
            owner.SetActive(false);
            binding = owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerSkillSelectionBinding"));
            Set(binding, "catalog", catalog);
            owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerSkillLossBinding"));
            inventory = owner.GetComponent<SkillInventory>();
            wallet = owner.AddComponent<CoinWallet>();
            player = owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            possession = owner.GetComponent(GameType("SoulShift.Player.PossessionSystem"));
            source = (AutoSkillSource)owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            Set(source, "gameFlow", flow);
            LogAssert.Expect(LogType.Error, "ProductionSkillPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            LogAssert.Expect(LogType.Error, "ProductionSkillPlayer: PossessionSystem의 Possess Action이 비어 있습니다.");
            owner.SetActive(true);
            var resetObject = New("ProductionSkillRunReset");
            resetObject.SetActive(false);
            var reset = resetObject.AddComponent(GameType("SoulShift.Core.RunInventoryReset"));
            Set(reset, "gameFlow", flow);
            Set(reset, "inventory", inventory);
            Set(reset, "selection", binding);
            Set(reset, "wallet", wallet);
            resetObject.SetActive(true);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
        }

        [TearDown]
        public void Teardown()
        {
            for (var i = objects.Count - 1; i >= 0; i--)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Time.timeScale = previousScale;
            UnityEngine.Random.state = previousRandom;
        }

        [TestCase("knight", "Warrior")]
        [TestCase("mage", "Mage")]
        [TestCase("assassin", "Assassin")]
        [TestCase("golem", "Golem")]
        public void RealPossessionOpensCorrectPoolAndUpgradeStaysInSameSlot(string bodyId, string bodyName)
        {
            catalog.GetCandidates(bodyId, out var pool);
            Assert.That(pool.Count, Is.EqualTo(5));
            Possess(bodyName);
            Assert.That(Session.BodyId, Is.EqualTo(bodyId));
            Assert.That(Session.Candidates.Count, Is.EqualTo(3));
            CollectionAssert.AllItemsAreUnique(Session.Candidates);
            CollectionAssert.IsSubsetOf(Session.Candidates, pool);

            // Leave three upgradeable skills so the chosen skill appears on each subsequent offer.
            Assert.That(inventory.TryStore(pool[3], SkillDefinition.MaxLevel, out _), Is.True);
            Assert.That(inventory.TryStore(pool[4], SkillDefinition.MaxLevel, out _), Is.True);
            Possess(bodyName);
            var chosen = Session.Candidates[0];
            Assert.That(Session.TrySelect(Session.SessionId, 0, out var result, out var slot), Is.True);
            Assert.That(result, Is.EqualTo(SkillAcquisitionResult.Acquired));
            for (var level = 2; level <= SkillDefinition.MaxLevel; level++)
            {
                Possess(bodyName);
                Assert.That(inventory.Count, Is.EqualTo(3), "Direct possession must preserve the owned slots.");
                Assert.That(Session.TrySelect(Session.SessionId, IndexOf(Session.Candidates, chosen), out result, out var upgraded), Is.True);
                Assert.That(result, Is.EqualTo(SkillAcquisitionResult.LeveledUp));
                Assert.That(upgraded, Is.EqualTo(slot));
                Assert.That(inventory.Slots[slot].Level, Is.EqualTo(level));
            }
            Possess(bodyName);
            Assert.That(Session.Candidates.Count, Is.EqualTo(2));
            CollectionAssert.DoesNotContain(Session.Candidates, chosen);
            Assert.That(Session.HasCoinReward, Is.False);
        }

        [Test]
        public void RerollChangesCardsOnlyAfterPayingAndRejectsPreviousOfferInput()
        {
            Possess("Warrior");
            var before = Session.Candidates;
            var oldId = Session.SessionId;
            Assert.That(wallet.TryAdd(9), Is.True);
            Assert.That((bool)Call(binding, "CanReroll", oldId), Is.False);
            Assert.That((bool)Call(binding, "TryReroll", oldId), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(9));
            Assert.That(Session.Candidates, Is.SameAs(before));

            Assert.That(wallet.TryAdd(11), Is.True);
            Assert.That((bool)Call(binding, "CanReroll", oldId), Is.True);
            Assert.That((bool)Call(binding, "TryReroll", oldId), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(10));
            Assert.That(Session.Candidates.Count, Is.EqualTo(3));
            CollectionAssert.AllItemsAreUnique(Session.Candidates);
            CollectionAssert.AreNotEquivalent(before, Session.Candidates);
            Assert.That((bool)Call(binding, "TryReroll", oldId), Is.False);
            Assert.That(Session.TrySelect(oldId, 0, out _, out _), Is.False);
            Assert.That((bool)Call(binding, "TryReroll", Session.SessionId), Is.True);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(inventory.Count, Is.Zero);
        }

        [Test]
        public void FullInventoryRerollPromptsForDiscardWhenNewCardNeedsSlot()
        {
            catalog.GetCandidates("golem", out var pool);
            for (var i = 0; i < 3; i++) Assert.That(inventory.TryStore(pool[i], 1, out _), Is.True);
            var all = AllDefinitions();
            for (var i = 0; i < 7; i++) Assert.That(inventory.TryStore(all[i], 1, out _), Is.True);

            // Find an initial offer consisting entirely of the three owned, upgradeable skills.
            for (var seed = 0; seed < 100; seed++)
            {
                UnityEngine.Random.InitState(seed);
                Assert.That(Session.TryBegin("golem", catalog, promptDiscardWhenFull: true), Is.True);
                if (Session.State == SkillSelectionState.Choosing) break;
            }
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.Choosing));
            Assert.That(wallet.TryAdd(SkillSelectionSession.RerollCoinCost), Is.True);

            var oldId = Session.SessionId;
            Assert.That(Session.TryReroll(oldId, wallet), Is.True);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.DiscardPromptRequired));
            Assert.That(Session.TrySelect(oldId, 0, out _, out _), Is.False);
            Assert.That(Session.TryDiscardForSelection(Session.SessionId, 0, out _), Is.True);
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.Choosing));
        }

        [Test]
        public void ConfirmedSkillLossNotifiesAfterRemovalAndOnlyOnce()
        {
            var lossBinding = owner.GetComponent(GameType("SoulShift.SkillsIntegration.PlayerSkillLossBinding"));
            var lostEvent = lossBinding.GetType().GetEvent("SkillLost");
            var definition = AllDefinitions()[0];
            Assert.That(inventory.TryStore(definition, 2, out var expectedIndex), Is.True);
            var notifications = 0;
            Action<int, SkillSlot> listener = (index, slot) =>
            {
                notifications++;
                Assert.That(index, Is.EqualTo(expectedIndex));
                Assert.That(slot.Definition, Is.SameAs(definition));
                Assert.That(slot.Level, Is.EqualTo(2));
                Assert.That(inventory.Slots[index].IsEmpty, Is.True);
            };
            lostEvent.AddEventHandler(lossBinding, listener);
            Assert.That((bool)Call(player, "EnterBody", Body("Warrior")), Is.True);
            Assert.That((bool)Call(player, "EnterBody", Body("Mage")), Is.True);
            Assert.That(notifications, Is.Zero);
            var reason = Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Voluntary");
            Assert.That((bool)Call(player, "LeaveBody", reason), Is.True);
            Assert.That((bool)Call(player, "LeaveBody", reason), Is.False);
            Assert.That((bool)Call(player, "EnterBody", Body("Warrior")), Is.True);
            Assert.That((bool)Call(player, "LeaveBody", reason), Is.True);
            Assert.That(notifications, Is.EqualTo(1));
        }

        [Test]
        public void SameBodySkillsGetTenPercentCooldownReduction_OtherBodiesAndSoulDoNot()
        {
            catalog.GetCandidates("mage", out var mage);
            catalog.GetCandidates("knight", out var knight);
            Assert.That(source.GetSkillCooldownMultiplier(mage[0]), Is.EqualTo(1f), "Soul form has no reduction.");
            Assert.That((bool)Call(player, "EnterBody", Body("Mage")), Is.True);
            foreach (var definition in mage) Assert.That(source.GetSkillCooldownMultiplier(definition), Is.EqualTo(0.9f).Within(1e-5f), definition.Id);
            foreach (var definition in knight) Assert.That(source.GetSkillCooldownMultiplier(definition), Is.EqualTo(1f), definition.Id);
            Assert.That((bool)Call(player, "EnterBody", Body("Warrior")), Is.True);
            foreach (var definition in mage) Assert.That(source.GetSkillCooldownMultiplier(definition), Is.EqualTo(1f), definition.Id);
            foreach (var definition in knight) Assert.That(source.GetSkillCooldownMultiplier(definition), Is.EqualTo(0.9f).Within(1e-5f), definition.Id);
            var reason = Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Voluntary");
            Assert.That((bool)Call(player, "LeaveBody", reason), Is.True);
            foreach (var definition in knight) Assert.That(source.GetSkillCooldownMultiplier(definition), Is.EqualTo(1f), definition.Id);
        }

        [Test]
        public void ActualSkillCooldownKeepsRunningValueOnPossessionAndReducesFromNextCooldown()
        {
            catalog.GetCandidates("mage", out var definitions);
            var definition = definitions[0];
            Assert.That(inventory.TryStore(definition, 3, out _), Is.True);
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Mage/MageAutomaticSkills.prefab"));
            objects.Add(instance);
            var skill = instance.GetComponents<AutoSkillBehaviour>()[0];
            skill.Configure(inventory, source, definition);
            skill.SetTargetLayers(0);
            var baseInterval = Effect(definition, 3, "interval");

            Assert.That((bool)Call(player, "EnterBody", Body("Warrior")), Is.True);
            skill.Step(baseInterval * 0.25f); // 이 쿨타임은 다른 계열 육체에서 시작한다.
            Assert.That((bool)Call(player, "EnterBody", Body("Mage")), Is.True);
            skill.TryGetCooldown(out _, out var interval);
            Assert.That(interval, Is.EqualTo(baseInterval).Within(1e-4f), "Possessing the owner's body keeps the running cooldown.");

            skill.Step(baseInterval); // 쿨타임이 끝나 시전하고, 다음 쿨타임이 마법사 육체 기준으로 시작한다.
            skill.TryGetCooldown(out var remaining, out interval);
            Assert.That(interval, Is.EqualTo(baseInterval * 0.9f).Within(1e-4f));
            Assert.That(remaining, Is.EqualTo(interval).Within(1e-4f));
        }

        [Test]
        public void FullInventoryReplacementCancelAndConfirmUseProductionSkills()
        {
            var all = AllDefinitions();
            for (var i = 0; i < 10; i++) Assert.That(inventory.TryStore(all[i], 3, out _), Is.True);
            // 2026-12-04: 가득 찬 채 빙의하면 선택창 전에 "버리시겠습니까?"를 먼저 묻는다.
            Possess("Golem");
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.DiscardPromptRequired));
            var stale = Session.SessionId;
            // 취소하면 스킬을 버리지도 받지도 않고 선택 없이 끝난다.
            Assert.That(Session.TryCancelDiscardPrompt(stale), Is.True);
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.Cancelled));
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(all[0]));
            Assert.That(player.GetType().GetProperty("CurrentBody").GetValue(player), Is.Not.Null);
            Possess("Golem");
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.DiscardPromptRequired));
            Assert.That(Session.TryDiscardForSelection(stale, 0, out _), Is.False, "이전 세션 ID는 거부된다.");
            // 버리면 한 칸이 비고 선택창(Choosing)으로 넘어가며, 고른 스킬은 바로 비운 칸에 들어간다.
            Assert.That(Session.TryDiscardForSelection(Session.SessionId, 0, out var removed), Is.True);
            Assert.That(removed.Definition, Is.SameAs(all[0]));
            Assert.That(inventory.Count, Is.EqualTo(9));
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.Choosing));
            var replacement = Session.Candidates[0];
            Assert.That(Session.TrySelect(Session.SessionId, IndexOf(Session.Candidates, replacement), out var result, out _), Is.True);
            Assert.That(result, Is.EqualTo(SkillAcquisitionResult.Acquired));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(replacement));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
            Assert.That(inventory.Count, Is.EqualTo(10));
        }

        [Test]
        public void NewRunWhileDiscardPromptIsOpenResetsSessionAndRejectsStaleCommands()
        {
            var all = AllDefinitions();
            for (var i = 0; i < 10; i++) Assert.That(inventory.TryStore(all[i], 3, out _), Is.True);
            Possess("Golem");
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.DiscardPromptRequired));
            var oldId = Session.SessionId;
            Assert.That((bool)Call(flow, "GameOver"), Is.True);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            Assert.That(inventory.Count, Is.Zero);
            Assert.That(inventory.PendingReplacement, Is.Null);
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.Idle));
            Assert.That(Session.TryDiscardForSelection(oldId, 0, out _), Is.False);
            Assert.That(Session.TryCancelDiscardPrompt(oldId), Is.False);
        }

        [TestCase("knight", "Warrior")]
        [TestCase("mage", "Mage")]
        [TestCase("assassin", "Assassin")]
        [TestCase("golem", "Golem")]
        public void ExhaustedPoolPaysOnceAndNewRunRejectsOldCommands(string id, string bodyName)
        {
            catalog.GetCandidates(id, out var candidates);
            foreach (var definition in candidates) Assert.That(inventory.TryStore(definition, SkillDefinition.MaxLevel, out _), Is.True);
            Possess(bodyName);
            var oldId = Session.SessionId;
            Assert.That(Session.HasCoinReward, Is.True);
            Assert.That(Session.Candidates.Count, Is.Zero);
            Assert.That(Session.TrySelectCoinReward(oldId, wallet), Is.True);
            Assert.That(Session.TrySelectCoinReward(oldId, wallet), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(10), "AD-SK01: 만렙 코인 10");
            Assert.That((bool)Call(flow, "GameOver"), Is.True);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            Assert.That(inventory.Count, Is.Zero);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(Session.State, Is.EqualTo(SkillSelectionState.Idle));
            Assert.That(Session.TrySelectCoinReward(oldId, wallet), Is.False);
            Possess(bodyName);
            Assert.That(Session.Candidates.Count, Is.EqualTo(3));
        }

        [TestCase("Knight", 0)] [TestCase("Knight", 1)] [TestCase("Knight", 2)] [TestCase("Knight", 4)] // Knight 3 = 불굴의 의지(피격 반응형, interval 없음)라 쿨다운 시험 대상이 아니다
        [TestCase("Mage", 0)] [TestCase("Mage", 1)] [TestCase("Mage", 2)] [TestCase("Mage", 3)]
        [TestCase("Assassin", 0)] [TestCase("Assassin", 1)] [TestCase("Assassin", 2)] [TestCase("Assassin", 3)]
        [TestCase("Golem", 0)] [TestCase("Golem", 1)] [TestCase("Golem", 2)] [TestCase("Golem", 3)]
        public void ActualPrefabCooldownSurvivesPauseAndBodyChangeThenClearsOnLossAndNewRun(string character, int index)
        {
            catalog.GetCandidates(character.ToLowerInvariant(), out var definitions);
            var definition = definitions[index];
            Assert.That(inventory.TryStore(definition, 3, out _), Is.True);
            var characterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + character + "/" + character + "AutomaticSkills.prefab");
            var playerOnly = index >= characterPrefab.GetComponents<AutoSkillBehaviour>().Length; // #294 heal veil, #293 battle roar
            var prefab = playerOnly ? AssetDatabase.LoadAssetAtPath<GameObject>(Root + "PlayerAutomaticSkills.prefab") : characterPrefab;
            var instance = Object.Instantiate(prefab);
            objects.Add(instance);
            var skill = playerOnly
                ? Array.Find(instance.transform.Find("PlayerOnlySkills").GetComponents<AutoSkillBehaviour>(), s => s.ConfiguredDefinition == definition)
                : instance.GetComponents<AutoSkillBehaviour>()[index];
            skill.Configure(inventory, source, definition);
            skill.SetTargetLayers(0); // No combat receivers: this checks lifecycle, damage has separate tests.
            var interval = Effect(definition, 3, "interval");
            var partial = interval * 0.25f;
            skill.Step(partial);
            Assert.That(Elapsed(skill), Is.EqualTo(partial).Within(0.0001f));
            Assert.That((bool)Call(flow, "Pause"), Is.True);
            skill.Step(interval * 10);
            Assert.That(Elapsed(skill), Is.EqualTo(partial).Within(0.0001f));
            Assert.That((bool)Call(flow, "Resume"), Is.True);
            Assert.That((bool)Call(player, "EnterBody", Body("Warrior")), Is.True);
            Assert.That((bool)Call(player, "EnterBody", Body("Mage")), Is.True);
            skill.Step(partial);
            Assert.That(Elapsed(skill), Is.EqualTo(partial * 2).Within(0.0001f));
            var reason = Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Voluntary");
            Assert.That((bool)Call(player, "LeaveBody", reason), Is.True);
            Assert.That(inventory.Count, Is.Zero, "One confirmed soul return removes the only skill slot.");
            Assert.That(Elapsed(skill), Is.Zero);
            Assert.That((bool)Call(player, "LeaveBody", reason), Is.False);
            Assert.That(source.CanSimulate, Is.True, "Soul form remains allowed to cast owned skills.");
            Assert.That(inventory.TryStore(definition, 3, out _), Is.True);
            skill.Step(partial);
            Assert.That(Elapsed(skill), Is.EqualTo(partial).Within(0.0001f));
            Assert.That((bool)Call(flow, "GameOver"), Is.True);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            Assert.That(Elapsed(skill), Is.Zero);
            Assert.That(inventory.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SkillLossShattersTheRemovedHudSlotAndClearsOnNewRun()
        {
            var canvas = New("SkillLossHudCanvas");
            canvas.AddComponent<Canvas>();
            canvas.SetActive(false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/HUD.prefab");
            var hudObject = Object.Instantiate(prefab, canvas.transform, false);
            var hud = hudObject.GetComponentInChildren(GameType("SoulShift.UI.HUDController"), true);
            Set(hud, "player", player);
            Set(hud, "gameFlow", flow);
            canvas.SetActive(true);

            var definitions = AllDefinitions();
            Assert.That(inventory.TryStore(definitions[0], 1, out _), Is.True);
            var definition = definitions[1];
            Assert.That(inventory.TryStore(definition, 1, out var index), Is.True);
            var slots = (Array)GetField(hud, "skillIconImages");
            var slot = ((Component)slots.GetValue(index)).transform;
            var firstSlot = ((Component)slots.GetValue(0)).transform;
            Assert.That((bool)Call(player, "EnterBody", Body("Warrior")), Is.True);
            Assert.That((bool)Call(player, "EnterBody", Body("Mage")), Is.True);
            Assert.That(slot.childCount, Is.Zero, "Direct possession has no loss effect.");

            // Force the next random draw to choose the second occupied slot.
            UnityEngine.Random.State beforeDraw;
            do { beforeDraw = UnityEngine.Random.state; }
            while (UnityEngine.Random.Range(0, inventory.Count) != index);
            UnityEngine.Random.state = beforeDraw;
            var reason = Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Voluntary");
            Assert.That((bool)Call(player, "LeaveBody", reason), Is.True);
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.Slots[index].IsEmpty, Is.True);
            Assert.That(firstSlot.childCount, Is.Zero);
            Assert.That(slot.childCount, Is.EqualTo(1));
            var effect = slot.GetChild(0).GetComponent(GameType("SoulShift.Player.SkillLossShatter"));
            var icon = GetField(effect, "icon");
            Assert.That(icon.GetType().GetProperty("sprite").GetValue(icon), Is.SameAs(definition.Icon));
            Assert.That(GetField(effect, "crackClip"), Is.Not.Null);
            Assert.That(GetField(effect, "shatterClip"), Is.Not.Null);

            Assert.That((bool)Call(flow, "Pause"), Is.True);
            var elapsed = GetField(effect, "elapsed");
            yield return null;
            Assert.That(GetField(effect, "elapsed"), Is.EqualTo(elapsed));
            Assert.That((bool)Call(flow, "Resume"), Is.True);
            yield return new WaitUntil(() => effect == null || (bool)GetField(effect, "shattered"));
            Assert.That(effect, Is.Not.Null, "The shatter phase plays after the crack.");

            Assert.That((bool)Call(flow, "GameOver"), Is.True);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            yield return null;
            Assert.That(slot.childCount, Is.Zero, "Restart removes remaining shards.");
            Assert.That((bool)Call(player, "EnterBody", Body("Warrior")), Is.True);
            Assert.That((bool)Call(player, "LeaveBody", reason), Is.True);
            Assert.That(slot.childCount, Is.Zero, "An empty inventory produces no effect.");
            Assert.That(firstSlot.childCount, Is.Zero);

            Assert.That(inventory.TryStore(definition, 1, out _), Is.True);
            Assert.That((bool)Call(player, "EnterBody", Body("Warrior")), Is.True);
            var collapse = Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Collapse");
            Assert.That((bool)Call(player, "LeaveBody", collapse), Is.True);
            Assert.That(firstSlot.childCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator HudSkillSlotDarkensAfterCastAndBrightensClockwiseWithoutNumbers()
        {
            var skills = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "PlayerAutomaticSkills.prefab"), owner.transform);
            var set = skills.GetComponent<AutoSkillSetBinding>();
            Assert.That(set.Configure(inventory, source, 1 << 31), Is.True);
            var canvas = New("CooldownHudCanvas");
            canvas.AddComponent<Canvas>();
            canvas.SetActive(false);
            var hudObject = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/UI/HUD.prefab"), canvas.transform, false);
            var hud = hudObject.GetComponentInChildren(GameType("SoulShift.UI.HUDController"), true);
            Set(hud, "player", player);
            Set(hud, "gameFlow", flow);
            canvas.SetActive(true);

            var definition = AllDefinitions()[0];
            Assert.That(inventory.TryStore(definition, 1, out var index), Is.True);
            var skill = Array.Find(skills.GetComponentsInChildren<AutoSkillBehaviour>(true), s => s.ConfiguredDefinition == definition);
            var icon = (UnityEngine.UI.Image)((Array)GetField(hud, "skillIconImages")).GetValue(index);
            var fill = (UnityEngine.UI.Image)((Array)GetField(hud, "cooldownFills")).GetValue(index);
            Assert.That(fill.transform.parent, Is.SameAs(icon.transform.parent));
            Assert.That(fill.transform.GetSiblingIndex(), Is.EqualTo(icon.transform.GetSiblingIndex() + 1));
            Assert.That(icon.transform.childCount, Is.Zero, "Icon children stay reserved for the loss effect.");
            Assert.That(fill.type, Is.EqualTo(UnityEngine.UI.Image.Type.Filled));
            Assert.That(fill.fillMethod, Is.EqualTo(UnityEngine.UI.Image.FillMethod.Radial360));
            Assert.That(fill.fillOrigin, Is.EqualTo((int)UnityEngine.UI.Image.Origin360.Top));
            Assert.That(fill.fillClockwise, Is.False, "남은 어두운 부분이 반시계 쪽에 있어야 밝은 부분이 시계 방향으로 넓어진다(#633).");
            Assert.That(fill.color.a, Is.GreaterThanOrEqualTo(0.75f), "명암 대비를 강화한다(#633).");
            Assert.That(fill.GetComponentsInChildren<UnityEngine.UI.Text>(true), Is.Empty, "남은 초 숫자는 없다(#633).");

            var interval = Effect(definition, 1, "interval");
            typeof(AutoSkillBehaviour).GetField("elapsed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(skill, 0f);
            Assert.That((bool)Call(flow, "Pause"), Is.True);
            yield return null;
            Assert.That(fill.enabled, Is.True);
            Assert.That(fill.fillAmount, Is.EqualTo(1f).Within(0.0001f), "Right after a cast the slot is fully dark.");
            yield return null;
            Assert.That(fill.fillAmount, Is.EqualTo(1f).Within(0.0001f), "Pause holds the overlay.");

            typeof(AutoSkillBehaviour).GetField("elapsed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(skill, interval * 0.75f);
            yield return null;
            Assert.That(fill.fillAmount, Is.EqualTo(0.25f).Within(0.0001f));
            Assert.That((bool)Call(flow, "Resume"), Is.True);
            yield return new WaitUntil(() => Elapsed(skill) < interval * 0.5f);
            yield return null;
            Assert.That(fill.fillAmount, Is.GreaterThan(0.5f), "The next cast darkens the slot again.");

            inventory.ResetInventory();
            yield return null;
            Assert.That(fill.enabled, Is.False, "Empty slots show no cooldown.");
        }

        private void Possess(string bodyName)
        {
            var corpse = New("ProductionSkillCorpse");
            corpse.transform.position = owner.transform.position;
            corpse.AddComponent<BoxCollider2D>().isTrigger = true;
            var component = corpse.AddComponent(GameType("SoulShift.Player.PlayerTestCorpse"));
            Call(component, "SetBody", Body(bodyName));
            Physics2D.SyncTransforms();
            Assert.That((bool)Call(possession, "TryPossess"), Is.True);
        }

        private static Object Body(string name) => AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_" + name + ".asset");
        private List<SkillDefinition> AllDefinitions()
        {
            var result = new List<SkillDefinition>();
            foreach (var id in new[] { "knight", "mage", "assassin", "golem" })
            {
                Assert.That(catalog.GetCandidates(id, out var definitions), Is.EqualTo(SkillCandidateLookupResult.Success));
                result.AddRange(definitions);
            }
            return result;
        }
        private static int IndexOf(IReadOnlyList<SkillDefinition> candidates, SkillDefinition definition)
        {
            for (var i = 0; i < candidates.Count; i++) if (candidates[i] == definition) return i;
            Assert.Fail("Missing candidate " + definition.Id);
            return -1;
        }
        private static float Effect(SkillDefinition definition, int level, string key)
        {
            Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
            foreach (var effect in data.Effects) if (effect.EffectId == key) return effect.Value;
            throw new AssertionException("Missing effect " + key);
        }
        private static float Elapsed(AutoSkillBehaviour skill) => (float)typeof(AutoSkillBehaviour).GetField("elapsed", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(skill);
        private GameObject New(string name) { var go = new GameObject(name); objects.Add(go); return go; }
        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static object GetField(object target, string field) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        private static object Call(object target, string method, params object[] args)
        {
            foreach (var candidate in target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
                if (candidate.Name == method && candidate.GetParameters().Length == args.Length) return candidate.Invoke(target, args);
            throw new MissingMethodException(target.GetType().Name, method);
        }
    }
}
#endif
