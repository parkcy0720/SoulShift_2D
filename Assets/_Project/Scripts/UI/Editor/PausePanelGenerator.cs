using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > UI 메뉴로 PausePanel.prefab을 만들고 TitleShopTest Scene에 배치·연결한다.
    /// 화면 테스트 Scene을 하나로 유지하려고 별도 Scene을 만들지 않고 TitleShopTest에 PAUSE 패널을 더한다.
    /// 다시 실행하면 Prefab을 덮어쓰고, Scene의 기존 PausePanel은 지운 뒤 다시 배치한다.
    /// </summary>
    public static class PausePanelGenerator
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/PausePanel.prefab";
        private const string TestScenePath = "Assets/Scenes/Test/TitleShopTest.unity";
        private const string PanelName = "PausePanel";

        // TitleShopTest의 START·SHOP 패널과 같은 크기·색을 쓴다.
        private const int FontSize = 16;
        private static readonly Vector2 ButtonSize = new Vector2(160f, 30f);
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.6f); // 뒤의 게임 화면이 보이게 반투명
        private static readonly Color ButtonColor = new Color(0.25f, 0.25f, 0.35f, 1f);

        private static Font font;

        [MenuItem("Tools/SoulShift/UI/Create Pause Panel (TitleShopTest)", priority = 10)]
        public static void CreatePausePanel()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[PausePanel] Play 중에는 실행할 수 없습니다. Play를 끄고 다시 실행하세요.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
            var canvas = Object.FindFirstObjectByType<Canvas>();
            var controller = Object.FindFirstObjectByType<GameScreenController>();
            if (canvas == null || controller == null)
            {
                Debug.LogError($"[PausePanel] {TestScenePath}에서 Canvas 또는 GameScreenController를 찾지 못했습니다.");
                return;
            }

            var old = canvas.transform.Find(PanelName);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var panel = BuildPanel(canvas.transform, out var resume, out var settings, out var title);

            // 마지막 자식으로 두어 다른 패널 위에 그려지게 한다.
            panel.transform.SetAsLastSibling();

            EnsureFolder(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAssetAndConnect(panel, PrefabPath, InteractionMode.AutomatedAction);

            var so = new SerializedObject(controller);
            so.FindProperty("pausePanel").objectReferenceValue = panel.GetComponent<UIPanel>();
            so.FindProperty("resumeButton").objectReferenceValue = resume;
            so.FindProperty("pauseSettingsButton").objectReferenceValue = settings;
            so.FindProperty("pauseTitleButton").objectReferenceValue = title;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[PausePanel] 생성 완료: {PrefabPath}, {TestScenePath}에 배치. Play → START → ESC로 확인한다.");
        }

        /// <summary>화면 전체를 덮는 반투명 배경 + 제목 + 버튼 3개(계속·설정·타이틀).</summary>
        private static GameObject BuildPanel(Transform canvas, out Button resume, out Button settings, out Button title)
        {
            var root = CreateRect(PanelName, canvas);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            // 배경이 클릭을 막아 PAUSE 중 뒤쪽 UI가 눌리지 않게 한다.
            var background = root.gameObject.AddComponent<Image>();
            background.color = DimColor;
            root.gameObject.AddComponent<CanvasGroup>();
            root.gameObject.AddComponent<UIPanel>();

            var heading = CreateText("Title", root, "PAUSED");
            heading.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            heading.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            heading.rectTransform.anchoredPosition = new Vector2(0f, 80f);
            heading.rectTransform.sizeDelta = new Vector2(300f, 40f);
            heading.fontSize = FontSize * 2;

            // 버튼 글자는 START·SHOP 화면과 같이 임시 영문. 한글 폰트·디자인은 별도 이슈에서 적용한다.
            resume = CreateButton("ResumeButton", root, "RESUME", 20f);
            settings = CreateButton("SettingsButton", root, "SETTINGS", -20f);
            title = CreateButton("TitleButton", root, "TITLE", -60f);
            settings.interactable = false; // TBD-12. 실행 중에는 GameScreenController가 다시 막는다.

            return root.gameObject;
        }

        private static Button CreateButton(string name, Transform parent, string label, float y)
        {
            var rect = CreateRect(name, parent);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = ButtonSize;

            var image = rect.gameObject.AddComponent<Image>();
            image.color = ButtonColor;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            var text = CreateText("Label", rect, label);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;
            return button;
        }

        private static Text CreateText(string name, Transform parent, string value)
        {
            var rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = FontSize;
            text.text = value;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false; // 클릭은 버튼 Image가 받는다.
            return text;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;

            var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
