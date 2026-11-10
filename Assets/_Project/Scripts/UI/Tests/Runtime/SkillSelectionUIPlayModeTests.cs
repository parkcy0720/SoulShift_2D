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
        public IEnumerator ZeroThroughFiveCandidatesKeepOrderAndCenterWithoutOverlap()
        {
            for (var count = 0; count <= 5; count++)
            {
                var pool = Pool(count);
                if (count == 0) LogAssert.Expect(LogType.Warning, new Regex(".*후보가 없고 코인 보상 대상도 아니어서.*"));
                Assert.That(session.TryBegin("knight", Catalog(pool)), Is.True);
                yield return null;
                Assert.That(Open, Is.EqualTo(count > 0));
                var cards = Cards;
                for (var i = 0; i < cards.Length; i++)
                {
                    Assert.That(Button(cards[i]).gameObject.activeInHierarchy, Is.EqualTo(i < count));
                    if (i < count) Assert.That(Field<Text>(cards[i], "nameText").text, Is.EqualTo(pool[i].DisplayName));
                }
                if (count == 0) continue;
                Assert.That(Paused("Selection"), Is.True);
                Canvas.ForceUpdateCanvases();
                var frame = (RectTransform)panel.transform.Find("Frame");
                var row = (RectTransform)frame.Find("ChooseGroup/Cards");
                var first = (RectTransform)Button(cards[0]).transform;
                var last = (RectTransform)Button(cards[count - 1]).transform;
                var a = new Vector3[4]; var b = new Vector3[4]; var f = new Vector3[4];
                first.GetWorldCorners(a); last.GetWorldCorners(b); frame.GetWorldCorners(f);
                Assert.That((a[0].x + b[2].x) / 2, Is.EqualTo(row.TransformPoint(row.rect.center).x).Within(1f));
                Assert.That(a[0].x, Is.GreaterThan(f[0].x));
                Assert.That(b[2].x, Is.LessThan(f[2].x));
                for (var i = 1; i < count; i++)
                {
                    ((RectTransform)Button(cards[i - 1]).transform).GetWorldCorners(a);
                    ((RectTransform)Button(cards[i]).transform).GetWorldCorners(b);
                    Assert.That(a[2].x, Is.LessThan(b[0].x));
                }
            }
            Assert.That(wallet.Balance, Is.Zero);
        }

        [UnityTest]
        public IEnumerator FifthCardSelectsFifthSessionCandidateOnce()
        {
            var pool = Pool(5);
            session.TryBegin("knight", Catalog(pool));
            yield return null;
            Button(Cards[4]).onClick.Invoke();
            Confirm.onClick.Invoke(); Confirm.onClick.Invoke();
            Assert.That(inventory.Count, Is.EqualTo(1));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(pool[4]));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
            Assert.That(Open, Is.False);
            Assert.That(Paused("Selection"), Is.False);
        }

        [UnityTest]
        public IEnumerator FilteredIndexAndLevelNineToTenUseCorrectSkillAndTenPips()
        {
            var pool = Pool(5);
            inventory.TryStore(pool[0], 10, out _);
            inventory.TryStore(pool[2], 9, out var slot);
            var catalog = Catalog(pool);
            session.TryBegin("knight", catalog);
            yield return null;
            Assert.That(Field<Text>(Cards[1], "nameText").text, Is.EqualTo(pool[2].DisplayName));
            Assert.That(Field<Text>(Cards[1], "levelText").text, Is.EqualTo("Lv.9 → Lv.10"));
            var pips = Field<Image[]>(Cards[1], "levelPips");
            Assert.That(pips.Length, Is.EqualTo(10));
            Assert.That(pips.All(x => x.enabled && x.sprite == Field<Sprite>(controller, "pipFilled")), Is.True);
            Button(Cards[1]).onClick.Invoke(); Confirm.onClick.Invoke();
            Assert.That(inventory.Slots[slot].Level, Is.EqualTo(10));
            session.TryBegin("knight", catalog);
            Assert.That(session.Candidates.Count, Is.EqualTo(3));
            Assert.That(Field<Text>(Cards[1], "nameText").text, Is.EqualTo(pool[3].DisplayName));
        }

        [UnityTest]
        public IEnumerator AllMaxOffersHundredCoinsOnceAndHidesPips()
        {
            var pool = Pool(5);
            foreach (var skill in pool) inventory.TryStore(skill, 10, out _);
            session.TryBegin("knight", Catalog(pool));
            yield return null;
            Assert.That(Field<Text>(Cards[0], "nameText").text, Is.EqualTo("코인 100"));
            Assert.That(Field<Image[]>(Cards[0], "levelPips").All(x => !x.enabled), Is.True);
            Assert.That(Button(Cards[1]).gameObject.activeSelf, Is.False);
            CapturePreview("coin");
            Confirm.onClick.Invoke(); Confirm.onClick.Invoke();
            Assert.That(wallet.Balance, Is.EqualTo(100));
            Assert.That(Open, Is.False);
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
            Button(Cards[0]).onClick.Invoke(); Confirm.onClick.Invoke();
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Replacing));
            Assert.That(Field<Image[]>(Field<object>(controller, "newSkillCard"), "levelPips").Length, Is.EqualTo(10));
            CapturePreview("replacement");
            var old = inventory.Slots[0].Definition;
            Field<Button>(controller, "replaceCancelButton").onClick.Invoke();
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(old));
            Assert.That(Open, Is.False);
            session.TryBegin("knight", catalog);
            Button(Cards[0]).onClick.Invoke(); Confirm.onClick.Invoke();
            var slots = Field<Array>(controller, "slots");
            Assert.That(Field<Text>(slots.GetValue(0), "levelText").text, Is.EqualTo("10"));
            Field<Button>(slots.GetValue(0), "button").onClick.Invoke();
            Field<Button>(controller, "replaceConfirmButton").onClick.Invoke();
            Assert.That(inventory.Slots[0].Definition, Is.SameAs(fresh));
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(1));
            Assert.That(Open, Is.False);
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
            Button(Cards[4]).onClick.Invoke(); Confirm.onClick.Invoke();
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
            Button(Cards[0]).onClick.Invoke(); Confirm.onClick.Invoke();
            Assert.That(Paused("Selection"), Is.False);
        }

        [UnityTest]
        public IEnumerator ProductionDescriptionsFitAndFiveCardPreviewRendersAt640By360()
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
            CapturePreview("five-cards");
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
        private Button Confirm => Field<Button>(controller, "chooseConfirmButton");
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
