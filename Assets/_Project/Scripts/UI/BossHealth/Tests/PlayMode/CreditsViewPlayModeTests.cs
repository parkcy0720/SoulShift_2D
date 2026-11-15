#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    public class CreditsViewPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Source(string name) => (Component)Object.FindFirstObjectByType(Find(name));
        private static T Field<T>(Component c, string name) => (T)c.GetType().GetField(name, Flags).GetValue(c);
        private static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);

        [UnityTest]
        public IEnumerator Main_CreditsOpensFromStartButtonAndClosesWithBackAndEscape()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Source("Core.GameFlow");
            var view = Source("UI.CreditsView");
            Assert.That(view, Is.Not.Null, "Main에 크레딧 화면이 있다.");
            var open = Field<Button>(view, "openButton");
            var back = Field<Button>(view, "backButton");
            bool IsOpen() => (bool)view.GetType().GetProperty("IsOpen").GetValue(view);
            Assert.That(open.gameObject.activeInHierarchy, Is.True, "시작 화면에 CREDITS 버튼이 보인다.");
            Assert.That(IsOpen(), Is.False);

            var canvas = open.GetComponentInParent<Canvas>().rootCanvas;
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(canvas, "credits_start");
            open.onClick.Invoke();
            Assert.That(IsOpen(), Is.True, "CREDITS 버튼으로 열린다.");
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) Capture(canvas, "credits_open");
            Assert.That(flow.GetType().GetProperty("State").GetValue(flow).ToString(), Is.EqualTo("Start"), "크레딧은 게임 상태를 바꾸지 않는다.");
            back.onClick.Invoke();
            Assert.That(IsOpen(), Is.False, "BACK으로 닫힌다.");

            // 포커스 없는 배치 실행에서도 가상 키가 게임에 들어가게 한다(끝나면 원래 값으로 복원).
            var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>("CreditsVirtualKB");
            try
            {
                open.onClick.Invoke();
                Assert.That(IsOpen(), Is.True);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(IsOpen(), Is.False, "ESC로 닫힌다.");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
                InputSystem.settings.backgroundBehavior = oldBackground;
            }

            Call(flow, "StartGame");
            yield return null;
            open.onClick.Invoke();
            Assert.That(IsOpen(), Is.False, "게임 중에는 크레딧을 열지 않는다.");
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
        }

        // 640x360 1배 화면으로 그려 reports/Credits에 저장한다(육안 확인용).
        private static void Capture(Canvas canvas, string name)
        {
            var camera = Camera.main;
            var oldTarget = camera.targetTexture;
            var mode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var oldScaleMode = scaler.uiScaleMode;
            var oldScale = scaler.scaleFactor;
            var rt = RenderTexture.GetTemporary(640, 360, 24);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = rt;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
                scaler.scaleFactor = 1f;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = rt;
                var image = new Texture2D(640, 360, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); image.Apply();
                Directory.CreateDirectory("reports/Credits");
                File.WriteAllBytes("reports/Credits/" + name + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = oldTarget;
                canvas.renderMode = mode;
                canvas.worldCamera = oldCamera;
                scaler.uiScaleMode = oldScaleMode;
                scaler.scaleFactor = oldScale;
                RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
#endif
