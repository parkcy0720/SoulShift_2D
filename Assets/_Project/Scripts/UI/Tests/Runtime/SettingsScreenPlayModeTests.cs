#if UNITY_EDITOR
using System;
using System.Collections;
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
    /// <summary>
    /// 설정 화면(#518): 실제 Main에서 시작 화면·일시정지 SETTINGS로 열고 닫기, 소리 크기 적용·저장, 키 변경 규칙, 스토리 저장.
    /// PlayerPrefs와 키 덮어쓰기는 시험 뒤 원래대로 돌려놓는다.
    /// </summary>
    public sealed class SettingsScreenPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] PrefKeys = { "settings.bgmVolume", "settings.sfxVolume", "settings.storyEnabled", "settings.inputOverrides", "settings.inputBindingsVersion", "settings.hudBackgroundTransparency", "settings.monologueEnabled" };

        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Get(object target, string property) => target.GetType().GetProperty(property, Flags).GetValue(target);
        private static T Field<T>(object target, string field) => (T)target.GetType().GetField(field, Flags).GetValue(target);
        private static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethods(Flags).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static object Settings(string property) => Find("Core.GameSettings").GetProperty(property, Flags).GetValue(null);
        // 혼잣말 켜기/끄기는 대사 시스템이 읽는 SoulMonologueSettings 하나에 저장한다(#712 리뷰).
        private static bool MonologueSetting => (bool)Find("Player.SoulMonologueSettings").GetProperty("Enabled", Flags).GetValue(null);
        private static bool MonologueControllerOn => (bool)Find("Player.SoulMonologueController").GetProperty("MonologueOn", Flags).GetValue(null);
        private static void ReloadSettings()
        {
            Find("Core.GameSettings").GetMethod("Reload").Invoke(null, null);
            Find("Player.SoulMonologueSettings").GetMethod("Reload").Invoke(null, null);
        }

        private Keyboard keyboard;
        private InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;
        private InputSettings.BackgroundBehavior oldBackground;
        private object[] savedPrefs;
        private float oldListenerVolume;
        private Component view, flow, screens;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            savedPrefs = PrefKeys.Select(key => PlayerPrefs.HasKey(key)
                ? (key == "settings.inputOverrides" ? (object)PlayerPrefs.GetString(key) : key == "settings.storyEnabled" || key == "settings.monologueEnabled" || key == "settings.inputBindingsVersion" ? PlayerPrefs.GetInt(key) : (object)PlayerPrefs.GetFloat(key))
                : null).ToArray();
            foreach (var key in PrefKeys) PlayerPrefs.DeleteKey(key);
            oldListenerVolume = AudioListener.volume;
            ReloadSettings();

            oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            oldBackground = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>("SettingsVirtualKB");

            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            view = (Component)Object.FindFirstObjectByType(Find("UI.SettingsView"), FindObjectsInactive.Include);
            flow = (Component)Object.FindFirstObjectByType(Find("Core.GameFlow"));
            screens = (Component)Object.FindFirstObjectByType(Find("UI.GameScreenController"));
            Assert.That(view, Is.Not.Null, "Main에 설정 화면이 있다.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (view != null) Call(view, "ResetKeys");
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
            InputSystem.settings.backgroundBehavior = oldBackground;
            for (var i = 0; i < PrefKeys.Length; i++)
            {
                PlayerPrefs.DeleteKey(PrefKeys[i]);
                switch (savedPrefs[i])
                {
                    case string text: PlayerPrefs.SetString(PrefKeys[i], text); break;
                    case int number: PlayerPrefs.SetInt(PrefKeys[i], number); break;
                    case float value: PlayerPrefs.SetFloat(PrefKeys[i], value); break;
                }
            }

            PlayerPrefs.Save();
            ReloadSettings();
            AudioListener.volume = oldListenerVolume;
            Time.timeScale = 1f;
            yield return null;
        }

        private bool IsOpen => (bool)Get(view, "IsOpen");
        private string State => Get(flow, "State").ToString();
        private Button StartSettingsButton =>
            ((Component)Field<object>(screens, "startPanel")).GetComponentsInChildren<Button>(true).First(b => b.name == "SettingsButton");

        private IEnumerator Press(Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        [UnityTest]
        public IEnumerator Title_SettingsOpensTabsAndEscapeCloses()
        {
            var names = ((Component)Field<object>(screens, "startPanel")).GetComponentsInChildren<Button>(true).Select(b => b.name).ToArray();
            Assert.That(names, Does.Contain("SettingsButton"));
            Assert.That(names, Does.Not.Contain("CreditsButton"), "CREDITS는 설정으로 옮겼다.");

            StartSettingsButton.onClick.Invoke();
            Assert.That(IsOpen, Is.True);
            Assert.That(Get(view, "CurrentTab").ToString(), Is.EqualTo("Bgm"), "처음에는 BGM 분류");
            var pages = Field<GameObject[]>(view, "pages");
            Assert.That(pages[0].activeSelf && !pages[1].activeSelf && !pages[2].activeSelf, Is.True);
            StringAssert.Contains("Kevin MacLeod", Field<Text>(view, "creditsText").text, "BGM 분류 아래에 출처");

            Field<Button[]>(view, "tabButtons")[1].onClick.Invoke();
            Assert.That(pages[1].activeSelf && !pages[0].activeSelf, Is.True, "조작/키 설정 분류로 바뀐다");
            Assert.That(Field<Text>(Field<Array>(view, "keyRows").GetValue(4), "keyText").text, Is.EqualTo("SPACE"), "빙의 기본 키는 Space(#619)");

            yield return Press(Key.Escape);
            Assert.That(IsOpen, Is.False, "Esc로 닫는다");
            Assert.That(State, Is.EqualTo("Start"));
        }

        [UnityTest]
        public IEnumerator OpeningMovesFocusInside_AndBlocksTheMenuBehindUntilClosed()
        {
            // 리뷰(#521 P2): 키보드로 SETTINGS를 눌러 열어도 포커스가 뒤의 SETTINGS 버튼에 남아 뒤 메뉴가 눌렸다.
            var events = UnityEngine.EventSystems.EventSystem.current;
            Assert.That(events, Is.Not.Null);
            var opener = StartSettingsButton;
            events.SetSelectedGameObject(opener.gameObject);
            opener.onClick.Invoke();
            Assert.That(IsOpen, Is.True);

            var selected = events.currentSelectedGameObject;
            Assert.That(selected, Is.Not.Null);
            Assert.That(selected.transform.IsChildOf(view.transform), Is.True, "포커스가 설정 화면 안으로 옮겨진다");
            var startGroup = opener.GetComponentInParent<CanvasGroup>();
            Assert.That(startGroup.interactable, Is.False, "열린 동안 뒤의 시작 화면은 조작할 수 없다");
            Assert.That(opener.IsInteractable(), Is.False, "뒤의 버튼은 키보드 이동·Submit 대상이 아니다");

            Call(view, "Close");
            Assert.That(startGroup.interactable, Is.True, "닫으면 시작 화면을 다시 조작할 수 있다");
            Assert.That(events.currentSelectedGameObject, Is.SameAs(opener.gameObject), "닫으면 여는 버튼으로 포커스가 돌아온다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Volumes_ApplyToListenerAndBgm_AndAreSaved()
        {
            StartSettingsButton.onClick.Invoke();
            Field<Slider>(view, "sfxSlider").value = 0.3f;
            Field<Slider>(view, "bgmSlider").value = 0.5f;
            Assert.That(AudioListener.volume, Is.EqualTo(0.3f).Within(1e-4f), "효과음 크기 = 전체 볼륨");
            Assert.That(PlayerPrefs.GetFloat("settings.sfxVolume"), Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(PlayerPrefs.GetFloat("settings.bgmVolume"), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(Field<Text>(view, "sfxValueText").text, Is.EqualTo("30%"));

            var bgm = (Component)Object.FindFirstObjectByType(Find("Core.BgmDirector"));
            Assert.That((float)Get(bgm, "EffectiveVolume"), Is.EqualTo(0.6f * 0.5f).Within(1e-3f), "곡 크기 × 배경음 크기");
            foreach (var source in bgm.GetComponents<AudioSource>())
                Assert.That(source.ignoreListenerVolume, Is.True, "BGM은 효과음 크기를 따르지 않는다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator HudBackgroundTransparency_DefaultsToSeventyPercent_AppliesToPlatesOnly_AndIsSaved()
        {
            Assert.That((float)Settings("HudBackgroundTransparency"), Is.EqualTo(0.7f).Within(1e-4f), "기본 70%(#633)");
            var hud = (Component)Object.FindFirstObjectByType(Find("UI.HUDController"), FindObjectsInactive.Include);
            Assert.That(hud, Is.Not.Null);
            var plate = hud.GetComponentsInChildren<Image>(true).First(i => i.name == "BottomPanel");
            var gauge = hud.GetComponentsInChildren<Image>(true).First(i => i.name == "Fill");
            var gaugeAlpha = gauge.color.a;
            yield return null;
            Assert.That(plate.color.a, Is.EqualTo(0.3f).Within(1e-3f), "기본 불투명도 30%");

            StartSettingsButton.onClick.Invoke();
            Call(view, "SelectTab", Enum.Parse(Find("UI.SettingsView+Tab"), "Display"));
            var slider = Field<Slider>(view, "hudOpacitySlider");
            Assert.That(slider.value, Is.EqualTo(0.7f).Within(1e-4f), "슬라이더 기본값 70%");
            slider.value = 0.6f;
            Assert.That(plate.color.a, Is.EqualTo(0.4f).Within(1e-3f), "배경 판만 바로 반영");
            Assert.That(gauge.color.a, Is.EqualTo(gaugeAlpha).Within(1e-6f), "게이지는 그대로");
            Assert.That(PlayerPrefs.GetFloat("settings.hudBackgroundTransparency"), Is.EqualTo(0.6f).Within(1e-4f));
            Assert.That(Field<Text>(view, "hudOpacityValueText").text, Is.EqualTo("60%"));

            ReloadSettings();
            Assert.That((float)Settings("HudBackgroundTransparency"), Is.EqualTo(0.6f).Within(1e-4f), "저장 후 다시 읽어도 유지");
        }

        [UnityTest]
        public IEnumerator BgmMutedToZeroThenRaised_ResumesTheSameTrack()
        {
            // 리뷰(#521 P2): 배경음을 0%로 낮춘 뒤 다시 올려도 같은 곡이 다시 재생되지 않았다(지금 곡까지 Stop되고 재개하지 않음).
            var bgm = (Component)Object.FindFirstObjectByType(Find("Core.BgmDirector"));
            yield return null;
            yield return null;
            var sources = bgm.GetComponents<AudioSource>();
            var playing = sources.FirstOrDefault(source => source.isPlaying);
            Assert.That(playing, Is.Not.Null, "타이틀 곡이 재생 중이다");
            var clip = playing.clip;

            StartSettingsButton.onClick.Invoke();
            Field<Slider>(view, "bgmSlider").value = 0f;
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(sources.Where(source => source.clip == clip).All(source => source.volume == 0f), Is.True, "0%면 소리는 0");

            Field<Slider>(view, "bgmSlider").value = 0.5f;
            yield return new WaitForSecondsRealtime(0.3f);
            var resumed = sources.FirstOrDefault(source => source.clip == clip && source.isPlaying);
            Assert.That(resumed, Is.Not.Null, "다시 올리면 같은 곡이 재생된다");
            Assert.That(resumed.volume, Is.GreaterThan(0f), "소리가 다시 난다");
        }

        [UnityTest]
        public IEnumerator Keys_AssignRules_AndResetRestoresDefaults()
        {
            StartSettingsButton.onClick.Invoke();
            Call(view, "SelectTab", Enum.Parse(Find("UI.SettingsView+Tab"), "Keys"));

            Assert.That(Call(view, "TryAssignKey", 4, "<Keyboard>/f"), Is.EqualTo(true), "빙의 키를 F로");
            var actions = Field<InputActionAsset>(view, "inputActions");
            var interact = actions.FindAction("Interact");
            Assert.That(interact.bindings.Any(b => b.effectivePath == "<Keyboard>/f"), Is.True, "게임 입력(Interact)에 적용된다");
            StringAssert.Contains("<Keyboard>/f", PlayerPrefs.GetString("settings.inputOverrides"), "저장된다");

            Assert.That(Call(view, "TryAssignKey", 0, "<Keyboard>/f"), Is.EqualTo(false), "다른 줄과 겹치면 거절");
            Assert.That(Field<Text>(view, "keyHintText").text, Does.Contain("이미"));
            Assert.That(Call(view, "TryAssignKey", 0, "<Keyboard>/escape"), Is.EqualTo(false), "고정 키는 거절");
            Assert.That((string)Call(view, "GetKeyPath", 0), Is.EqualTo("<Keyboard>/w"), "거절하면 그대로");

            Call(view, "ResetKeys");
            Assert.That((string)Call(view, "GetKeyPath", 4), Is.EqualTo("<Keyboard>/space"), "기본값으로");
            Assert.That((string)Call(view, "GetKeyPath", 5), Is.EqualTo("<Keyboard>/p"), "상점 기본 키는 P(#619)");
            Assert.That(PlayerPrefs.GetString("settings.inputOverrides"), Does.Not.Contain("<Keyboard>/f"));
            yield return null;
        }

        // 옛 버전(저장 형식 0)이 저장했을 법한 키를 직접 덮어쓴다. TryAssignKey는 겹침을 거절하므로 쓰지 않는다.
        private void SaveOldKey(string actionName, string part, string defaultPath, string newPath)
        {
            var actions = Field<InputActionAsset>(view, "inputActions");
            var action = actions.FindAction(actionName);
            var index = action.bindings.ToList().FindIndex(b =>
                !b.isComposite && (part == null ? !b.isPartOfComposite : b.isPartOfComposite && b.name == part) && b.path == defaultPath);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), actionName + "/" + part);
            action.ApplyBindingOverride(index, newPath);
        }

        private void MigrateOldSave()
        {
            var actions = Field<InputActionAsset>(view, "inputActions");
            PlayerPrefs.SetString("settings.inputOverrides", actions.SaveBindingOverridesAsJson());
            PlayerPrefs.SetInt("settings.inputBindingsVersion", 0);
            ReloadSettings();
            Find("UI.SettingsView").GetMethod("MigrateSavedBindings").Invoke(null, new object[] { actions });
            Assert.That(Settings("InputBindingsVersion"), Is.EqualTo(1), "버전이 갱신된다");
        }

        private void AssertDefaultKeys()
        {
            Assert.That((string)Call(view, "GetKeyPath", 0), Is.EqualTo("<Keyboard>/w"), "이동 위는 기본 W");
            Assert.That((string)Call(view, "GetKeyPath", 4), Is.EqualTo("<Keyboard>/space"), "빙의는 새 기본 Space");
            Assert.That((string)Call(view, "GetKeyPath", 5), Is.EqualTo("<Keyboard>/p"), "상점은 새 기본 P");
            var paths = Enumerable.Range(0, 6).Select(row => (string)Call(view, "GetKeyPath", row)).ToArray();
            Assert.That(paths.Distinct().Count(), Is.EqualTo(paths.Length), "겹치는 키가 없다");
        }

        [UnityTest]
        public IEnumerator Migration_SavedMoveSpaceDoesNotCollideWithNewSpaceInteract()
        {
            // 리뷰(#643 P2): 옛 버전에서 이동을 Space로 저장한 사용자가 새 Space 빙의 기본값과 겹쳐
            // 이동 입력이 자발 이탈까지 실행하던 문제.
            Call(view, "ResetKeys");
            SaveOldKey("Move", "up", "<Keyboard>/w", "<Keyboard>/space");
            SaveOldKey("Interact", null, "<Keyboard>/space", "<Keyboard>/e"); // 옛 기본값 E 저장
            MigrateOldSave();
            AssertDefaultKeys();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Migration_SavedMovePDoesNotCollideWithNewPShop()
        {
            // 리뷰(#643 P2): 이동을 P로 저장한 사용자가 새 상점 기본 P와 겹치던 문제.
            Call(view, "ResetKeys");
            SaveOldKey("Move", "up", "<Keyboard>/w", "<Keyboard>/p");
            MigrateOldSave();
            AssertDefaultKeys();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Migration_SavedInteractPDoesNotCollideWithNewPShop()
        {
            // 리뷰(#643 P2): 빙의를 P로 저장한 사용자는 P 한 번에 상점과 빙의·자발 이탈이 함께 반응할 수 있었다.
            Call(view, "ResetKeys");
            SaveOldKey("Interact", null, "<Keyboard>/space", "<Keyboard>/p");
            MigrateOldSave();
            AssertDefaultKeys();
            yield return null;
        }


        [UnityTest]
        public IEnumerator Story_ToggleIsSaved()
        {
            StartSettingsButton.onClick.Invoke();
            Assert.That((bool)Settings("StoryEnabled"), Is.True, "기본 켜짐");
            Field<Button>(view, "storyToggleButton").onClick.Invoke();
            Assert.That((bool)Settings("StoryEnabled"), Is.False);
            Assert.That(PlayerPrefs.GetInt("settings.storyEnabled"), Is.EqualTo(0));
            Assert.That(Field<Text>(view, "storyToggleText").text, Is.EqualTo("꺼짐"));
            yield return null;
        }

        // #703: 스토리 분류의 스토리 줄 아래에 혼잣말 켜짐/꺼짐 줄이 있고, 누르면 저장된다. 스토리 설정은 그대로다.
        [UnityTest]
        public IEnumerator Monologue_ToggleIsBelowStoryAndSaved()
        {
            StartSettingsButton.onClick.Invoke();
            var story = Field<Button>(view, "storyToggleButton");
            var monologue = Field<Button>(view, "monologueToggleButton");
            Assert.That(monologue, Is.Not.Null, "혼잣말 줄이 만들어진다");
            Assert.That(monologue, Is.Not.SameAs(story));
            Assert.That(monologue.transform.parent, Is.SameAs(story.transform.parent), "스토리 분류 안에 있다");
            Assert.That(((RectTransform)monologue.transform).anchoredPosition.y,
                Is.LessThan(((RectTransform)story.transform).anchoredPosition.y), "스토리 줄 아래에 있다");

            Assert.That(MonologueSetting, Is.True, "기본 켜짐");
            Assert.That(MonologueControllerOn, Is.True, "대사 시스템도 켜짐으로 읽는다");
            Assert.That(Field<Text>(view, "monologueToggleText").text, Is.EqualTo("켜짐"));
            monologue.onClick.Invoke();
            Assert.That(MonologueSetting, Is.False);
            Assert.That(MonologueControllerOn, Is.False, "설정 화면에서 끈 값을 대사 시스템이 바로 읽는다(#712 리뷰)");
            Assert.That(PlayerPrefs.GetInt("settings.monologueEnabled"), Is.EqualTo(0));
            Assert.That(Field<Text>(view, "monologueToggleText").text, Is.EqualTo("꺼짐"));
            Assert.That(Field<Text>(view, "storyToggleText").text, Is.EqualTo("켜짐"), "스토리 줄 글자는 바뀌지 않는다");
            Assert.That((bool)Settings("StoryEnabled"), Is.True, "스토리 설정은 그대로다");

            monologue.onClick.Invoke();
            Assert.That(MonologueSetting, Is.True, "다시 누르면 켜진다");
            Assert.That(MonologueControllerOn, Is.True, "대사 시스템도 다시 켜짐으로 읽는다");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Pause_SettingsOpensOverMenu_AndEscapeClosesOnlySettings()
        {
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            yield return null;
            yield return Press(Key.Escape);
            Assert.That(State, Is.EqualTo("Pause"), "Esc로 일시정지");
            var pauseSettings = Field<Button>(screens, "pauseSettingsButton");
            Assert.That(pauseSettings.interactable, Is.True, "일시정지 SETTINGS를 누를 수 있다");

            pauseSettings.onClick.Invoke();
            Assert.That(IsOpen, Is.True);
            yield return Press(Key.Escape);
            Assert.That(IsOpen, Is.False, "Esc는 설정만 닫는다");
            Assert.That(State, Is.EqualTo("Pause"), "같은 Esc로 메뉴까지 닫히지 않는다");

            yield return Press(Key.Escape);
            Assert.That(State, Is.EqualTo("Play"), "다음 Esc가 메뉴를 닫는다");

            StartSettingsButton.onClick.Invoke();
            Assert.That(IsOpen, Is.False, "게임 중(메뉴 없음)에는 열지 않는다");
        }
    }
}
#endif
