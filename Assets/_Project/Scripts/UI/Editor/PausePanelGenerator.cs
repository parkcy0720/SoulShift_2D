using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > UI 메뉴로 PausePanel.prefab을 만들고 TitleShopTest Scene에 배치·연결한다.
    /// 화면 테스트 Scene을 하나로 유지하려고 별도 Scene을 만들지 않고 TitleShopTest에 PAUSE 패널을 더한다.
    /// 다시 실행하면 Prefab을 덮어쓰고, Scene의 기존 PausePanel은 지운 뒤 다시 배치한다.
    /// 끝나면 실행 전에 열려 있던 Scene으로 돌아간다.
    /// </summary>
    public static class PausePanelGenerator
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/PausePanel.prefab";
        private const string TestScenePath = "Assets/Scenes/Test/TitleShopTest.unity";
        private const string PanelName = "PausePanel";

        // HUD 등 다른 Canvas보다 위에 그려지도록 PAUSE 패널은 자체 정렬 순서를 가진다.
        private const int PauseSortingOrder = 100;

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

            // 저장된 Scene만 다시 열 수 있으므로, 모두 경로가 있을 때만 끝난 뒤 되돌린다.
            var previousSetup = EditorSceneManager.GetSceneManagerSetup();
            var canRestore = previousSetup.Length > 0 && previousSetup.All(s => !string.IsNullOrEmpty(s.path));

            var scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);
            try
            {
                Build(scene);
            }
            finally
            {
                if (canRestore && !(previousSetup.Length == 1 && previousSetup[0].path == TestScenePath))
                {
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                }
            }
        }

        private static void Build(UnityEngine.SceneManagement.Scene scene)
        {
            var controller = Object.FindFirstObjectByType<GameScreenController>();
            if (controller == null)
            {
                Debug.LogError($"[PausePanel] {TestScenePath}에서 GameScreenController를 찾지 못했습니다.");
                return;
            }

            // 아무 Canvas가 아니라 START 패널이 있는 Canvas에 붙인다(HUD Canvas에 붙지 않게).
            var so = new SerializedObject(controller);
            var startPanel = so.FindProperty("startPanel").objectReferenceValue as UIPanel;
            var canvas = startPanel != null ? startPanel.GetComponentInParent<Canvas>()?.rootCanvas : null;
            if (canvas == null)
            {
                Debug.LogError("[PausePanel] GameScreenController의 startPanel이 들어 있는 Canvas를 찾지 못했습니다.");
                return;
            }

            // 이전에 만든 패널은 연결된 참조와 이름 두 경로로 찾아 지워 중복을 막는다.
            if (so.FindProperty("pausePanel").objectReferenceValue is UIPanel oldLinked)
            {
                Object.DestroyImmediate(oldLinked.gameObject);
            }

            var oldNamed = canvas.transform.Find(PanelName);
            if (oldNamed != null)
            {
                Object.DestroyImmediate(oldNamed.gameObject);
            }

            font = LoadDefaultFont();
            var panel = BuildPanel(canvas.transform, out var resume, out var settings, out var title);

            // 같은 Canvas 안에서도 다른 패널 위에 그려지게 마지막 자식으로 둔다.
            panel.transform.SetAsLastSibling();

            // 숨긴 상태로 저장해, 컨트롤러가 없거나 연결이 빠진 Scene에서 화면을 덮지 않게 한다.
            panel.GetComponent<UIPanel>().SetVisible(false);

            EnsureFolder(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAssetAndConnect(panel, PrefabPath, InteractionMode.AutomatedAction);

            so.Update();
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
            Stretch(root);

            // HUD가 다른 Canvas에 있어도 PAUSE가 위에 오도록 정렬 순서를 따로 둔다.
            // 정렬을 덮어쓴 Canvas는 자기 GraphicRaycaster가 있어야 버튼 클릭을 받는다.
            var sorting = root.gameObject.AddComponent<Canvas>();
            sorting.overrideSorting = true;
            sorting.sortingOrder = PauseSortingOrder;
            root.gameObject.AddComponent<GraphicRaycaster>();

            // 배경이 클릭을 막아 PAUSE 중 뒤쪽 UI가 눌리지 않게 한다.
            var background = root.gameObject.AddComponent<Image>();
            background.color = DimColor;
            root.gameObject.AddComponent<CanvasGroup>();
            root.gameObject.AddComponent<UIPanel>();

            var heading = CreateText("Title", root, "PAUSED", font, FontSize * 2, TextAnchor.MiddleCenter, Color.white);
            heading.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            heading.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            heading.rectTransform.anchoredPosition = new Vector2(0f, 80f);
            heading.rectTransform.sizeDelta = new Vector2(300f, 40f);

            // 버튼 글자는 START·SHOP 화면과 같이 임시 영문. 한글 폰트·디자인은 별도 이슈에서 적용한다.
            // 설정 버튼 사용 여부는 GameScreenController가 정한다(TBD-12).
            resume = CreateButton("ResumeButton", root, "RESUME", 20f);
            settings = CreateButton("SettingsButton", root, "SETTINGS", -20f);
            title = CreateButton("TitleButton", root, "TITLE", -60f);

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

            var text = CreateText("Label", rect, label, font, FontSize, TextAnchor.MiddleCenter, Color.white);
            Stretch(text.rectTransform);
            return button;
        }
    }
}
