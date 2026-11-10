#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>실제 Main에서 크레딧 화면(#322)이 START 안에서만 열리고, 닫히고, 다른 화면과 겹치지 않는지 확인한다.</summary>
    public sealed class CreditsPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);

        private Component controller;
        private Component flow;
        private Keyboard keyboard;
        private InputSettings.EditorInputBehaviorInPlayMode previousEditorInput;
        private InputSettings.BackgroundBehavior previousBackground;
        private bool inputSettingsChanged;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            keyboard = null;
            if (inputSettingsChanged)
            {
                InputSystem.settings.editorInputBehaviorInPlayMode = previousEditorInput;
                InputSystem.settings.backgroundBehavior = previousBackground;
                inputSettingsChanged = false;
            }
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            Time.timeScale = 1f;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Credits_OpenBackAndStateChangesNeverOverlapOtherScreens()
        {
            yield return LoadMain();
            var open = Field<Button>("openCreditsButton");
            var back = Field<Button>("creditsBackButton");

            AssertScreens(start: true, credits: false);
            open.onClick.Invoke();
            AssertScreens(start: false, credits: true);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(back.gameObject), "열리면 BACK에 커서가 간다.");
            Assert.That(State(), Is.EqualTo("Start"), "크레딧은 GameFlow 상태를 바꾸지 않는다.");

            back.onClick.Invoke();
            AssertScreens(start: true, credits: false);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(open.gameObject), "닫으면 CREDITS 버튼으로 돌아온다.");
        }

        [UnityTest]
        public IEnumerator Credits_EscapeClosesAndLeavingStartResetsIt()
        {
            yield return LoadMain();
            // 포커스 없는 Editor(batch)에서도 가상 키보드 입력이 게임에 들어가게 한다. 테스트가 끝나면 되돌린다.
            previousEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            previousBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            inputSettingsChanged = true;
            keyboard = InputSystem.AddDevice<Keyboard>("CreditsVirtualKeyboard");
            Field<Button>("openCreditsButton").onClick.Invoke();
            AssertScreens(start: false, credits: true);

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            AssertScreens(start: true, credits: false);

            // START를 벗어났다 돌아오면 크레딧은 닫힌 채 처음 화면부터 보인다.
            Field<Button>("openCreditsButton").onClick.Invoke();
            flow.GetType().GetMethod("OpenShop").Invoke(flow, null);
            Assert.That(State(), Is.EqualTo("Shop"));
            Assert.That(Visible("creditsPanel"), Is.False);
            Assert.That(Visible("shopPanel"), Is.True);
            flow.GetType().GetMethod("BackToStart").Invoke(flow, null);
            AssertScreens(start: true, credits: false);
        }

        [UnityTest]
        public IEnumerator Credits_OpenButtonDoesNothingOutsideStart()
        {
            yield return LoadMain();
            flow.GetType().GetMethod("StartGame").Invoke(flow, null);
            Assert.That(State(), Is.EqualTo("Play"));
            Field<Button>("openCreditsButton").onClick.Invoke();
            Assert.That(Visible("creditsPanel"), Is.False, "플레이 중에는 크레딧이 열리지 않는다.");
            Assert.That(State(), Is.EqualTo("Play"));
        }

        private IEnumerator LoadMain()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            controller = (Component)Object.FindFirstObjectByType(Find("UI.GameScreenController"));
            flow = (Component)Object.FindFirstObjectByType(Find("Core.GameFlow"));
            Assert.That(controller, Is.Not.Null);
            Assert.That(flow, Is.Not.Null);
        }

        private void AssertScreens(bool start, bool credits)
        {
            Assert.That(Visible("startPanel"), Is.EqualTo(start), "시작 화면 표시");
            Assert.That(Visible("creditsPanel"), Is.EqualTo(credits), "크레딧 화면 표시");
            Assert.That(Visible("shopPanel"), Is.False);
        }

        // UIPanel은 Assembly-CSharp 타입이라 asmdef 테스트에서 직접 참조할 수 없어 IsVisible을 리플렉션으로 읽는다.
        private bool Visible(string name)
        {
            var panel = Field<Component>(name);
            return (bool)panel.GetType().GetProperty("IsVisible").GetValue(panel);
        }

        private T Field<T>(string name) => (T)controller.GetType().GetField(name, Flags).GetValue(controller);

        private string State() => flow.GetType().GetProperty("State").GetValue(flow).ToString();
    }
}
#endif
