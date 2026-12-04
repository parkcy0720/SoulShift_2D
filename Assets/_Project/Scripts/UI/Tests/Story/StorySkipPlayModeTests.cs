#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>#699: 스토리 스킵 버튼, ESC 스킵, "ENTER" 글자 대신 삼각형 표시.</summary>
    public sealed class StorySkipPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private GameObject root;
        private Component flow, story, view;
        private Keyboard keyboard;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods(Flags)
            .First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static T Get<T>(object target, string name) => (T)target.GetType().GetProperty(name, Flags).GetValue(target);
        private string State => Get<object>(flow, "State").ToString();
        private bool Showing => Get<bool>(story, "IsShowing");
        private static PropertyInfo SuppressStory => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("SuppressStoryForTests");
        private static PropertyInfo StoryEnabledSetting => Type.GetType("SoulShift.Core.GameSettings, Assembly-CSharp", true).GetProperty("StoryEnabled");
        private bool previousSuppress, previousEnabled;
        private InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;
        private InputSettings.BackgroundBehavior oldBackground;

        private bool PausedFor(string reason) => (bool)Call(flow, "IsPausedFor", Enum.Parse(Find("Core.PauseReason"), reason));

        [SetUp] public void SetUp()
        {
            previousSuppress = (bool)SuppressStory.GetValue(null);
            SuppressStory.SetValue(null, false);
            previousEnabled = (bool)StoryEnabledSetting.GetValue(null);
            StoryEnabledSetting.SetValue(null, true);
            oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>("StorySkipVirtualKB");
            root = new GameObject("StorySkipTest");
            flow = root.AddComponent(Find("Core.GameFlow"));
            story = root.AddComponent(Find("UI.Story.StoryGameplayController"));
            Call(story, "Bind", flow);
            view = (Component)story.GetType().GetField("screen", Flags).GetValue(story);
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(root);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
            InputSystem.settings.backgroundBehavior = oldBackground;
            Time.timeScale = 1;
            SuppressStory.SetValue(null, previousSuppress);
            StoryEnabledSetting.SetValue(null, previousEnabled);
        }

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        private PointerEventData ClickAtPixel(float px, float py)
        {
            Canvas.ForceUpdateCanvases();
            var frame = (RectTransform)view.GetType().GetField("frame", Flags).GetValue(view);
            var world = frame.TransformPoint(new Vector3(frame.rect.xMin + frame.rect.width * px / 320f, frame.rect.yMax - frame.rect.height * py / 180f, 0));
            return new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, world),
                button = PointerEventData.InputButton.Left
            };
        }

        private static int Const(string name) => (int)Find("UI.Story.StoryPixelScreen").GetField(name).GetRawConstantValue();

        [UnityTest] public IEnumerator EscapeSkipsWholeIntroAndStartsRunWithoutPauseMenu()
        {
            Call(flow, "StartGame");
            yield return null;
            Assert.That(Showing, Is.True);
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(0));
            yield return Press(Key.Escape);
            Assert.That(Showing, Is.False, "ESC는 도입 스토리 묶음 전체를 끝낸다");
            Assert.That(State, Is.EqualTo("Play"), "스킵 뒤 게임이 시작된다");
            Assert.That(PausedFor("Menu"), Is.False, "같은 ESC로 일시정지 메뉴가 열리지 않는다");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest] public IEnumerator EscapeDuringInRunStoryReleasesStoryPauseAndNotMenu()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            yield return null;
            var kind = Enum.Parse(Find("Player.PossessionKind"), "FromSoul");
            Call(story, "OnPossessed", null, kind);
            yield return null;
            Assert.That(Showing, Is.True);
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(6));
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            yield return Press(Key.Escape);
            Assert.That(Showing, Is.False, "빙의 묶음 전체를 한 번에 닫는다");
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(PausedFor("Story"), Is.False);
            Assert.That(PausedFor("Menu"), Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "시간 배율이 복구된다");
        }

        [UnityTest] public IEnumerator EscapeAfterStoryEndsOpensPauseMenuAsBefore()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            yield return null;
            yield return Press(Key.Escape);
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(PausedFor("Menu"), Is.True);
        }

        // GameFlow만 꺼서 자동 Update를 막고(스토리를 끄면 열린 컷이 닫힌다) 한 프레임 안에서 호출 순서를 직접 정한다(실제 순서는 GameFlow.Update → 스토리 LateUpdate지만 명시된 보장이 아니다).
        private IEnumerator EscapeFrameWithOrder(bool storyFirst)
        {
            Call(flow, "StartGame");
            yield return null;
            Assert.That(Showing, Is.True);
            ((Behaviour)flow).enabled = false;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            Assert.That(keyboard.escapeKey.wasPressedThisFrame, Is.True, "이 프레임에 ESC가 눌려 있다");
            if (storyFirst) { Call(story, "LateUpdate"); Call(flow, "Update"); }
            else { Call(flow, "Update"); Call(story, "LateUpdate"); }
            Assert.That(Showing, Is.False, "ESC가 도입 스토리를 닫는다");
            Assert.That(PausedFor("Menu"), Is.False, "닫은 같은 프레임에 일시정지 메뉴가 열리지 않는다");
            Assert.That(State, Is.EqualTo("Play"), "스킵으로 게임이 시작되고 일시정지되지 않는다");
        }

        [UnityTest] public IEnumerator EscapeClosingStoryBeforeGameFlowUpdateKeepsMenuClosedThatFrame() { yield return EscapeFrameWithOrder(true); }

        [UnityTest] public IEnumerator EscapeClosingStoryAfterGameFlowUpdateKeepsMenuClosedThatFrame() { yield return EscapeFrameWithOrder(false); }

        [UnityTest] public IEnumerator EscapeOnFrameAfterStoryConsumedItOpensPauseMenu()
        {
            yield return EscapeFrameWithOrder(true);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            ((Behaviour)flow).enabled = true;
            yield return Press(Key.Escape);
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(PausedFor("Menu"), Is.True, "다음 프레임의 ESC는 평소처럼 메뉴를 연다");
        }

        [UnityTest] public IEnumerator EscapeSkipsEndingAndReachesResults()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            Call(flow, "Clear");
            yield return null;
            Assert.That(Showing, Is.True);
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(13));
            yield return Press(Key.Escape);
            Assert.That(Showing, Is.False);
            Assert.That(State, Is.EqualTo("Clear"));
        }

        // 2026-12-04: 보스 등장 컷(12번)은 develop에서 제거돼, 같은 검증(ESC로 닫고 PLAY·시간 복구)을 몸 이탈 뒤 재빙의(FromBody) 컷으로 옮겼다.
        [UnityTest] public IEnumerator EscapeSkipsFromBodyPossessionCutAndResumes()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            yield return null;
            Call(story, "OnPossessed", null, Enum.Parse(Find("Player.PossessionKind"), "FromBody"));
            yield return null;
            Assert.That(Showing, Is.True);
            yield return Press(Key.Escape);
            Assert.That(Showing, Is.False);
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest] public IEnumerator SkipButtonClickSkipsButOtherClicksDoNot()
        {
            Call(flow, "StartGame");
            yield return null;
            var cut = Get<int>(story, "CurrentCut");
            var outside = new[]
            {
                new Vector2(160, 90), new Vector2(285, 170),
                new Vector2(Const("SkipX") - 3, Const("SkipY") + 5),
                new Vector2(Const("SkipX") + 5, Const("SkipY") + Const("SkipH") + 3)
            };
            foreach (var p in outside)
            {
                Call(view, "OnPointerClick", ClickAtPixel(p.x, p.y));
                yield return null;
                Assert.That(Showing, Is.True, "버튼 밖 클릭은 막힌다: " + p);
                Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(cut));
            }
            var right = ClickAtPixel(Const("SkipX") + 5, Const("SkipY") + 5);
            right.button = PointerEventData.InputButton.Right;
            Call(view, "OnPointerClick", right);
            yield return null;
            Assert.That(Showing, Is.True, "오른쪽 클릭은 스킵하지 않는다");
            Call(view, "OnPointerClick", ClickAtPixel(Const("SkipX") + Const("SkipW") / 2f, Const("SkipY") + Const("SkipH") / 2f));
            yield return null;
            Assert.That(Showing, Is.False);
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(PausedFor("Story"), Is.False);
        }

        [UnityTest] public IEnumerator ButtonSkipsInRunStoryAndReleasesPause()
        {
            Call(flow, "StartGame"); Call(story, "SkipCurrentStory");
            yield return null;
            // 2026-12-04: 몸 붕괴 경고 컷(9번)은 develop에서 제거돼 첫 빙의 컷(6번)으로 옮겼다. 검증 내용(버튼으로 닫고 PLAY·시간 복구)은 같다.
            Call(story, "OnPossessed", null, Enum.Parse(Find("Player.PossessionKind"), "FromSoul"));
            yield return null;
            Assert.That(Get<int>(story, "CurrentCut"), Is.EqualTo(6));
            Assert.That(State, Is.EqualTo("Pause"));
            Call(view, "OnPointerClick", ClickAtPixel(Const("SkipX") + 10, Const("SkipY") + 6));
            yield return null;
            Assert.That(Showing, Is.False);
            Assert.That(State, Is.EqualTo("Play"));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest] public IEnumerator DialogueBoxShowsTriangleAndNoEnterLabel()
        {
            Call(flow, "StartGame");
            yield return null;
            var indices = (byte[])view.GetType().GetField("indices", Flags).GetValue(view);
            var tx = Const("TriangleX"); var ty = Const("TriangleY"); var rows = Const("TriangleRows");
            var color = (byte)Find("UI.Story.StoryPixelScreen").GetField("TriangleColor").GetRawConstantValue();
            // 가운데 줄이 가장 길고 위·아래 끝 줄은 한 픽셀인 ▶ 모양.
            Assert.That(indices[(ty + rows / 2) * 320 + tx + 4], Is.EqualTo(color), "꼭짓점");
            Assert.That(indices[ty * 320 + tx], Is.EqualTo(color));
            Assert.That(indices[(ty + rows - 1) * 320 + tx], Is.EqualTo(color));
            Assert.That(indices[ty * 320 + tx + 1], Is.Not.EqualTo(color), "맨 윗줄은 한 칸");
            Assert.That(indices[(ty + rows / 2) * 320 + tx + 5], Is.Not.EqualTo(color), "꼭짓점 오른쪽은 비어 있다");
            // 예전 "ENTER" 글자 자리는 단색 패널 배경(1)만 남는다.
            for (var y = 136; y < 148; y++)
                for (var x = 262; x < 296; x++) Assert.That(indices[y * 320 + x], Is.EqualTo((byte)1), x + "," + y);
        }
    }
}
#endif
