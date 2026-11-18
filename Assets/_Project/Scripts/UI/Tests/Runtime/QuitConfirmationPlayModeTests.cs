#if UNITY_EDITOR
using System;
using System.Reflection;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace SoulShift.UI.Tests
{
    public sealed class QuitConfirmationPlayModeTests
    {
        private GameObject canvas, menu, eventSystem;
        private Component dialog;
        private int confirmed;
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private object Call(string method, params object[] args) => dialog.GetType().GetMethod(method, Flags).Invoke(dialog, args);
        private bool IsOpen => (bool)dialog.GetType().GetProperty("IsOpen").GetValue(dialog);
        private Button Button(string name) => dialog.transform.Find("Window/" + name).GetComponent<Button>();

        [SetUp]
        public void Build()
        {
            confirmed = 0;
            canvas = new GameObject("QuitTestCanvas", typeof(Canvas));
            menu = new GameObject("Menu", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(UnityEngine.UI.Button));
            menu.transform.SetParent(canvas.transform, false);
            eventSystem = EventSystem.current == null ? new GameObject("QuitEventSystem", typeof(EventSystem)) : null;
            var type = Type.GetType("SoulShift.UI.QuitConfirmationDialog, Assembly-CSharp");
            Assert.That(type, Is.Not.Null, "QUIT는 즉시 종료 대신 확인 창을 사용해야 한다.");
            dialog = (Component)type.GetMethod("Create").Invoke(null, new object[] { canvas.transform });
        }

        private void Open() => Call("Open", menu.GetComponent<CanvasGroup>(), menu, (Action)(() => confirmed++));

        [TearDown]
        public void Cleanup()
        {
            if (canvas != null) UnityEngine.Object.DestroyImmediate(canvas);
            if (eventSystem != null) UnityEngine.Object.DestroyImmediate(eventSystem);
        }

        [Test]
        public void Open_BlocksMenu_SelectsCancel_AndLoadsPixelArt()
        {
            Open();
            Assert.That(IsOpen, Is.True);
            Assert.That(confirmed, Is.Zero);
            Assert.That(menu.GetComponent<CanvasGroup>().interactable, Is.False);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(Button("Cancel").gameObject));
            var image = dialog.transform.Find("Window").GetComponent<Image>();
            Assert.That(image.sprite, Is.Not.Null);
            Assert.That(image.sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(image.sprite.border, Is.EqualTo(new Vector4(8, 8, 8, 8)));
            Assert.That(image.rectTransform.sizeDelta, Is.EqualTo(new Vector2(360, 160)));
        }

        [Test]
        public void Cancel_DoesNotQuit_AndRestoresMenuAndFocus()
        {
            Open();
            Button("Cancel").onClick.Invoke();
            Assert.That(IsOpen, Is.False);
            Assert.That(confirmed, Is.Zero);
            Assert.That(menu.GetComponent<CanvasGroup>().interactable, Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(menu));
        }

        [Test]
        public void Confirm_RequiresOpenDialog_AndRunsOnlyOnce()
        {
            Button("Confirm").onClick.Invoke();
            Assert.That(confirmed, Is.Zero);
            Open();
            Button("Confirm").onClick.Invoke();
            Button("Confirm").onClick.Invoke();
            Assert.That(confirmed, Is.EqualTo(1));
            Assert.That(IsOpen, Is.False);
        }

        [Test]
        public void RepeatedOpen_DoesNotOverwriteOriginalMenuState()
        {
            Open();
            Open();
            Call("Cancel");
            Assert.That(menu.GetComponent<CanvasGroup>().interactable, Is.True);
            Open();
            Call("Cancel");
            Assert.That(confirmed, Is.Zero);
        }

        [Test]
        public void Disable_CancelsAndUnblocksMenu_WithoutQuitting()
        {
            Open();
            dialog.gameObject.SetActive(false);
            Assert.That(IsOpen, Is.False);
            Assert.That(menu.GetComponent<CanvasGroup>().interactable, Is.True);
            Assert.That(confirmed, Is.Zero);
        }

        [Test]
        public void Escape_CancelsWithoutQuitting()
        {
            var oldInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>("QuitTestKeyboard");
            try
            {
                Open();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                InputSystem.Update();
                Call("Update");
                Assert.That(IsOpen, Is.False);
                Assert.That(confirmed, Is.Zero);
                Assert.That(menu.GetComponent<CanvasGroup>().interactable, Is.True);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = oldInput;
                InputSystem.settings.backgroundBehavior = oldBackground;
            }
        }

        [UnityTest]
        public IEnumerator Main_QuitOpensConfirmation_CancelKeepsTitle_AndStartIsBlocked()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            try
            {
                var controllerType = Type.GetType("SoulShift.UI.GameScreenController, Assembly-CSharp", true);
                var controller = UnityEngine.Object.FindFirstObjectByType(controllerType);
                var quit = (Button)controllerType.GetField("quitButton", Flags).GetValue(controller);
                quit.onClick.Invoke();
                var opened = (Component)controllerType.GetField("quitDialog", Flags).GetValue(controller);
                Assert.That((bool)opened.GetType().GetProperty("IsOpen").GetValue(opened), Is.True);
                controllerType.GetMethod("OnStartGameClicked", Flags).Invoke(controller, null);
                var flow = controllerType.GetField("gameFlow", Flags).GetValue(controller);
                Assert.That(flow.GetType().GetProperty("State").GetValue(flow).ToString(), Is.EqualTo("Start"));
                opened.GetType().GetMethod("Cancel").Invoke(opened, null);
                Assert.That((bool)opened.GetType().GetProperty("IsOpen").GetValue(opened), Is.False);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(quit.gameObject));
            }
            finally
            {
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
#endif
