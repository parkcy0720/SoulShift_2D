using System;
using System.Linq;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.UI.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.EditorTools
{
    public static class BossArrivalTestScene
    {
        private const string Main = "Assets/Scenes/Main.unity";
        private const string Test = "Assets/Scenes/Test/BossArrivalTest.unity";
        private const string MapThemes = "Assets/_Project/Prefabs/Map/BossThemes/BossMapThemes.prefab";

        [MenuItem("Tools/SoulShift/Bosses/Open Arrival Test Scene")]
        public static void Open()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Test) != null)
                EditorSceneManager.OpenScene(Test);
            else
                BuildForBatch();
        }

        public static void BuildForBatch()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Test) != null)
                throw new InvalidOperationException("BossArrivalTest already exists.");
            if (!AssetDatabase.CopyAsset(Main, Test))
                throw new InvalidOperationException("Could not copy the Main scene.");

            var scene = EditorSceneManager.OpenScene(Test);
            var director = Find<BossDirector>(scene);
            var flow = Find<GameFlow>(scene);
            var clock = Find<RunClock>(scene);
            var spawner = Find<SpawnDirector>(scene);
            var collapse = Find<CollapseSystem>(scene);
            var movement = Find<PlayerMovement>(scene);
            var shake = Find<CameraShake>(scene);
            var camera = shake.GetComponent<Camera>();
            if (camera == null) throw new InvalidOperationException("CameraShake requires the game camera.");

            var directorSettings = new SerializedObject(director);
            directorSettings.FindProperty("spawnDistance").floatValue = 4f;
            directorSettings.ApplyModifiedPropertiesWithoutUndo();

            var clockSettings = new SerializedObject(clock);
            var times = clockSettings.FindProperty("bossTimes");
            times.GetArrayElementAtIndex(0).floatValue = 25f;
            times.GetArrayElementAtIndex(1).floatValue = 175f;
            times.GetArrayElementAtIndex(2).floatValue = 325f;
            clockSettings.ApplyModifiedPropertiesWithoutUndo();

            var arrival = director.gameObject.AddComponent<BossArrivalSequence>();
            var settings = new SerializedObject(arrival);
            Set(settings, "flow", flow);
            Set(settings, "clock", clock);
            Set(settings, "spawner", spawner);
            Set(settings, "collapse", collapse);
            Set(settings, "movement", movement);
            Set(settings, "view", camera);
            Set(settings, "shake", shake);
            Set(settings, "alertSprite", AssetDatabase.LoadAssetAtPath<Sprite>(
                "Assets/_Project/Art/CombatFeedback/v1/BossEntranceAlert.png"));
            Set(settings, "alertMaterial", AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/_Project/Art/CombatFeedback/v1/Materials/CombatFeedback_Unlit.mat"));
            AddOverlay(settings);
            settings.ApplyModifiedPropertiesWithoutUndo();
            ConnectMapThemes(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save BossArrivalTest.");
            Debug.Log("Boss arrival test scene saved: " + Test);
        }

        [MenuItem("Tools/SoulShift/Bosses/Connect Map Themes In Arrival Test")]
        public static void ConnectMapThemesInTest()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            ConnectMapThemesForBatch();
        }

        public static void ConnectMapThemesForBatch()
        {
            var scene = EditorSceneManager.OpenScene(Test);
            if (!ConnectMapThemes(scene))
                throw new InvalidOperationException("The BossMapThemes prefab from PR #303 is missing.");
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("Could not save the map theme connection.");
        }

        private static bool ConnectMapThemes(Scene scene)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapThemes);
            if (prefab == null) return false;
            var instance = scene.GetRootGameObjects().FirstOrDefault(root =>
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root) == MapThemes);
            if (instance == null) instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);

            var controller = instance.GetComponents<MonoBehaviour>().First(component =>
                component != null && component.GetType().Name == "BossMapThemeController");
            var settings = new SerializedObject(controller);
            Set(settings, "mapBounds", Find<MapBounds>(scene));
            Set(settings, "bossDirector", Find<BossDirector>(scene));
            Set(settings, "gameFlow", Find<GameFlow>(scene));
            settings.FindProperty("usePortalRimColor").boolValue = true;
            settings.FindProperty("usePortalEmbers").boolValue = true;
            settings.FindProperty("rimWidth").floatValue = .25f;
            settings.FindProperty("rimShadowColor").colorValue = new Color(.025f, .012f, .035f, .94f);
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            return true;
        }

        private static T Find<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).First();

        private static void Set(SerializedObject target, string name, UnityEngine.Object value) =>
            target.FindProperty(name).objectReferenceValue = value != null ? value :
                throw new InvalidOperationException("Missing arrival test reference: " + name);

        private static void AddOverlay(SerializedObject settings)
        {
            var overlay = new GameObject("BossArrivalOverlay", typeof(RectTransform), typeof(Canvas));
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = overlay.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640f, 360f);
            scaler.matchWidthOrHeight = .5f;
            var font = AssetDatabase.LoadAssetAtPath<Font>(UIBuildUtil.MenuFontPath);
            if (font == null) throw new InvalidOperationException("Missing Galmuri font.");

            var dialogue = UIBuildUtil.CreateRect("Dialogue", overlay.transform);
            UIBuildUtil.Place(dialogue, new Vector2(.5f, 0f), new Vector2(0f, 66f), new Vector2(322f, 39f));
            var panel = dialogue.gameObject.AddComponent<UnityEngine.UI.Image>();
            panel.color = new Color(.07f, .06f, .10f, .94f);
            panel.raycastTarget = false;
            var line = UIBuildUtil.CreateText("Line", dialogue, "땅이 흔들려… 뭔가 올라오고 있어.",
                font, 12, TextAnchor.MiddleCenter, Color.white);
            UIBuildUtil.Stretch(line.rectTransform);
            dialogue.gameObject.SetActive(false);
            Set(settings, "dialogue", dialogue.gameObject);

            var countdown = UIBuildUtil.CreateShadowText("BossCountdown", overlay.transform, "",
                font, 12, TextAnchor.MiddleCenter, new Color(1f, .82f, .60f));
            UIBuildUtil.Place(countdown.rectTransform, new Vector2(.5f, 1f), new Vector2(0f, -42f), new Vector2(180f, 18f));
            countdown.gameObject.SetActive(false);
            Set(settings, "countdown", countdown);

            var flashRect = UIBuildUtil.CreateRect("TimeoutFlash", overlay.transform);
            UIBuildUtil.Stretch(flashRect);
            var flash = flashRect.gameObject.AddComponent<UnityEngine.UI.Image>();
            flash.raycastTarget = false;
            flash.gameObject.SetActive(false);
            Set(settings, "timeoutFlash", flash);
        }
    }
}
