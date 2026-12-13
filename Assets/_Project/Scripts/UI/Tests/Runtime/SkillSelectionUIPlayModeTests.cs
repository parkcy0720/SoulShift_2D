#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    public sealed class SkillSelectionUIPlayModeTests
    {
        private const string Prefab = "Assets/_Project/Prefabs/UI/SkillSelectionPanel.prefab";
        private const string RealSkill = "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_OrbitingSwords.asset";
        private readonly List<Object> cleanup = new List<Object>();
        private Component flow, binding, controller;
        private SkillInventory inventory;
        private CoinWallet wallet;
        private SkillSelectionSession session;
        private GameObject canvas, panel;
        private float previousScale;
        private UnityEngine.Random.State previousRandom;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            previousScale = Time.timeScale;
            previousRandom = UnityEngine.Random.state;
            flow = New("UIFlow").AddComponent(Type("SoulShift.Core.GameFlow"));
            var player = New("UIPlayer");
            player.SetActive(false);
            binding = player.AddComponent(Type("SoulShift.SkillsIntegration.PlayerSkillSelectionBinding"));
            inventory = player.GetComponent<SkillInventory>();
            wallet = player.AddComponent<CoinWallet>();
            LogAssert.Expect(LogType.Error, "UIPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            LogAssert.Expect(LogType.Error, "UIPlayer: PossessionSystem의 Possess Action이 비어 있습니다.");
            player.SetActive(true);
            session = (SkillSelectionSession)binding.GetType().GetProperty("Session").GetValue(binding);
            canvas = New("UICanvas");
            var c = canvas.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640, 360);
            panel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), canvas.transform);
            controller = panel.GetComponent(Type("SoulShift.UI.SkillSelectionController"));
            Set(controller, "gameFlow", flow);
            Set(controller, "selection", binding);
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            yield return null;
        }

        [TearDown]
        public void Teardown()
        {
            for (var i = cleanup.Count - 1; i >= 0; i--) if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
            cleanup.Clear();
            Time.timeScale = previousScale;
            UnityEngine.Random.state = previousRandom;
        }

        [UnityTest]
        public IEnumerator ZeroThroughFiveCandidatePoolsDisplayUpToThreeCenteredCards()
        {
            for (var count = 0; count <= 5; count++)
            {
                var pool = Pool(count);
                if (count == 0) LogAssert.Expect(LogType.Warning, new Regex(".*후보가 없고 코인 보상 대상도 아니어서.*"));
                Assert.That(session.TryBegin("knight", Catalog(pool)), Is.True);
                yield return null;
                Assert.That(Open, Is.EqualTo(count > 0));
                var cards = Cards;
                var visible = Math.Min(3, count);
                Assert.That(session.Candidates.Count, Is.EqualTo(visible));
                for (var i = 0; i < cards.Length; i++)
                {
                    Assert.That(Button(cards[i]).gameObject.activeInHierarchy, Is.EqualTo(i < visible));
                    if (i < visible) Assert.That(Field<Text>(cards[i], "nameText").text,
                        Is.EqualTo(session.Candidates[i].DisplayName));
                }
                if (count == 0) continue;
                Assert.That(Paused("Selection"), Is.True);
                Canvas.ForceUpdateCanvases();
                var frame = (RectTransform)panel.transform.Find("Frame");
                var row = (RectTransform)frame.Find("ChooseGroup/Cards");
                var first = (RectTransform)Button(cards[0]).transform;
                var last = (RectTransform)Button(cards[visible - 1]).transform;
                var a = new Vector3[4]; var b = new Vector3[4]; var f = new Vector3[4];
                first.GetWorldCorners(a); last.GetWorldCorners(b); frame.GetWorldCorners(f);
                Assert.That((a[0].x + b[2].x) / 2, Is.EqualTo(row.TransformPoint(row.rect.center).x).Within(1f));
                Assert.That(a[0].x, Is.GreaterThan(f[0].x));
                Assert.That(b[2].x, Is.LessThan(f[2].x));
                for (var i = 1; i < visible; i++)
                {
                    ((RectTransform)Button(cards[i - 1]).transform).GetWorldCorners(a);
                    ((RectTransform)Button(cards[i]).transform).GetWorldCorners(b);
                    Assert.That(a[2].x, Is.LessThan(b[0].x));
                }
            }
            Assert.That(wallet.Balance, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ThirdCardSelectsThirdSessionCandidateOnce()
        {
            var pool = Pool(5);
            session.TryBegin("knight", Catalog(pool));
            yield return null;
            var expected = session.Candidates[2];
            // #634: 칸 클릭이 곧 획득이다. 같은 칸을 연달아 눌러도 한 번만 받는다.
            Button(Cards[2]).onClick.Invoke(); Button(Cards[2]).onClick.Invoke();
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(expected));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
            Assert.That(Open, Is.False);
            Assert.That(Paused("Selection"), Is.False);
        }

        [UnityTest]
        public IEnumerator FilteredIndexAndLevelNineToTenUseCorrectSkillAndTenPips()
        {
            var pool = Pool(5);
            inventory.TryStore(pool[0], 10, out _);
            inventory.TryStore(pool[4], 10, out _);
            inventory.TryStore(pool[2], 9, out var slot);
            var catalog = Catalog(pool);
            session.TryBegin("knight", catalog);
            yield return null;
            Assert.That(Field<Text>(Cards[1], "nameText").text, Is.EqualTo(pool[2].DisplayName));
            Assert.That(Field<Text>(Cards[1], "levelText").text, Is.EqualTo("Lv.9 → Lv.10"));
            var pips = Field<Image[]>(Cards[1], "levelPips");
            Assert.That(pips.Length, Is.EqualTo(10));
            Assert.That(pips.All(x => x.enabled && x.sprite == Field<Sprite>(controller, "pipFilled")), Is.True);
            Button(Cards[1]).onClick.Invoke();
            Assert.That(inventory.Slots[slot].Level, Is.EqualTo(10));
            session.TryBegin("knight", catalog);
            Assert.That(session.Candidates.Count, Is.EqualTo(2));
            Assert.That(Field<Text>(Cards[1], "nameText").text, Is.EqualTo(pool[3].DisplayName));
        }

        [UnityTest]
        public IEnumerator AllMaxOffersTenCoinsOnceAndHidesPipsAndCancel()
        {
            var pool = Pool(5);
            foreach (var skill in pool) inventory.TryStore(skill, 10, out _);
            session.TryBegin("knight", Catalog(pool));
            yield return null;
            Assert.That(Field<Text>(Cards[0], "nameText").text, Is.EqualTo("코인 10"));
            Assert.That(Field<Image[]>(Cards[0], "levelPips").All(x => !x.enabled), Is.True);
            Assert.That(Button(Cards[1]).gameObject.activeSelf, Is.False);
            Assert.That(CancelButton.gameObject.activeSelf, Is.False, "AD-SK01: 코인만 있는 화면에는 취소 버튼이 없다.");
            CapturePreview("coin");
            Button(Cards[0]).onClick.Invoke(); Button(Cards[0]).onClick.Invoke();
            Assert.That(wallet.Balance, Is.EqualTo(10));
            Assert.That(Open, Is.False);
        }

        // 리뷰 P2: 만렙 코인이 10이 되어도 코인 보상 효과음은 코인 10 지급과 함께 한 번만 재생된다.
        [UnityTest]
        public IEnumerator MaxLevelCoinRewardPaysTenAndPlaysRewardSfxOnce()
        {
            var sfxType = Type("SoulShift.Player.SoulSfx");
            var rig = New("SfxRig");
            rig.AddComponent(sfxType);
            rig.AddComponent(Type("SoulShift.Player.SoulSfxBindings"));
            var played = new List<string>();
            Action<string> handler = id => played.Add(id);
            var accepted = sfxType.GetEvent("Accepted");
            accepted.AddEventHandler(null, handler);
            try
            {
                yield return null; // SoulSfxBindings.Start가 지갑·세션에 연결된다.
                var pool = Pool(5);
                foreach (var skill in pool) inventory.TryStore(skill, 10, out _);
                session.TryBegin("knight", Catalog(pool));
                yield return null;
                Button(Cards[0]).onClick.Invoke(); Button(Cards[0]).onClick.Invoke();
                Assert.That(wallet.Balance, Is.EqualTo(10));
                Assert.That(played.Count(x => x == "skill.coin_reward"), Is.EqualTo(1), "코인 보상 효과음은 한 번만 재생된다.");
            }
            finally { accepted.RemoveEventHandler(null, handler); }
        }

        [UnityTest]
        public IEnumerator InvalidCatalogDoesNotPauseOrPay()
        {
            LogAssert.Expect(LogType.Warning, new Regex(".*후보 조회 실패.*"));
            session.TryBegin("knight", null);
            yield return null;
            Assert.That(Open, Is.False);
            Assert.That(Paused("Selection"), Is.False);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ReplacementCancelAndConfirmPreserveSlotsAndShowTenLevelCard()
        {
            foreach (var skill in Pool(10)) inventory.TryStore(skill, 10, out _);
            var fresh = Skill("replacement");
            var catalog = Catalog(new[] { fresh });
            session.TryBegin("knight", catalog);
            yield return null;
            Button(Cards[0]).onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Assert.That(Field<Image[]>(Field<object>(controller, "newSkillCard"), "levelPips").Length, Is.EqualTo(10));
            CapturePreview("replacement");
            var old = inventory.Slots[0].Definition;
            Field<Button>(controller, "replaceCancelButton").onClick.Invoke();
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(old));
            Assert.That(Open, Is.False);
            session.TryBegin("knight", catalog);
            Button(Cards[0]).onClick.Invoke();
            var slots = Field<Array>(controller, "slots");
            Assert.That(Field<Text>(slots.GetValue(0), "levelText").text, Is.EqualTo("10"));
            Field<Button>(slots.GetValue(0), "button").onClick.Invoke();
            Field<Button>(controller, "replaceConfirmButton").onClick.Invoke();
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(fresh));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
            Assert.That(Open, Is.False);
        }

        // #634: 선택 확정 버튼은 없고, 칸을 클릭하면 바로 획득한다.
        [UnityTest]
        public IEnumerator ClickingCardAcquiresImmediatelyAndChooseConfirmButtonIsGone()
        {
            var pool = Pool(3);
            session.TryBegin("knight", Catalog(pool));
            yield return null;
            Assert.That(panel.transform.Find("Frame/ChooseGroup/ConfirmButton"), Is.Null, "선택 확정 버튼은 삭제되었다.");
            Assert.That(controller.GetType().GetField("chooseConfirmButton", BindingFlags.Instance | BindingFlags.NonPublic), Is.Null);
            Assert.That(Open, Is.True);
            Button(Cards[1]).onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed));
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(pool[1]));
            Assert.That(Open, Is.False);
            Assert.That(Paused("Selection"), Is.False);
        }

        // #634: 가득 차면 "가득 찼습니다" 메시지와 보유 스킬 목록을 보이고, 버릴 스킬을 고른 뒤 버리기로 확정한다.
        [UnityTest]
        public IEnumerator FullInventoryShowsFullMessageAndDiscardButtonReplacesChosenSlot()
        {
            foreach (var skill in Pool(10)) inventory.TryStore(skill, 1, out _);
            var fresh = Skill("replacement");
            session.TryBegin("knight", Catalog(new[] { fresh }));
            yield return null;
            Button(Cards[0]).onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Assert.That(Open, Is.True);
            Assert.That(panel.transform.Find("Frame/ReplaceGroup").gameObject.activeSelf, Is.True);
            Assert.That(panel.transform.Find("Frame/ChooseGroup").gameObject.activeSelf, Is.False);
            Assert.That(Field<Text>(controller, "replaceFullText").text, Does.Contain("가득 찼습니다"));
            var discard = Field<Button>(controller, "replaceConfirmButton");
            Assert.That(discard.GetComponentInChildren<Text>(true).text, Is.EqualTo("버리기"));
            Assert.That(discard.interactable, Is.False, "버릴 스킬을 고르기 전에는 버리기가 눌리지 않는다.");
            Assert.That(inventory.Count, Is.EqualTo(SkillInventory.Capacity));

            var slots = Field<Array>(controller, "slots");
            Field<Button>(slots.GetValue(3), "button").onClick.Invoke();
            Assert.That(ChosenSlot, Is.EqualTo(3));
            Assert.That(discard.interactable, Is.True);
            Assert.That(Field<Text>(controller, "replaceInfoText").text, Does.Contain(inventory.Slots[3].Definition.DisplayName));
            var kept = inventory.Slots[0].Definition;
            discard.onClick.Invoke();
            Assert.That(inventory.Slots[3].Definition, Is.SameAs(fresh));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(kept));
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed));
            Assert.That(Open, Is.False);
            Assert.That(Paused("Selection"), Is.False);
        }

        // #634: 가득 찬 뒤 취소하면 스킬 선택창 없이 넘어가고, 같은 빙의에서 다시 열리지 않으며 정지가 남지 않는다.
        [UnityTest]
        public IEnumerator FullInventoryCancelPassesWithoutSelectionWindowAndLeavesNoPause()
        {
            foreach (var skill in Pool(10)) inventory.TryStore(skill, 1, out _);
            session.TryBegin("knight", Catalog(new[] { Skill("replacement") }));
            yield return null;
            Button(Cards[0]).onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Field<Button>(controller, "replaceCancelButton").onClick.Invoke();
            yield return null;
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Cancelled));
            Assert.That(Open, Is.False, "취소하면 스킬 선택창이 다시 뜨지 않는다.");
            Assert.That(Paused("Selection"), Is.False);
            Assert.That(inventory.Count, Is.EqualTo(SkillInventory.Capacity));
            Assert.That(inventory.PendingReplacement, Is.Null);
        }

        // 2026-12-04: 가득 찬 채 빙의하면 선택창 전에 "버리시겠습니까?"를 먼저 묻는다. 버리면 선택창, 취소하면 선택 없이 인게임.
        [UnityTest]
        public IEnumerator FullInventoryPossessionAsksToDiscardFirst_DiscardOpensSelection()
        {
            foreach (var skill in Pool(10)) inventory.TryStore(skill, 1, out _);
            var fresh = Skill("replacement");
            session.TryBegin("knight", Catalog(new[] { fresh }), true);
            yield return null;
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.DiscardPromptRequired));
            Assert.That(Open, Is.True);
            Assert.That(panel.transform.Find("Frame/ReplaceGroup").gameObject.activeSelf, Is.True);
            Assert.That(panel.transform.Find("Frame/ChooseGroup").gameObject.activeSelf, Is.False);
            Assert.That(Field<Text>(controller, "replaceFullText").text, Does.Contain("버리시겠습니까"));
            Assert.That(Field<Button>(controller, "replaceCancelButton").GetComponentInChildren<Text>(true).text, Is.EqualTo("취소"));
            var discard = Field<Button>(controller, "replaceConfirmButton");
            Assert.That(discard.interactable, Is.False, "버릴 스킬을 고르기 전에는 버리기가 눌리지 않는다.");

            var slots = Field<Array>(controller, "slots");
            Field<Button>(slots.GetValue(3), "button").onClick.Invoke();
            Assert.That(discard.interactable, Is.True);
            var dropped = inventory.Slots[3].Definition;
            discard.onClick.Invoke();
            yield return null;
            Assert.That(inventory.Count, Is.EqualTo(SkillInventory.Capacity - 1));
            Assert.That(inventory.FindSlotIndex(dropped.Id), Is.EqualTo(-1));
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Choosing));
            Assert.That(Open, Is.True, "버리면 스킬 선택창으로 넘어간다.");
            Assert.That(panel.transform.Find("Frame/ChooseGroup").gameObject.activeSelf, Is.True);
            Assert.That(panel.transform.Find("Frame/ReplaceGroup").gameObject.activeSelf, Is.False);
            Button(Cards[0]).onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed));
            Assert.That(inventory.Slots[3].Definition, Is.SameAs(fresh), "비운 칸에 새 스킬이 들어간다.");
            Assert.That(Open, Is.False);
            Assert.That(Paused("Selection"), Is.False);
        }

        [UnityTest]
        public IEnumerator FullInventoryPossessionDiscardPromptCancelReturnsToGameWithoutSelection()
        {
            foreach (var skill in Pool(10)) inventory.TryStore(skill, 1, out _);
            session.TryBegin("knight", Catalog(new[] { Skill("replacement") }), true);
            yield return null;
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.DiscardPromptRequired));
            Field<Button>(controller, "replaceCancelButton").onClick.Invoke();
            yield return null;
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Cancelled));
            Assert.That(Open, Is.False, "취소하면 스킬 선택창 없이 인게임으로 돌아간다.");
            Assert.That(Paused("Selection"), Is.False);
            Assert.That(inventory.Count, Is.EqualTo(SkillInventory.Capacity));
        }

        // 이미 가진 스킬은 칸이 가득 차도 레벨만 오르므로 버리기를 묻지 않는다.
        [UnityTest]
        public IEnumerator LevelUpWhenFullDoesNotAskToDiscard()
        {
            var owned = Pool(10);
            foreach (var skill in owned) inventory.TryStore(skill, 1, out _);
            session.TryBegin("knight", Catalog(new[] { owned[2] }));
            yield return null;
            Button(Cards[0]).onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed));
            Assert.That(inventory.Slots[2].Level, Is.EqualTo(2));
            Assert.That(Open, Is.False);
            Assert.That(Paused("Selection"), Is.False);
        }

        [UnityTest]
        public IEnumerator MenuPauseSurvivesChoiceAndNewRunClearsSelectionWalletAndInventory()
        {
            var resetObject = New("UIRunReset");
            resetObject.SetActive(false);
            var reset = resetObject.AddComponent(Type("SoulShift.Core.RunInventoryReset"));
            Set(reset, "gameFlow", flow); Set(reset, "inventory", inventory);
            Set(reset, "wallet", wallet); Set(reset, "selection", binding);
            resetObject.SetActive(true);
            yield return null;
            Set(flow, "allowMenuDuringSelection", true);
            session.TryBegin("knight", Catalog(Pool(5)));
            Escape();
            Button(Cards[2]).onClick.Invoke();
            Assert.That(Paused("Menu"), Is.True);
            Assert.That(Paused("Selection"), Is.False);
            Escape();
            wallet.TryAdd(100);
            session.TryBegin("knight", Catalog(Pool(2)));
            Assert.That(Open, Is.True);
            Assert.That(Call(flow, "BackToStart"), Is.EqualTo(true));
            Assert.That(Open, Is.False);
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            Assert.That(inventory.Count, Is.Zero);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Idle));
            Assert.That(Open, Is.False);
        }

        [UnityTest]
        public IEnumerator EscapeWithMenuDisabledKeepsSelectionPaused()
        {
            Set(flow, "allowMenuDuringSelection", false);
            session.TryBegin("knight", Catalog(Pool(1)));
            yield return null;
            Escape();
            Assert.That(Open, Is.True);
            Assert.That(Paused("Selection"), Is.True);
            Assert.That(Paused("Menu"), Is.False);
            Button(Cards[0]).onClick.Invoke();
            Assert.That(Paused("Selection"), Is.False);
        }

        [UnityTest]
        public IEnumerator ProductionDescriptionsFitAndThreeCardPreviewRendersAt640By360()
        {
            var paths = AssetDatabase.FindAssets("t:SkillDefinition", new[] { "Assets/Scenes/Test/SkillSelection" });
            Assert.That(paths.Length, Is.EqualTo(12));
            session.TryBegin("knight", Catalog(Pool(5)));
            yield return null;
            var text = Field<Text>(Cards[0], "descriptionText");
            foreach (var guid in paths)
            {
                var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(skill.IsValid, Is.True, skill.name);
                for (var level = 1; level <= 10; level++)
                {
                    Assert.That(skill.TryGetLevelData(level, out var data), Is.True);
                    text.text = data.Description;
                    Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height), skill.name + " Lv" + level);
                }
            }
            var preview = Pool(5);
            inventory.ResetInventory();
            inventory.TryStore(preview[1], 9, out _);
            session.TryBegin("knight", Catalog(preview));
            yield return null;
            CapturePreview("three-cards");
        }

        // ---- 키보드 조작 (#370, AD-U01)

        [UnityTest]
        public IEnumerator KeyboardMovesCardFocusAndConfirmsWithSpace()
        {
            Set(controller, "inputIgnoreSeconds", 0f);
            var pool = Pool(5);
            session.TryBegin("knight", Catalog(pool));
            yield return null;
            var expected = session.Candidates[2];
            Press(Key.Space);
            Assert.That(Open, Is.True, "고른 카드가 없으면 확정되지 않는다.");
            Assert.That(inventory.Count, Is.Zero);
            Press(Key.A);
            Assert.That(ChosenCard, Is.EqualTo(0), "첫 이동은 방향과 무관하게 첫 카드");
            Press(Key.LeftArrow);
            Assert.That(ChosenCard, Is.EqualTo(0), "왼쪽 끝에서 멈춘다.");
            Press(Key.D); Press(Key.RightArrow);
            Assert.That(ChosenCard, Is.EqualTo(2));
            for (var i = 0; i < 5; i++) Press(Key.D);
            Assert.That(ChosenCard, Is.EqualTo(2), "오른쪽 끝에서 멈춘다.");
            Press(Key.W); Press(Key.DownArrow);
            Assert.That(ChosenCard, Is.EqualTo(2), "카드는 한 줄이라 위·아래는 움직이지 않는다.");
            Press(Key.Space);
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(expected));
            Assert.That(Open, Is.False);
            Assert.That(Paused("Selection"), Is.False);
        }

        [UnityTest]
        public IEnumerator RerollKeyAndButtonUseTheSamePriceAndKeepSelectionOpen()
        {
            Set(controller, "inputIgnoreSeconds", 0f);
            session.TryBegin("knight", Catalog(Pool(5)));
            yield return null;
            var reroll = Field<Button>(controller, "rerollButton");
            Assert.That(reroll.gameObject.activeInHierarchy, Is.True);
            Assert.That(reroll.interactable, Is.False);
            var original = session.Candidates;
            wallet.TryAdd(9);
            Press(Key.R);
            Assert.That(session.Candidates, Is.SameAs(original));
            Assert.That(wallet.Balance, Is.EqualTo(9));

            wallet.TryAdd(11);
            Assert.That(reroll.interactable, Is.True);
            Press(Key.RightArrow);
            Press(Key.R);
            Assert.That(wallet.Balance, Is.EqualTo(10));
            Assert.That(ChosenCard, Is.EqualTo(-1));
            Assert.That(Open, Is.True);
            Assert.That(Paused("Selection"), Is.True);
            CollectionAssert.AreNotEquivalent(original, session.Candidates);
            for (var index = 0; index < 3; index++)
                Assert.That(Field<Text>(Cards[index], "nameText").text,
                    Is.EqualTo(session.Candidates[index].DisplayName));

            yield return null;
            var afterKey = session.Candidates;
            reroll.onClick.Invoke();
            CollectionAssert.AreNotEquivalent(afterKey, session.Candidates);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(reroll.interactable, Is.False);
            Assert.That(inventory.Count, Is.Zero);
        }

        [UnityTest]
        public IEnumerator CardPointerPressFromPreviousOfferCannotAcquireRerolledCard()
        {
            Set(controller, "inputIgnoreSeconds", 0f);
            wallet.TryAdd(10);
            session.TryBegin("knight", Catalog(Pool(5)));
            yield return null;

            var card = Button(Cards[0]);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            Press(Key.R);
            var newCard = session.Candidates[0];

            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(inventory.Count, Is.Zero);
            Assert.That(Open, Is.True);

            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(newCard));
            Assert.That(Open, Is.False);
        }

        [UnityTest]
        public IEnumerator KeyboardInputIsIgnoredRightAfterOpening()
        {
            var pool = Pool(3);
            session.TryBegin("knight", Catalog(pool));
            yield return null;
            Press(Key.D); Press(Key.Enter); Press(Key.Space);
            Assert.That(ChosenCard, Is.EqualTo(-1), "열린 직후(기본 0.3초)에는 키 입력을 받지 않는다.");
            Assert.That(inventory.Count, Is.Zero);
            Assert.That(Open, Is.True);
            yield return new WaitForSecondsRealtime(0.35f);
            Press(Key.D); Press(Key.Enter);
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(pool[0]));
        }

        [UnityTest]
        public IEnumerator KeyboardCoinChoiceConfirmsWithEnterOnce()
        {
            Set(controller, "inputIgnoreSeconds", 0f);
            var pool = Pool(5);
            foreach (var skill in pool) inventory.TryStore(skill, 10, out _);
            session.TryBegin("knight", Catalog(pool));
            yield return null;
            Press(Key.D);
            Assert.That(Open, Is.True);
            Press(Key.Enter); Press(Key.Enter);
            Assert.That(wallet.Balance, Is.EqualTo(10));
            Assert.That(Open, Is.False);
        }

        [UnityTest]
        public IEnumerator KeyboardReplacementMovesGridCancelsWithEscapeAndConfirmsWithEnter()
        {
            Set(controller, "inputIgnoreSeconds", 0f);
            Set(flow, "allowMenuDuringSelection", false);
            foreach (var skill in Pool(10)) inventory.TryStore(skill, 10, out _);
            var fresh = Skill("replacement");
            var catalog = Catalog(new[] { fresh });
            session.TryBegin("knight", catalog);
            yield return null;
            Press(Key.D); Press(Key.Enter);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Press(Key.Enter);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing), "고른 칸이 없으면 교체되지 않는다.");
            Press(Key.S);
            Assert.That(ChosenSlot, Is.EqualTo(0));
            Press(Key.DownArrow);
            Assert.That(ChosenSlot, Is.EqualTo(5));
            Press(Key.RightArrow);
            Assert.That(ChosenSlot, Is.EqualTo(6));
            Press(Key.S);
            Assert.That(ChosenSlot, Is.EqualTo(6), "아랫줄에서 더 내려가지 않는다.");
            Press(Key.Space);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing), "교체 화면은 Enter만 확정한다.");
            var old = inventory.Slots[6].Definition;
            Press(Key.Escape, true);
            Assert.That(Open, Is.False, "Esc는 교체를 취소한다.");
            Assert.That(inventory.Slots[6].Definition, Is.SameAs(old));
            Assert.That(Paused("Menu"), Is.False, "Esc가 일시정지 메뉴를 열지 않는다.");
            Assert.That(Paused("Selection"), Is.False);

            session.TryBegin("knight", catalog);
            Press(Key.D); Press(Key.Enter);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Press(Key.W); Press(Key.D); Press(Key.Enter);
            Assert.That(inventory.Slots[1].Definition, Is.SameAs(fresh));
            Assert.That(inventory.Slots[1].Level, Is.EqualTo(1));
            Assert.That(Open, Is.False);
        }

        // AD-SK02: 일반 선택창(후보 1~5장)의 취소 버튼과 Esc는 같은 결과를 낸다.
        [UnityTest]
        public IEnumerator CancelButtonAndEscapeGiveUpThisSelectionOnlyForOneToFiveCards([ValueSource(nameof(CancelModes))] bool useEscape,
            [Values(1, 3, 5)] int count)
        {
            Set(controller, "inputIgnoreSeconds", 0f);
            Set(flow, "allowMenuDuringSelection", false);
            var owned = Skill("owned_before");
            inventory.TryStore(owned, 3, out _);
            var catalog = Catalog(Pool(count));
            session.TryBegin("knight", catalog);
            yield return null;
            Assert.That(Open, Is.True);
            Assert.That(CancelButton.gameObject.activeInHierarchy, Is.True, "후보 1~5장 화면에는 취소 버튼이 있다.");
            var sessionId = session.SessionId;

            if (useEscape) Press(Key.Escape, true);
            else CancelButton.onClick.Invoke();

            Assert.That(Open, Is.False);
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Cancelled));
            Assert.That(Paused("Selection"), Is.False, "플레이가 재개된다.");
            Assert.That(Paused("Menu"), Is.False, "Esc가 일시정지 메뉴를 열지 않는다.");
            Assert.That(inventory.Count, Is.EqualTo(1), "빙의 중 보유 스킬은 그대로, 새 스킬은 없다.");
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(owned));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(3));
            Assert.That(wallet.Balance, Is.Zero, "코인도 지급하지 않는다.");
            Assert.That(session.SessionId, Is.EqualTo(sessionId));
            yield return null;
            Assert.That(Open, Is.False, "같은 빙의에서 선택창이 다시 열리지 않는다.");

            // 다음 빙의에서는 정상적으로 다시 열린다.
            session.TryBegin("knight", catalog);
            yield return null;
            Assert.That(Open, Is.True);
        }

        private static readonly bool[] CancelModes = { false, true };

        [UnityTest]
        public IEnumerator EscapeOnCoinOnlyScreenDoesNotCloseOrOpenMenu()
        {
            Set(controller, "inputIgnoreSeconds", 0f);
            Set(flow, "allowMenuDuringSelection", false);
            var pool = Pool(5);
            foreach (var skill in pool) inventory.TryStore(skill, 10, out _);
            session.TryBegin("knight", Catalog(pool));
            yield return null;
            Assert.That(Open, Is.True);
            Press(Key.Escape, true);
            Assert.That(Open, Is.True, "코인만 있는 화면은 Esc로 닫히지 않는다.");
            Assert.That(Paused("Selection"), Is.True);
            Assert.That(Paused("Menu"), Is.False, "Esc가 일시정지를 열지 않는다.");
            Assert.That(wallet.Balance, Is.Zero);
            Button(Cards[0]).onClick.Invoke();
            Assert.That(wallet.Balance, Is.EqualTo(10));
            Assert.That(Open, Is.False);
        }

        // 교체 화면의 취소는 기존대로 새 스킬만 포기하고 일반 선택창 취소와 섞이지 않는다(FR-S04).
        [UnityTest]
        public IEnumerator ReplacementCancelStaysSeparateFromSelectionCancel()
        {
            Set(controller, "inputIgnoreSeconds", 0f);
            for (var i = 0; i < SkillInventory.Capacity; i++) inventory.TryStore(Skill("full_" + i), 1, out _);
            session.TryBegin("knight", Catalog(Pool(2)));
            yield return null;
            Button(Cards[0]).onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Assert.That(CancelButton.gameObject.activeInHierarchy, Is.False, "교체 화면에서는 선택창 취소 버튼이 보이지 않는다.");
            Field<Button>(controller, "replaceCancelButton").onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Cancelled));
            Assert.That(Open, Is.False);
            Assert.That(inventory.Count, Is.EqualTo(SkillInventory.Capacity));
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void KeyboardFocusRulesClampInsideRowAndGrid()
        {
            var rules = Type("SoulShift.UI.SkillSelectionRules");
            int Row(int current, int count, int dx) => (int)rules.GetMethod("MoveInRow").Invoke(null, new object[] { current, count, dx });
            int Grid(int current, int dx, int dy) => (int)rules.GetMethod("MoveInGrid").Invoke(null, new object[] { current, 10, 5, dx, dy });
            Assert.That(Row(-1, 0, 1), Is.EqualTo(-1));
            Assert.That(Row(-1, 3, -1), Is.EqualTo(0));
            Assert.That(Row(2, 3, 1), Is.EqualTo(2));
            Assert.That(Row(1, 3, -1), Is.EqualTo(0));
            Assert.That(Grid(-1, 0, -1), Is.EqualTo(0));
            Assert.That(Grid(4, 1, 0), Is.EqualTo(4), "오른쪽 끝에서 다음 줄로 넘어가지 않는다.");
            Assert.That(Grid(4, 0, 1), Is.EqualTo(9));
            Assert.That(Grid(9, 0, 1), Is.EqualTo(9));
            Assert.That(Grid(5, -1, 0), Is.EqualTo(5), "왼쪽 끝에서 윗줄로 넘어가지 않는다.");
            Assert.That(Grid(7, 0, -1), Is.EqualTo(2));
            Assert.That(Grid(2, 0, -1), Is.EqualTo(2));
        }

        // PR #383 리뷰 P2: UI 모듈의 Submit(Enter)도 열린 직후 잠금 시간에는 막혀야 한다.
        // 실제 EventSystem + InputSystemUIInputModule로 Enter를 보내 LateUpdate를 거치지 않는 경로를 확인한다.
        [UnityTest]
        public IEnumerator UiSubmitRespectsOpeningGuardAndWorksAfterIt()
        {
            var settings = InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var eventSystem = New("UIEventSystem");
            var system = eventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventSystem.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            try
            {
                yield return null;
                var pool = Pool(3);
                session.TryBegin("knight", Catalog(pool));
                yield return null;

                // 카드 버튼에 포커스를 둔다(키보드로 카드를 고른 상태). 칸 클릭이 곧 획득이라(#634) Submit이 바로 획득이 된다.
                var card = Button(Cards[0]).gameObject;
                system.SetSelectedGameObject(card);

                // 잠금 시간(기본 0.3초) 안에 Enter: UI 모듈이 Submit을 보내도 획득되지 않는다.
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(inventory.Count, Is.Zero, "열린 직후 Enter(UI Submit)로는 획득되지 않는다.");
                Assert.That(Open, Is.True);

                // 잠금이 끝난 뒤에는 같은 Enter로 획득된다.
                yield return new WaitForSecondsRealtime(0.35f);
                system.SetSelectedGameObject(card);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter));
                yield return null; yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(inventory.Count, Is.EqualTo(1), "잠금이 끝나면 Enter로 획득된다.");
                Assert.That(inventory.Slots[0].Definition, Is.SameAs(pool[0]));
                Assert.That(Open, Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousEditor;
            }
        }

        // 리뷰(#463 4차): 상자 선택창 위에 스킬 선택창이 열린 상태에서 Esc로 스킬 선택을 취소하면, 스킬 창이 보유자에서 빠진 직후
        // 아래 상자 창이 최신 보유자가 되어 같은 Esc로 닫혔다. 두 창의 LateUpdate 순서는 정해져 있지 않으므로 두 순서를 모두 본다.
        [UnityTest]
        public IEnumerator EscapeOnSkillScreenAboveChestScreenClosesOnlyTheSkillScreen([Values(true, false)] bool chestReadsFirst)
        {
            var chestPanel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ChestPrefab), canvas.transform);
            cleanup.Add(chestPanel);
            chestPanel.SetActive(false);
            var chest = chestPanel.GetComponent(Type("SoulShift.UI.ChestSelectionController"));
            Set(chest, "gameFlow", flow);
            chestPanel.SetActive(true);
            var deferred = 0;
            Action onDeferred = () => deferred++;
            Assert.That((bool)chest.GetType().GetMethod("Open").Invoke(chest, new object[] { GrantedChestChoice(), onDeferred }), Is.True);

            session.TryBegin("knight", Catalog(Pool(3)));
            yield return null;
            Assert.That(Open, Is.True, "스킬 선택창이 상자 창 위에 열린다.");
            yield return new WaitForSecondsRealtime(0.35f); // 두 창 모두 열린 직후 키 무시 시간이 지나도록

            PressOn(Key.Escape, chestReadsFirst ? new[] { chest, controller } : new[] { controller, chest });
            Assert.That(Open, Is.False, "Esc는 맨 위 스킬 선택창을 닫는다.");
            Assert.That((bool)chest.GetType().GetProperty("IsOpen").GetValue(chest), Is.True, "같은 Esc로 아래 상자 창까지 닫히지 않는다.");
            Assert.That(deferred, Is.Zero);
            Assert.That(Paused("Selection"), Is.True, "상자 창의 선택 정지가 남는다.");
        }

        // 리뷰(#497): 다른 키(W)를 누른 채 Esc를 누르면 anyKey.wasPressedThisFrame이 false라 두 창이 모두 점유를 건너뛰고 함께 닫혔다.
        [UnityTest]
        public IEnumerator EscapeWithAnotherKeyHeldStillClosesOnlyTheTopScreen([Values(true, false)] bool chestReadsFirst)
        {
            var chestPanel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ChestPrefab), canvas.transform);
            cleanup.Add(chestPanel);
            chestPanel.SetActive(false);
            var chest = chestPanel.GetComponent(Type("SoulShift.UI.ChestSelectionController"));
            Set(chest, "gameFlow", flow);
            chestPanel.SetActive(true);
            var deferred = 0;
            Action onDeferred = () => deferred++;
            Assert.That((bool)chest.GetType().GetMethod("Open").Invoke(chest, new object[] { GrantedChestChoice(), onDeferred }), Is.True);

            session.TryBegin("knight", Catalog(Pool(3)));
            yield return null;
            Assert.That(Open, Is.True);
            yield return new WaitForSecondsRealtime(0.35f);

            PressOn(Key.Escape, chestReadsFirst ? new[] { chest, controller } : new[] { controller, chest }, Key.W);
            Assert.That(Open, Is.False, "Esc는 맨 위 스킬 선택창을 닫는다.");
            Assert.That((bool)chest.GetType().GetProperty("IsOpen").GetValue(chest), Is.True, "W를 누른 채여도 같은 Esc로 아래 상자 창까지 닫히지 않는다.");
            Assert.That(deferred, Is.Zero);
        }

        private const string ChestPrefab = "Assets/_Project/Prefabs/UI/ChestSelectionPanel.prefab";

        private static Delegate GrantedChestChoice()
        {
            var outcome = Type("SoulShift.UI.ChestChoiceOutcome");
            var index = System.Linq.Expressions.Expression.Parameter(typeof(int), "index");
            var granted = System.Linq.Expressions.Expression.Constant(Enum.Parse(outcome, "Granted"), outcome);
            return System.Linq.Expressions.Expression.Lambda(typeof(Func<,>).MakeGenericType(typeof(int), outcome), granted, index).Compile();
        }

        // 가상 키보드로 키를 한 번 눌렀다 떼고, 그 입력 갱신에서 주어진 화면들의 LateUpdate를 그 순서대로 돌린다.
        // held를 주면 그 키를 먼저 누른 채로 두고(한 번 갱신) key를 함께 누른다.
        private static void PressOn(Key key, Component[] screens, Key held = Key.None)
        {
            var settings = InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                if (held != Key.None)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(held));
                    InputSystem.Update();
                }

                InputSystem.QueueStateEvent(keyboard, held != Key.None ? new KeyboardState(held, key) : new KeyboardState(key));
                InputSystem.Update();
                Assert.That(keyboard[key].wasPressedThisFrame, Is.True, "Virtual key must reach the game input update.");
                if (held != Key.None) Assert.That(keyboard.anyKey.wasPressedThisFrame, Is.False, "재현 조건: 다른 키를 누른 채면 anyKey는 이번에 눌린 것이 아니다.");
                foreach (var screen in screens)
                    screen.GetType().GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(screen, null);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousEditor;
            }
        }

        // ── #752: 카드 3장에 맞춘 패널. 모든 요소가 안쪽 테두리(가장자리에서 24px) 안에 들어가고 여백이 크지 않다 ──
        private const float InnerBorder = 24f;

        private RectTransform Frame => (RectTransform)panel.transform.Find("Frame");

        // 프레임 로컬 좌표(왼쪽 아래 기준)의 사각형.
        private Rect InFrame(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var min = (Vector2)Frame.InverseTransformPoint(corners[0]) - Frame.rect.min;
            var max = (Vector2)Frame.InverseTransformPoint(corners[2]) - Frame.rect.min;
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void AssertInsideInnerBorder(Component element, string label)
        {
            var rect = InFrame((RectTransform)element.transform);
            var size = Frame.rect.size;
            const float tolerance = 0.5f;
            Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(InnerBorder - tolerance), label + " 왼쪽이 안쪽 테두리 안에 있다.");
            Assert.That(rect.xMax, Is.LessThanOrEqualTo(size.x - InnerBorder + tolerance), label + " 오른쪽이 안쪽 테두리 안에 있다.");
            Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(InnerBorder - tolerance), label + " 아래가 안쪽 테두리 안에 있다.");
            Assert.That(rect.yMax, Is.LessThanOrEqualTo(size.y - InnerBorder + tolerance), label + " 위가 안쪽 테두리 안에 있다.");
        }

        [UnityTest]
        public IEnumerator ThreeCardLayoutFitsInsideInnerBorderWithSmallSideMargins()
        {
            Assert.That(session.TryBegin("knight", Catalog(Pool(5))), Is.True);
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(Frame.rect.width, Is.LessThanOrEqualTo(460f), "패널은 카드 3장 폭에 맞춘다(전 620).");
            CapturePreview("layout752_choose");

            var cards = Cards.Take(3).Select(c => (RectTransform)Button(c).transform).ToArray();
            foreach (var card in cards) AssertInsideInnerBorder(card, card.name);
            var left = InFrame(cards[0]).xMin - InnerBorder;
            var right = Frame.rect.width - InnerBorder - InFrame(cards[2]).xMax;
            Assert.That(left, Is.LessThanOrEqualTo(12f), "카드 왼쪽 빈 공간이 작다.");
            Assert.That(right, Is.EqualTo(left).Within(1f), "카드 줄은 가운데에 있다.");

            AssertInsideInnerBorder(Field<Text>(controller, "chooseHintText"), "안내 문구");
            AssertInsideInnerBorder(Field<Text>(controller, "keyGuideText"), "조작 안내");
            AssertInsideInnerBorder(CancelButton, "취소 버튼");
            var reroll = panel.transform.Find("Frame/ChooseGroup/RerollButton");
            Assert.That(reroll != null && reroll.gameObject.activeInHierarchy, Is.True, "후보가 3장보다 많으면 리롤 버튼이 보인다.");
            AssertInsideInnerBorder(reroll, "리롤 버튼");
            // #766: 버튼에는 비용, 조작 안내에는 R 키. 글씨는 버튼·안내 줄 폭 안에 모두 들어간다.
            var rerollLabel = reroll.GetComponentInChildren<Text>(true);
            Assert.That(rerollLabel.text, Is.EqualTo("리롤(10코인)"));
            Assert.That(rerollLabel.preferredWidth, Is.LessThanOrEqualTo(((RectTransform)reroll).rect.width), "리롤 글씨가 버튼 안에 다 들어간다.");
            var keyGuide = Field<Text>(controller, "keyGuideText");
            Assert.That(keyGuide.text, Does.Contain("R 리롤"), "리롤이 보이면 조작 안내에 R 키를 적는다.");
            Assert.That(keyGuide.preferredWidth, Is.LessThanOrEqualTo(keyGuide.rectTransform.rect.width), "조작 안내 글씨가 줄 폭 안에 다 들어간다.");
            var pairCenter = (InFrame((RectTransform)reroll).xMin + InFrame((RectTransform)CancelButton.transform).xMax) / 2f;
            Assert.That(pairCenter, Is.EqualTo(Frame.rect.width / 2f).Within(1f), "리롤·취소 버튼 한 쌍이 가운데에 있다.");
            Assert.That(InFrame((RectTransform)reroll).xMax, Is.LessThan(InFrame((RectTransform)CancelButton.transform).xMin), "두 버튼이 겹치지 않는다.");
            Assert.That(InFrame((RectTransform)CancelButton.transform).yMax, Is.LessThan(InFrame(Field<Text>(controller, "chooseHintText").rectTransform).yMin), "버튼은 안내 문구 아래에 있다.");
            Assert.That(InFrame(Field<Text>(controller, "keyGuideText").rectTransform).yMax, Is.LessThanOrEqualTo(InFrame((RectTransform)CancelButton.transform).yMin), "조작 안내는 버튼 아래에 있다.");
        }

        [UnityTest]
        public IEnumerator EveryRealSkillDescriptionFitsInsideCard()
        {
            Assert.That(session.TryBegin("knight", Catalog(Pool(3))), Is.True);
            yield return null;
            var description = Field<Text>(Cards[0], "descriptionText");
            var newCardDescription = Field<Text>(Field<object>(controller, "newSkillCard"), "descriptionText");
            var checkedCount = 0;
            var tallest = 0f;
            var tallestName = string.Empty;
            foreach (var guid in AssetDatabase.FindAssets("t:SkillDefinition"))
            {
                var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (skill == null) continue;
                for (var level = 1; level <= SkillDefinition.MaxLevel; level++)
                {
                    // 카드는 SkillSelectionRules.Description(= 레벨 데이터의 Description)을 그대로 보여 준다.
                    var text = skill.TryGetLevelData(level, out var data) ? data.Description : null;
                    if (string.IsNullOrEmpty(text)) continue;
                    foreach (var target in new[] { description, newCardDescription })
                    {
                        target.text = text;
                        if (target.preferredHeight > tallest) { tallest = target.preferredHeight; tallestName = $"{skill.name} Lv{level}"; }
                    }
                    checkedCount++;
                }
            }
            Assert.That(checkedCount, Is.GreaterThan(0));
            Assert.That(tallest, Is.LessThanOrEqualTo(description.rectTransform.rect.height + 0.5f), $"가장 긴 설명({tallestName})이 카드 밖으로 넘친다.");
            Assert.That(tallest, Is.LessThanOrEqualTo(newCardDescription.rectTransform.rect.height + 0.5f), $"가장 긴 설명({tallestName})이 교체 화면 카드 밖으로 넘친다.");
        }

        [UnityTest]
        public IEnumerator OneTwoCardAndCoinScreensStayCenteredInsideBorder()
        {
            for (var count = 1; count <= 2; count++)
            {
                Assert.That(session.TryBegin("knight", Catalog(Pool(count))), Is.True);
                yield return null;
                Canvas.ForceUpdateCanvases();
                var first = InFrame((RectTransform)Button(Cards[0]).transform);
                var last = InFrame((RectTransform)Button(Cards[count - 1]).transform);
                Assert.That((first.xMin + last.xMax) / 2f, Is.EqualTo(Frame.rect.width / 2f).Within(1f), $"{count}장도 가운데에 있다.");
                AssertInsideInnerBorder(CancelButton, $"{count}장 취소 버튼");
                Assert.That(panel.transform.Find("Frame/ChooseGroup/RerollButton")?.gameObject.activeInHierarchy ?? false, Is.False);
                Assert.That(InFrame((RectTransform)CancelButton.transform).center.x, Is.EqualTo(Frame.rect.width / 2f).Within(1f), "리롤이 없으면 취소 버튼 하나가 가운데에 있다.");
                Assert.That(Field<Text>(controller, "keyGuideText").text, Does.Not.Contain("R 리롤"), "리롤이 없으면 조작 안내에 R 키를 적지 않는다(#766).");
                CancelButton.onClick.Invoke();
                yield return null;
            }

            var pool = Pool(3);
            foreach (var skill in pool) inventory.TryStore(skill, SkillDefinition.MaxLevel, out _);
            Assert.That(session.TryBegin("knight", Catalog(pool)), Is.True);
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(session.HasCoinReward, Is.True);
            var coin = InFrame((RectTransform)Button(Cards[0]).transform);
            CapturePreview("layout752_coin");
            Assert.That(coin.center.x, Is.EqualTo(Frame.rect.width / 2f).Within(1f), "코인 카드 한 장도 가운데에 있다.");
            AssertInsideInnerBorder(Button(Cards[0]), "코인 카드");
            AssertInsideInnerBorder(Field<Text>(controller, "keyGuideText"), "코인 화면 조작 안내");
        }

        [UnityTest]
        public IEnumerator ReplaceScreenFitsInsideInnerBorder()
        {
            foreach (var skill in Pool(10)) inventory.TryStore(skill, 10, out _);
            session.TryBegin("knight", Catalog(new[] { Skill("replacement") }));
            yield return null;
            Button(Cards[0]).onClick.Invoke();
            yield return null;
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Canvas.ForceUpdateCanvases();
            CapturePreview("layout752_replace");
            AssertInsideInnerBorder(Field<Image>(Field<object>(controller, "newSkillCard"), "frame"), "새 스킬 카드");
            var slots = Field<Array>(controller, "slots").Cast<object>().ToArray();
            foreach (var slot in slots) AssertInsideInnerBorder(Field<Button>(slot, "button"), "보유 스킬 칸");
            AssertInsideInnerBorder(Field<Button>(controller, "replaceConfirmButton"), "버리기 버튼");
            AssertInsideInnerBorder(Field<Button>(controller, "replaceCancelButton"), "교체 취소 버튼");
            AssertInsideInnerBorder(Field<Text>(controller, "replaceInfoText"), "교체 안내");
            AssertInsideInnerBorder(Field<Text>(controller, "keyGuideText"), "교체 화면 조작 안내");
        }

        private int ChosenCard => Field<int>(controller, "chosenCard");
        private int ChosenSlot => Field<int>(controller, "chosenSlot");

        // 가상 키보드로 키를 한 번 눌렀다 뗀다. 그 프레임의 키 처리(필요하면 GameFlow.Update 먼저, 그다음 선택 화면)를 직접 돌린다.
        private void Press(Key key, bool alsoFlow = false)
        {
            var settings = InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                InputSystem.Update();
                Assert.That(keyboard[key].wasPressedThisFrame, Is.True, "Virtual key must reach the game input update.");
                // 엔진 순서대로 GameFlow.Update가 먼저, 선택 화면의 LateUpdate가 나중이다.
                if (alsoFlow) flow.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(flow, null);
                controller.GetType().GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(controller, null);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousEditor;
            }
        }

        private void CapturePreview(string label)
        {
            var output = Environment.GetEnvironmentVariable("SOULSHIFT_UI_PREVIEW");
            if (string.IsNullOrEmpty(output)) return;
            var camera = New("PreviewCamera").AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 180;
            camera.transform.position = new Vector3(0, 0, -10);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .18f, .14f);
            var rt = new RenderTexture(640, 360, 24); cleanup.Add(rt);
            camera.targetTexture = rt;
            var c = canvas.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = camera; c.planeDistance = 1;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            var texture = new Texture2D(640, 360, TextureFormat.RGB24, false); cleanup.Add(texture);
            var previous = RenderTexture.active; RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); texture.Apply(); RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output), label + ".png"), texture.EncodeToPNG());
            camera.targetTexture = null;
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.worldCamera = null;
        }

        private object[] Cards => Field<Array>(controller, "cards").Cast<object>().ToArray();
        private Button CancelButton => Field<Button>(controller, "chooseCancelButton");
        private bool Open => (bool)controller.GetType().GetProperty("IsOpen").GetValue(controller);
        private static Button Button(object card) => Field<Button>(card, "button");
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static Type Type(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType(name)).First(x => x != null);
        private static object Call(object target, string name) => target.GetType().GetMethod(name, System.Type.EmptyTypes).Invoke(target, null);
        private object PauseCommand(string command, string reason)
        {
            var type = Type("SoulShift.Core.PauseReason");
            return flow.GetType().GetMethod(command, new[] { type }).Invoke(flow, new[] { Enum.Parse(type, reason) });
        }
        private bool Paused(string reason) => (bool)PauseCommand("IsPausedFor", reason);
        private void Escape()
        {
            var settings = InputSystem.settings;
            var previousBackground = settings.backgroundBehavior;
            var previousEditor = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                InputSystem.Update();
                Assert.That(keyboard.escapeKey.wasPressedThisFrame, Is.True, "Virtual ESC must reach the game input update.");
                flow.GetType().GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(flow, null);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackground;
                settings.editorInputBehaviorInPlayMode = previousEditor;
            }
        }
        private GameObject New(string name) { var go = new GameObject(name); cleanup.Add(go); return go; }
        private SkillDefinition[] Pool(int count) => Enumerable.Range(0, count).Select(i => Skill("choice_" + i)).ToArray();
        private SkillDefinition Skill(string id)
        {
            var sources = new[]
            {
                RealSkill,
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Mage/Skill_MageChainLightning.asset",
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Assassin/Skill_Assassin_DeathMark.asset",
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Golem/Skill_GolemEarthPulse.asset",
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_FallingSwords.asset"
            };
            int.TryParse(id.Substring(id.LastIndexOf('_') + 1), out var index);
            var skill = Object.Instantiate(AssetDatabase.LoadAssetAtPath<SkillDefinition>(sources[index % sources.Length])); cleanup.Add(skill);
            var so = new SerializedObject(skill); so.FindProperty("id").stringValue = id;
            so.ApplyModifiedPropertiesWithoutUndo(); return skill;
        }
        private BodySkillCandidateCatalog Catalog(SkillDefinition[] pool)
        {
            var catalog = ScriptableObject.CreateInstance<BodySkillCandidateCatalog>(); cleanup.Add(catalog);
            var so = new SerializedObject(catalog); var bodies = so.FindProperty("bodies"); bodies.arraySize = 1;
            var body = bodies.GetArrayElementAtIndex(0); body.FindPropertyRelative("bodyId").stringValue = "knight";
            var candidates = body.FindPropertyRelative("candidates"); candidates.arraySize = pool.Length;
            for (var i = 0; i < pool.Length; i++) candidates.GetArrayElementAtIndex(i).objectReferenceValue = pool[i];
            so.ApplyModifiedPropertiesWithoutUndo(); return catalog;
        }
    }
}
#endif
