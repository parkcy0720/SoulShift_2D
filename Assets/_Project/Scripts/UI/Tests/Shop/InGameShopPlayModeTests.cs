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
    /// <summary>인게임 상점 틀(#413, 01 §18.1, TC-40): HUD 버튼으로 열기, 정지 사유, 열기 금지, 타이틀 SHOP 삭제.</summary>
    public class InGameShopPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Source(string name) => (Component)Object.FindFirstObjectByType(Find(name), FindObjectsInactive.Include);
        private static T Field<T>(object c, string name) => (T)c.GetType().GetField(name, Flags).GetValue(c);
        private static T Prop<T>(object c, string name) => (T)c.GetType().GetProperty(name, Flags).GetValue(c);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);
        private static object Reason(string name) => Enum.Parse(Find("Core.PauseReason"), name);

        private Component flow;
        private Component shop;
        private Component clock;
        private Button openButton;
        private Button closeButton;

        private string State => Prop<object>(flow, "State").ToString();
        private bool IsOpen => Prop<bool>(shop, "IsOpen");
        private bool PausedFor(string reason) => (bool)Call(flow, "IsPausedFor", Reason(reason));
        private bool Open() => (bool)Call(shop, "Open");

        private IEnumerator LoadMain()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Source("Core.GameFlow");
            shop = Source("UI.InGameShopController");
            clock = Source("Core.RunClock");
            Assert.That(shop, Is.Not.Null, "Main에 인게임 상점이 있다.");
            openButton = Field<Button>(shop, "openButton");
            closeButton = Field<Button>(shop, "closeButton");
        }

        [TearDown]
        public void Teardown()
        {
            // Main을 불러온 테스트만 정리한다(규칙 테스트는 테스트 실행기 Scene을 건드리지 않는다).
            if (flow != null)
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            flow = null;
            Time.timeScale = 1f;
        }

        [Test]
        public void Rules_OpenOnlyInPlayWithoutCinematicOrHitStop()
        {
            var rules = Find("UI.InGameShopRules");
            var states = Find("Core.GameState");
            bool CanOpen(string state, bool hitStop, bool boss, bool possession) =>
                (bool)rules.GetMethod("CanOpen").Invoke(null, new[] { Enum.Parse(states, state), hitStop, boss, possession });

            Assert.That(CanOpen("Play", false, false, false), Is.True, "플레이 진행 중(보스 전투 포함)에는 연다.");
            foreach (var state in new[] { "Start", "Shop", "Pause", "GameOver", "Clear" })
                Assert.That(CanOpen(state, false, false, false), Is.False, state + "에서는 열지 않는다.");
            Assert.That(CanOpen("Play", true, false, false), Is.False, "히트스톱 중에는 열지 않는다.");
            Assert.That(CanOpen("Play", false, true, false), Is.False, "보스 등장 연출 중에는 열지 않는다.");
            Assert.That(CanOpen("Play", false, false, true), Is.False, "빙의 연출 중에는 열지 않는다.");
        }

        [UnityTest]
        public IEnumerator Main_TitleHasNoShopAndHudButtonOpensShopThatFreezesRun()
        {
            yield return LoadMain();
            var start = Field<Component>(Source("UI.GameScreenController"), "startPanel");
            var names = start.GetComponentsInChildren<Button>(true).Select(b => b.name).ToArray();
            Assert.That(names, Does.Not.Contain("OpenShopButton"), "타이틀에 SHOP이 없다(FR-U04·TC-22 폐기).");
            Assert.That(names, Is.SupersetOf(new[] { "StartGameButton", "SettingsButton", "QuitButton" }));
            Assert.That(openButton.navigation.mode, Is.EqualTo(Navigation.Mode.None), "상점 버튼은 키보드로 고를 수 없다(마우스 전용).");
            Assert.That(openButton.interactable, Is.False, "타이틀에서는 누를 수 없다.");

            Call(flow, "StartGame");
            yield return null;
            yield return null;
            Assert.That(openButton.interactable, Is.True, "플레이 중에는 누를 수 있다.");
            Assert.That(openButton.gameObject.activeInHierarchy, Is.True, "HUD 코인 옆 상점 버튼이 보인다.");

            yield return new WaitForSeconds(0.2f);
            openButton.onClick.Invoke();
            Assert.That(IsOpen, Is.True, "상점 버튼으로 열린다.");
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(PausedFor("Shop"), Is.True);
            Assert.That(PausedFor("Menu"), Is.False, "Pause 메뉴는 보이지 않는다.");
            Assert.That(openButton.interactable, Is.False, "열린 동안 상점 버튼은 다시 누를 수 없다.");
            Capture(openButton.GetComponentInParent<Canvas>().rootCanvas, "shop_open");

            var elapsed = Prop<float>(clock, "Elapsed");
            var player = Source("Player.PlayerStateController");
            var soul = Prop<float>(player, "SoulTimeRemaining");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Prop<float>(clock, "Elapsed"), Is.EqualTo(elapsed), "열린 동안 진행 시간이 멈춘다.");
            Assert.That(Prop<float>(player, "SoulTimeRemaining"), Is.EqualTo(soul), "열린 동안 영혼 잔여 시간이 멈춘다.");

            closeButton.onClick.Invoke();
            Assert.That(IsOpen, Is.False, "CLOSE로 닫힌다.");
            Assert.That(State, Is.EqualTo("Play"), "닫으면 이어서 진행한다.");
            yield return new WaitForSeconds(0.1f);
            Assert.That(Prop<float>(clock, "Elapsed"), Is.GreaterThan(elapsed), "닫은 뒤 시간이 다시 흐른다.");
        }

        // 리뷰(#617): 열 수 없을 때는 버튼이 흐려지고, 열려 있을 때와 짧은 히트스톱 동안에는 그대로다.
        [UnityTest]
        public IEnumerator Main_ShopButtonDimsOnlyWhileItCannotBeOpened()
        {
            yield return LoadMain();
            Call(flow, "StartGame");
            yield return null;
            yield return null;
            Assert.That(ButtonAlpha(), Is.EqualTo(1f), "플레이 중에는 또렷하다.");

            Call(flow, "Pause", Reason("Menu"));
            yield return null;
            yield return null;
            Assert.That(ButtonAlpha(), Is.LessThan(.8f), "열 수 없을 때는 흐리다.");
            Call(flow, "Resume", Reason("Menu"));
            yield return null;
            yield return null;
            Assert.That(ButtonAlpha(), Is.EqualTo(1f), "다시 열 수 있으면 돌아온다.");

            Assert.That((bool)Call(flow, "RequestHitStop", 0.3f), Is.True);
            yield return null;
            Assert.That(ButtonAlpha(), Is.EqualTo(1f), "히트스톱마다 깜빡이지 않는다.");
            yield return new WaitForSecondsRealtime(0.45f);

            Assert.That(Open(), Is.True);
            yield return null;
            yield return null;
            Assert.That(ButtonAlpha(), Is.EqualTo(1f), "열린 상태의 그림은 그대로다.");
        }

        private float ButtonAlpha() => openButton.TryGetComponent<CanvasGroup>(out var group) ? group.alpha : 1f;

        [UnityTest]
        public IEnumerator Main_ShopRefusedOutsidePlayAndKeepsOtherPauseReasons()
        {
            yield return LoadMain();
            Assert.That(Open(), Is.False, "타이틀에서는 열지 않는다.");

            Call(flow, "StartGame");
            yield return null;
            Call(flow, "Pause", Reason("Menu"));
            Assert.That(Open(), Is.False, "Pause 메뉴 중에는 열지 않는다.");
            Call(flow, "Resume", Reason("Menu"));
            Assert.That((bool)Call(flow, "RequestHitStop", 0.2f), Is.True);
            Assert.That(Open(), Is.False, "히트스톱(빙의 연출) 중에는 열지 않는다.");
            yield return new WaitForSecondsRealtime(0.35f);

            Assert.That(Open(), Is.True);
            // 상점 위에 다른 정지가 걸린 상태에서 상점을 닫아도 그 정지는 남는다.
            Assert.That((bool)Call(flow, "Pause", Reason("Selection")), Is.True);
            Call(shop, "Close");
            Assert.That(IsOpen, Is.False);
            Assert.That(State, Is.EqualTo("Pause"), "다른 정지 사유가 남아 PAUSE를 유지한다.");
            Assert.That(PausedFor("Selection"), Is.True);
            Assert.That(PausedFor("Shop"), Is.False);
            Call(flow, "Resume", Reason("Selection"));
            Assert.That(State, Is.EqualTo("Play"));

            // 타이틀로 나가면 화면이 닫히고, 새 판에서도 닫힌 채로 시작한다.
            Assert.That(Open(), Is.True);
            Call(flow, "BackToStart");
            Assert.That(IsOpen, Is.False, "타이틀로 나가면 상점이 닫힌다.");
            Call(flow, "StartGame");
            yield return null;
            Assert.That(IsOpen, Is.False);
            Assert.That(State, Is.EqualTo("Play"));
        }

        [UnityTest]
        public IEnumerator Main_EscapeClosesShopWithoutOpeningPauseMenu()
        {
            yield return LoadMain();
            Call(flow, "StartGame");
            yield return null;

            // 포커스 없는 배치 실행에서도 가상 키가 게임에 들어가게 한다(끝나면 원래 값으로 복원).
            var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>("ShopVirtualKB");
            try
            {
                Assert.That(Open(), Is.True);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.That(IsOpen, Is.False, "ESC로 닫힌다.");
                Assert.That(State, Is.EqualTo("Play"), "같은 ESC로 Pause 메뉴가 열리지 않는다.");
                Assert.That(PausedFor("Menu"), Is.False);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
                InputSystem.settings.backgroundBehavior = oldBackground;
            }
        }

        [UnityTest]
        public IEnumerator Main_EscapeWithMenuOverShopClosesOnlyMenu()
        {
            yield return LoadMain();
            Call(flow, "StartGame");
            yield return null;

            var oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var keyboard = InputSystem.AddDevice<Keyboard>("ShopMenuVirtualKB");
            try
            {
                // 상점 위에 Pause 메뉴 정지가 함께 걸린 상태(리뷰 재현과 같다).
                Assert.That(Open(), Is.True);
                Assert.That(Call(flow, "Pause", Reason("Menu")), Is.EqualTo(true));
                yield return PressEscape(keyboard);
                Assert.That(PausedFor("Menu"), Is.False, "ESC 한 번에 맨 위 메뉴가 닫힌다.");
                Assert.That(IsOpen, Is.True, "같은 ESC로 상점까지 닫히지 않는다.");
                Assert.That(PausedFor("Shop"), Is.True, "상점 정지가 남는다.");
                Assert.That(State, Is.EqualTo("Pause"));

                // 다음 ESC에서 이제 맨 위인 상점이 닫힌다.
                yield return PressEscape(keyboard);
                Assert.That(IsOpen, Is.False);
                Assert.That(State, Is.EqualTo("Play"));

                // 선택 화면 중 메뉴 허용을 켜도 상점 정지에서는 ESC가 메뉴를 열지 않고 상점을 닫는다.
                flow.GetType().GetField("allowMenuDuringSelection", Flags).SetValue(flow, true);
                Assert.That(Open(), Is.True);
                yield return PressEscape(keyboard);
                Assert.That(PausedFor("Menu"), Is.False, "상점 위에 메뉴가 열리지 않는다.");
                Assert.That(IsOpen, Is.False, "ESC로 상점이 닫힌다.");
                Assert.That(State, Is.EqualTo("Play"));
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
                InputSystem.settings.backgroundBehavior = oldBackground;
            }
        }

        private static IEnumerator PressEscape(Keyboard keyboard)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        // 640x360 1배 화면으로 그려 reports/Shop에 저장한다(육안 확인용). 그래픽 장치가 없으면 건너뛴다.
        private static void Capture(Canvas canvas, string name)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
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
                image.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
                image.Apply();
                Directory.CreateDirectory("reports/Shop");
                File.WriteAllBytes("reports/Shop/" + name + ".png", image.EncodeToPNG());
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
