#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>보스 상자 일회용 환경 공격 선택창(#461): 받음·슬롯 없음·닫기(미룸)·재개방·정지·키보드.</summary>
    public sealed class ChestSelectionPlayModeTests
    {
        private const string Prefab = "Assets/_Project/Prefabs/UI/ChestSelectionPanel.prefab";
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);
        private static T Get<T>(object obj, string name) => (T)obj.GetType().GetProperty(name, Flags).GetValue(obj);
        private static T Field<T>(object obj, string name) => (T)obj.GetType().GetField(name, Flags).GetValue(obj);

        private readonly List<Object> cleanup = new List<Object>();
        private Component flow, controller;
        private Keyboard keyboard;
        private InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;
        private InputSettings.BackgroundBehavior oldBackground;
        private readonly List<int> chosen = new List<int>();
        private int deferredCount;
        private string nextOutcome = "Granted";

        [UnitySetUp]
        public IEnumerator Setup()
        {
            // NUnit은 테스트 클래스 인스턴스를 재사용하므로 기록 값을 매번 비운다.
            chosen.Clear();
            deferredCount = 0;
            nextOutcome = "Granted";
            var flowObject = new GameObject("ChestFlow");
            cleanup.Add(flowObject);
            flow = flowObject.AddComponent(Find("Core.GameFlow"));
            flow.GetType().GetField("logTransitions", Flags)?.SetValue(flow, false);
            var canvas = new GameObject("ChestCanvas", typeof(Canvas));
            cleanup.Add(canvas);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var panel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), canvas.transform);
            panel.SetActive(false);
            controller = panel.GetComponent(Find("UI.ChestSelectionController"));
            controller.GetType().GetField("gameFlow", Flags).SetValue(controller, flow);
            panel.SetActive(true);
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));

            oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>("ChestVirtualKB");
            yield return null;
        }

        [TearDown]
        public void Teardown()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
            InputSystem.settings.backgroundBehavior = oldBackground;
            foreach (var item in cleanup) if (item != null) Object.DestroyImmediate(item);
            cleanup.Clear();
            Time.timeScale = 1f;
        }

        private bool Open()
        {
            var outcomeType = Find("UI.ChestChoiceOutcome");
            var funcType = typeof(Func<,>).MakeGenericType(typeof(int), outcomeType);
            var choose = Delegate.CreateDelegate(funcType, this, GetType().GetMethod(nameof(OnChoose), BindingFlags.Instance | BindingFlags.NonPublic)
                .MakeGenericMethod(outcomeType));
            Action deferred = () => deferredCount++;
            return (bool)Call(controller, "Open", choose, deferred);
        }

        private T OnChoose<T>(int index)
        {
            chosen.Add(index);
            return (T)Enum.Parse(typeof(T), nextOutcome);
        }

        private bool IsOpen => Get<bool>(controller, "IsOpen");
        private string State => Get<object>(flow, "State").ToString();
        private bool PausedFor(string reason) => (bool)Call(flow, "IsPausedFor", Enum.Parse(Find("Core.PauseReason"), reason));
        private string Hint => Field<Text>(controller, "hintText").text;

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        [UnityTest]
        public IEnumerator OpenShowsThreeAttacksAndPausesForSelection()
        {
            Assert.That(Open(), Is.True);
            Assert.That(IsOpen, Is.True);
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(PausedFor("Selection"), Is.True, "선택 화면 정지로 멈춘다(HUD도 숨는다, #442).");
            var cards = (Array)controller.GetType().GetField("cards", Flags).GetValue(controller);
            var names = cards.Cast<object>().Select(c => ((Text)c.GetType().GetField("nameText").GetValue(c)).text).ToArray();
            Assert.That(names, Is.EqualTo(new[] { "화로 불꽃", "감시 광선", "영혼 균열" }), "순서는 EnvironmentAttackKind와 같다.");
            foreach (var card in cards)
                Assert.That(((Image)card.GetType().GetField("icon").GetValue(card)).sprite, Is.Not.Null, "32px 아이콘이 있다.");
            Assert.That(Field<Button>(controller, "confirmButton").interactable, Is.False, "고르기 전에는 받을 수 없다.");
            Assert.That(Open(), Is.False, "이미 열려 있으면 다시 열지 않는다.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator GrantedClosesAndResumesWithoutDeferral()
        {
            Assert.That(Open(), Is.True);
            Call(controller, "Choose", 1);
            Call(controller, "Confirm");
            Assert.That(chosen, Is.EqualTo(new[] { 1 }), "고른 번호를 넘긴다.");
            Assert.That(IsOpen, Is.False);
            Assert.That(State, Is.EqualTo("Play"), "받으면 닫고 진행한다.");
            Assert.That(deferredCount, Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SlotsFullKeepsWindowOpenWithHintThenAnotherCardCanBeTaken()
        {
            Assert.That(Open(), Is.True);
            nextOutcome = "SlotsFull";
            Call(controller, "Choose", 0);
            Call(controller, "Confirm");
            Assert.That(IsOpen, Is.True, "슬롯이 없으면 창을 닫지 않는다.");
            Assert.That(PausedFor("Selection"), Is.True);
            Assert.That(Hint, Is.EqualTo(Field<string>(controller, "slotsFullHint")));

            nextOutcome = "KindFull";
            Call(controller, "Confirm");
            Assert.That(Hint, Is.EqualTo(Field<string>(controller, "kindFullHint")));

            // 같은 종류를 이미 가진 카드라면 받을 수 있다(받는 쪽 판단).
            nextOutcome = "Granted";
            Call(controller, "Choose", 2);
            Call(controller, "Confirm");
            Assert.That(IsOpen, Is.False);
            Assert.That(chosen, Is.EqualTo(new[] { 0, 0, 2 }));
            Assert.That(deferredCount, Is.Zero);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CloseButtonDefersOnceAndWindowCanReopen()
        {
            Assert.That(Open(), Is.True);
            Field<Button>(controller, "closeButton").onClick.Invoke();
            Assert.That(IsOpen, Is.False);
            Assert.That(deferredCount, Is.EqualTo(1), "닫으면 선택을 미룬 것으로 한 번 알린다(상자가 남는다).");
            Assert.That(State, Is.EqualTo("Play"));

            Assert.That(Open(), Is.True, "같은 상자에서 다시 열 수 있다.");
            Assert.That(Get<int>(controller, "ChosenIndex"), Is.EqualTo(-1), "다시 열면 고른 카드가 초기화된다.");
            Call(controller, "Choose", 0);
            Call(controller, "Confirm");
            Assert.That(chosen, Is.EqualTo(new[] { 0 }));
            Assert.That(deferredCount, Is.EqualTo(1));
            yield return null;
        }

        // ── #692 보스 상자 보상 화면: 확인 버튼만, 열린 직후 0.5초는 마우스·키보드 확인을 막는다 ──
        private int rewardConfirmCount, rewardDismissCount;

        private T OnRewardConfirm<T>()
        {
            rewardConfirmCount++;
            return (T)Enum.Parse(typeof(T), "Claimed");
        }

        private bool OpenReward(int coins = 30)
        {
            rewardConfirmCount = rewardDismissCount = 0;
            var contextType = Type.GetType("SoulShift.Bosses.BossChestRewardContext, SoulShift.Bosses", true);
            var resultType = Type.GetType("SoulShift.Bosses.BossChestConfirmResult, SoulShift.Bosses", true);
            var sessionType = Type.GetType("SoulShift.Bosses.BossChestRewardSession, SoulShift.Bosses", true);
            var context = Activator.CreateInstance(contextType, 0, Vector2.zero, coins, 20, 0);
            var confirm = Delegate.CreateDelegate(typeof(Func<>).MakeGenericType(resultType), this,
                GetType().GetMethod(nameof(OnRewardConfirm), BindingFlags.Instance | BindingFlags.NonPublic).MakeGenericMethod(resultType));
            Action dismiss = () => rewardDismissCount++;
            var session = Activator.CreateInstance(sessionType, context, confirm, dismiss);
            return (bool)Call(controller, "OpenReward", session, null);
        }

        private Button ConfirmButton => Field<Button>(controller, "confirmButton");
        private Button CloseButton => Field<Button>(controller, "closeButton");

        [UnityTest]
        public IEnumerator RewardScreenHidesCloseButtonAndBlocksMouseAndKeysForHalfSecond()
        {
            Assert.That(OpenReward(), Is.True);
            Assert.That(CloseButton.gameObject.activeSelf, Is.False, "보상 화면은 확인 버튼만 둔다(#692).");
            Assert.That(ConfirmButton.interactable, Is.False, "열린 직후에는 확인 버튼이 꺼져 있다.");

            ConfirmButton.onClick.Invoke();
            yield return Press(Key.Enter);
            yield return Press(Key.Space);
            Assert.That(rewardConfirmCount, Is.EqualTo(0), "0.5초 안의 마우스·Enter·Space 확인은 무시한다.");
            Assert.That(IsOpen, Is.True);

            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(ConfirmButton.interactable, Is.False, "스킬 선택창의 0.3초가 아니라 0.5초를 쓴다.");
            yield return Press(Key.Enter);
            Assert.That(rewardConfirmCount, Is.EqualTo(0));

            yield return new WaitForSecondsRealtime(0.25f);
            yield return null;
            Assert.That(ConfirmButton.interactable, Is.True, "0.5초가 지나면 확인 버튼이 켜진다.");
            ConfirmButton.onClick.Invoke();
            Assert.That(rewardConfirmCount, Is.EqualTo(1), "마우스로 확인하면 한 번 받는다.");
            Assert.That(IsOpen, Is.False);
            Assert.That(State, Is.EqualTo("Play"));
        }

        private Image CardIcon(int index)
        {
            var card = Field<Array>(controller, "cards").GetValue(index);
            return (Image)card.GetType().GetField("icon", Flags).GetValue(card);
        }

        [UnityTest]
        public IEnumerator RewardCoinCardShowsCoinIconLikeOtherCards()
        {
            Assert.That(OpenReward(), Is.True);
            var coin = CardIcon(1);
            Assert.That(coin.enabled, Is.True, "코인 카드에 아이콘이 보인다(#754).");
            Assert.That(coin.sprite, Is.Not.Null);
            StringAssert.Contains("Coin", coin.sprite.name);
            Assert.That(coin.rectTransform.rect.size, Is.EqualTo(CardIcon(0).rectTransform.rect.size), "다른 카드와 같은 아이콘 칸을 쓴다.");
            yield return Press(Key.Escape);
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Press(Key.Escape);
            Assert.That(IsOpen, Is.False);

            Assert.That(OpenReward(coins: 0), Is.True, "코인을 이미 받은 상자를 다시 연 경우.");
            Assert.That(Field<Array>(controller, "cards").GetValue(1).GetType().GetField("levelText", Flags)
                .GetValue(Field<Array>(controller, "cards").GetValue(1)) is Text amount ? amount.text : null, Is.EqualTo("수령 완료"));
            Assert.That(CardIcon(1).enabled && CardIcon(1).sprite != null, Is.True, "수령 완료 상태에서도 아이콘이 남는다.");
        }

        private static float CenterX(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return (corners[0].x + corners[2].x) * 0.5f;
        }

        [UnityTest]
        public IEnumerator RewardScreenCentersConfirmButtonAndNormalScreenRestoresIt()
        {
            var frame = (RectTransform)ConfirmButton.transform.parent;
            var normalConfirm = ((RectTransform)ConfirmButton.transform).anchoredPosition;
            Assert.That(OpenReward(), Is.True);
            Canvas.ForceUpdateCanvases();
            Assert.That(CenterX((RectTransform)ConfirmButton.transform), Is.EqualTo(CenterX(frame)).Within(1f), "보상 화면의 확인 버튼은 패널 가운데에 있다(#692).");
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Press(Key.Escape);
            Assert.That(IsOpen, Is.False);

            Assert.That(Open(), Is.True);
            Assert.That(((RectTransform)ConfirmButton.transform).anchoredPosition, Is.EqualTo(normalConfirm), "일반 선택창은 확인 버튼을 원래 자리로 돌린다.");
            Assert.That(CloseButton.gameObject.activeSelf, Is.True);
        }

        [UnityTest]
        public IEnumerator RewardScreenSpaceConfirmsAfterDelayAndEscapeStillCloses()
        {
            Assert.That(OpenReward(), Is.True);
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Press(Key.Space);
            Assert.That(rewardConfirmCount, Is.EqualTo(1), "Space로도 받는다.");
            Assert.That(IsOpen, Is.False);

            Assert.That(OpenReward(), Is.True);
            yield return new WaitForSecondsRealtime(0.55f);
            yield return Press(Key.Escape);
            Assert.That(IsOpen, Is.False, "닫기 버튼은 감추지만 Esc 닫기는 남긴다.");
            Assert.That(rewardDismissCount, Is.EqualTo(1));
            Assert.That(rewardConfirmCount, Is.EqualTo(0));

            Assert.That(Open(), Is.True);
            Assert.That(CloseButton.gameObject.activeSelf, Is.True, "일반 선택창은 닫기 버튼을 다시 보인다.");
        }

        [UnityTest]
        public IEnumerator KeyboardIgnoresOpeningInputThenMovesConfirmsAndEscapeDefers()
        {
            Assert.That(Open(), Is.True);
            yield return Press(Key.D);
            yield return Press(Key.Enter);
            Assert.That(Get<int>(controller, "ChosenIndex"), Is.EqualTo(-1), "열린 직후 0.3초 입력은 무시한다(상자를 연 E·이동 입력).");
            Assert.That(chosen, Is.Empty);

            yield return new WaitForSecondsRealtime(0.35f);
            yield return Press(Key.RightArrow);
            Assert.That(Get<int>(controller, "ChosenIndex"), Is.EqualTo(0), "첫 이동은 첫 카드를 고른다.");
            yield return Press(Key.D);
            Assert.That(Get<int>(controller, "ChosenIndex"), Is.EqualTo(1));
            yield return Press(Key.Enter);
            Assert.That(chosen, Is.EqualTo(new[] { 1 }));
            Assert.That(IsOpen, Is.False);

            Assert.That(Open(), Is.True);
            yield return new WaitForSecondsRealtime(0.35f);
            yield return Press(Key.Escape);
            Assert.That(IsOpen, Is.False, "Esc는 닫기와 같다.");
            Assert.That(deferredCount, Is.EqualTo(1));
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(PausedFor("Menu"), Is.False, "같은 Esc로 Pause 메뉴가 열리지 않는다.");
        }

        [UnityTest]
        public IEnumerator RefusesOutsidePlayAndKeysAreIgnoredUnderPauseMenu()
        {
            Assert.That(Call(flow, "Pause", Enum.Parse(Find("Core.PauseReason"), "Menu")), Is.EqualTo(true));
            Assert.That(Open(), Is.False, "PLAY가 아니면 열지 않는다.");
            Call(flow, "Resume", Enum.Parse(Find("Core.PauseReason"), "Menu"));

            Assert.That(Open(), Is.True);
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(Call(flow, "Pause", Enum.Parse(Find("Core.PauseReason"), "Menu")), Is.EqualTo(true));
            yield return Press(Key.RightArrow);
            Assert.That(Get<int>(controller, "ChosenIndex"), Is.EqualTo(-1), "메뉴가 위에 있으면 키는 메뉴가 쓴다.");
            Call(flow, "Resume", Enum.Parse(Find("Core.PauseReason"), "Menu"));
            Assert.That(IsOpen, Is.True);
            Assert.That(PausedFor("Selection"), Is.True, "메뉴를 닫아도 선택창 정지는 남는다.");
        }

        [UnityTest]
        public IEnumerator ReceiverErrorClosesAsDeferredSoGameDoesNotStayPaused()
        {
            Assert.That(Open(), Is.True);
            nextOutcome = "NotAnOutcome"; // Enum.Parse가 예외를 던져 받는 쪽 오류를 흉내 낸다.
            LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("ArgumentException"));
            Call(controller, "Choose", 0);
            Call(controller, "Confirm");
            Assert.That(IsOpen, Is.False);
            Assert.That(deferredCount, Is.EqualTo(1), "오류면 미룬 것으로 닫는다.");
            Assert.That(State, Is.EqualTo("Play"));
            yield return null;
        }

        private object Reason(string name) => Enum.Parse(Find("Core.PauseReason"), name);

        [UnityTest]
        public IEnumerator DisablingWhileOpenReleasesOwnPauseAndDefersOnce()
        {
            // 리뷰(#463 P2): 열린 채 꺼지면 Selection 정지가 남아 영구 정지되고, 미룸이 오지 않아 상자가 잠겼다.
            Assert.That(Open(), Is.True);
            controller.gameObject.SetActive(false);
            Assert.That(PausedFor("Selection"), Is.False, "자기 정지를 놓는다.");
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(deferredCount, Is.EqualTo(1), "미룸을 한 번 알려 상자를 다시 열 수 있게 한다.");

            controller.gameObject.SetActive(true);
            Assert.That(IsOpen, Is.False);
            Assert.That(deferredCount, Is.EqualTo(1), "다시 켜도 미룸을 또 알리지 않는다.");
            Assert.That(Open(), Is.True, "다시 열 수 있다.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator ClosingKeepsSelectionPauseWhileAnotherSelectionScreenHoldsIt()
        {
            // 리뷰(#463): 상자 창과 스킬 선택창이 같은 Selection을 쓴다. 상자 창이 닫히며 스킬창의 정지를 풀면 안 된다.
            Assert.That(Open(), Is.True);
            var skillScreen = new object();
            Assert.That(Call(flow, "Hold", Reason("Selection"), skillScreen), Is.EqualTo(true), "열려 있는 정지에 함께 건다.");

            Field<Button>(controller, "closeButton").onClick.Invoke();
            Assert.That(IsOpen, Is.False);
            Assert.That(State, Is.EqualTo("Pause"), "다른 선택 화면이 남아 있으면 PAUSE를 유지한다.");
            Assert.That(PausedFor("Selection"), Is.True);

            Assert.That(Call(flow, "Release", Reason("Selection"), skillScreen), Is.EqualTo(true));
            Assert.That(State, Is.EqualTo("Play"), "마지막 보유자가 놓으면 진행한다.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator HoldDoesNotReleasePauseThatWasSetWithoutHold()
        {
            // Hold 없이 Pause(reason)로 건 정지(디버그 패널 등)는 Release로 풀리지 않고 Resume(reason)으로만 풀린다(기존 규칙 유지).
            var selection = Reason("Selection");
            Assert.That(Call(flow, "Pause", selection), Is.EqualTo(true));
            var holder = new object();
            Assert.That(Call(flow, "Hold", selection, holder), Is.EqualTo(true));
            Assert.That(Call(flow, "Release", selection, holder), Is.EqualTo(true));
            Assert.That(PausedFor("Selection"), Is.True, "먼저 건 쪽의 정지는 남는다.");
            Assert.That(Call(flow, "Release", selection, holder), Is.EqualTo(false), "보유하지 않은 쪽은 놓을 것이 없다.");
            Assert.That(Call(flow, "Resume", selection), Is.EqualTo(true));
            Assert.That(State, Is.EqualTo("Play"));

            // 상태 전환으로 사유가 지워지면 보유자도 지워져, 다음 Hold가 정지를 다시 건다.
            Assert.That(Call(flow, "Hold", selection, holder), Is.EqualTo(true));
            Assert.That(Call(flow, "BackToStart"), Is.EqualTo(true));
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            Assert.That(Call(flow, "Hold", selection, holder), Is.EqualTo(true));
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Call(flow, "Release", selection, holder), Is.EqualTo(true));
            Assert.That(State, Is.EqualTo("Play"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DismissWithoutStateChangeReleasesOwnPause()
        {
            // 리뷰(#463 2차): 상태 전환 없이 정리(Dismiss)만 와도 자기 Selection 정지가 남지 않는다.
            Assert.That(Open(), Is.True);
            Call(controller, "Dismiss");
            Assert.That(IsOpen, Is.False);
            Assert.That(PausedFor("Selection"), Is.False);
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(deferredCount, Is.Zero, "정리는 미룸이 아니다(새 판에서는 B가 상자를 지운다).");
            yield return null;
        }

        [Test]
        public void PrefabRootCanvasOverridesSortingLikeSkillSelectionPanel()
        {
            // 리뷰(#463 3차): 루트 Canvas의 정렬 덮어쓰기가 0으로 저장돼 Canvas 아래에 두면 정렬 90이 무시됐다.
            var canvas = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab).GetComponent<Canvas>();
            Assert.That(canvas, Is.Not.Null);
            Assert.That(canvas.overrideSorting, Is.True, "HUD 위에 그려지도록 자체 정렬을 쓴다.");
            Assert.That(canvas.sortingOrder, Is.EqualTo(90), "스킬 선택창과 같은 정렬 순서.");
        }

        [UnityTest]
        public IEnumerator KeysGoOnlyToLatestSelectionScreenAndOutOfRangeChoiceIsIgnored()
        {
            // 리뷰(#463 3차): 스킬 선택창이 위에 겹쳐 열리면 Enter·Esc 한 번이 두 창에 함께 작용했다.
            Assert.That(Open(), Is.True);
            yield return new WaitForSecondsRealtime(0.35f);
            var skillScreen = new object();
            Assert.That(Call(flow, "Hold", Reason("Selection"), skillScreen), Is.EqualTo(true));
            yield return Press(Key.RightArrow);
            yield return Press(Key.Escape);
            Assert.That(Get<int>(controller, "ChosenIndex"), Is.EqualTo(-1), "나중에 열린 창이 있으면 키를 받지 않는다.");
            Assert.That(IsOpen, Is.True);

            Assert.That(Call(flow, "Release", Reason("Selection"), skillScreen), Is.EqualTo(true));
            yield return Press(Key.RightArrow);
            Assert.That(Get<int>(controller, "ChosenIndex"), Is.EqualTo(0), "위 창이 닫히면 다시 키를 받는다.");

            Call(controller, "Choose", 3);
            Call(controller, "Choose", -1);
            Assert.That(Get<int>(controller, "ChosenIndex"), Is.EqualTo(0), "범위 밖 번호는 무시한다.");
        }

        [UnityTest]
        public IEnumerator ChoosingAnotherCardRestoresDefaultHint()
        {
            Assert.That(Open(), Is.True);
            nextOutcome = "SlotsFull";
            Call(controller, "Choose", 0);
            Call(controller, "Confirm");
            Assert.That(Hint, Is.EqualTo(Field<string>(controller, "slotsFullHint")));
            Call(controller, "Choose", 1);
            Assert.That(Hint, Is.EqualTo(Field<string>(controller, "chooseHint")), "다른 카드를 고르면 이전 안내를 지운다.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator EscapeClosingMenuDoesNotAlsoCloseChestWhenMenuAllowedDuringSelection()
        {
            flow.GetType().GetField("allowMenuDuringSelection", Flags).SetValue(flow, true);
            Assert.That(Open(), Is.True);
            yield return new WaitForSecondsRealtime(0.35f);

            yield return Press(Key.Escape);
            Assert.That(PausedFor("Menu"), Is.True, "선택 중 메뉴 허용이면 Esc가 메뉴를 연다.");
            Assert.That(IsOpen, Is.True);

            yield return Press(Key.Escape);
            Assert.That(PausedFor("Menu"), Is.False, "Esc가 메뉴를 닫는다.");
            Assert.That(IsOpen, Is.True, "같은 Esc로 상자 창까지 닫지 않는다.");
            Assert.That(deferredCount, Is.Zero);

            // 선택 중 메뉴 허용이면 Esc는 메뉴를 여닫는 데 쓰이므로(GameFlow), 상자 창은 닫기 버튼으로 닫는다.
            Field<Button>(controller, "closeButton").onClick.Invoke();
            Assert.That(IsOpen, Is.False);
            Assert.That(deferredCount, Is.EqualTo(1));
            Assert.That(State, Is.EqualTo("Play"));
        }
    }
}
#endif
