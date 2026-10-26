using System.Linq;
using SoulShift.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > UI 메뉴로 GameOverPanel·ClearPanel Prefab을 만들고 TitleShopTest Scene에 배치·연결한다.
    /// PausePanelGenerator와 같은 방식이다. 다시 실행하면 Prefab을 덮어쓰고 Scene의 기존 패널은 지운 뒤 다시 배치한다.
    /// 결과 필드(시간·처치 수·코인 등)는 TBD-12라 자리만 둔다.
    /// </summary>
    public static class ResultPanelGenerator
    {
        private const string PrefabRoot = "Assets/_Project/Prefabs/UI";
        private const string TestScenePath = "Assets/Scenes/Test/TitleShopTest.unity";
        private const string GameOverName = "GameOverPanel";
        private const string ClearName = "ClearPanel";

        // PAUSE와 같은 높이. 결과 화면과 PAUSE는 동시에 열리지 않는다.
        private const int ResultSortingOrder = 100;

        // TitleShopTest의 START·SHOP·PAUSE 패널과 같은 크기·색을 쓴다.
        private const int FontSize = 16;
        private static readonly Vector2 ButtonSize = new Vector2(160f, 30f);
        private static readonly Color ButtonColor = new Color(0.25f, 0.25f, 0.35f, 1f);
        private static readonly Color GameOverDim = new Color(0.15f, 0f, 0f, 0.75f); // 실패는 붉은 기운
        private static readonly Color ClearDim = new Color(0f, 0.08f, 0.1f, 0.75f);  // 클리어는 청록 기운
        private static readonly Color PlaceholderColor = new Color(1f, 1f, 1f, 0.45f);

        private static Font font;

        [MenuItem("Tools/SoulShift/UI/Create Result Panels (TitleShopTest)", priority = 11)]
        public static void CreateResultPanels()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[ResultPanel] Play 중에는 실행할 수 없습니다. Play를 끄고 다시 실행하세요.");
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
                Debug.LogError($"[ResultPanel] {TestScenePath}에서 GameScreenController를 찾지 못했습니다.");
                return;
            }

            var so = new SerializedObject(controller);
            var canvas = FindScreenCanvas(so);
            if (canvas == null)
            {
                Debug.LogError("[ResultPanel] GameScreenController의 startPanel이 들어 있는 Canvas를 찾지 못했습니다.");
                return;
            }

            RemoveOldPanel(so, "gameOverPanel", canvas.transform, GameOverName);
            RemoveOldPanel(so, "clearPanel", canvas.transform, ClearName);

            font = LoadDefaultFont();
            EnsureFolder(PrefabRoot);

            // 게임 오버: 재시작·타이틀(FR-U05)
            var gameOver = BuildResultPanel(canvas.transform, GameOverName, "GAME OVER", GameOverDim);
            var restart = CreateButton("RestartButton", gameOver, "RESTART", -20f);
            var gameOverTitle = CreateButton("TitleButton", gameOver, "TITLE", -60f);
            var gameOverPanel = SavePrefab(gameOver, GameOverName);

            // 클리어: 타이틀만(전이표에 CLEAR → PLAY 없음)
            var clear = BuildResultPanel(canvas.transform, ClearName, "CLEAR", ClearDim);
            var clearTitle = CreateButton("TitleButton", clear, "TITLE", -40f);
            var clearPanel = SavePrefab(clear, ClearName);

            so.Update();
            so.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel;
            so.FindProperty("gameOverRestartButton").objectReferenceValue = restart;
            so.FindProperty("gameOverTitleButton").objectReferenceValue = gameOverTitle;
            so.FindProperty("clearPanel").objectReferenceValue = clearPanel;
            so.FindProperty("clearTitleButton").objectReferenceValue = clearTitle;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureDebugPanel(so.FindProperty("gameFlow").objectReferenceValue as GameFlow);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[ResultPanel] 생성 완료: {PrefabRoot}/{GameOverName}.prefab, {PrefabRoot}/{ClearName}.prefab, {TestScenePath}에 배치. " +
                      "Play → START → 오른쪽 디버그 버튼 GameOver·Clear로 확인한다.");
        }

        /// <summary>
        /// 게임 오버·클리어를 일으킬 시스템이 아직 없어서, 테스트 Scene에 상태 전환 디버그 버튼을 둔다.
        /// 화면 버튼을 가리지 않게 오른쪽 위에 놓는다.
        /// </summary>
        private static void EnsureDebugPanel(GameFlow gameFlow)
        {
            if (gameFlow == null || gameFlow.GetComponent<GameFlowDebugPanel>() != null)
            {
                return;
            }

            var panel = new SerializedObject(gameFlow.gameObject.AddComponent<GameFlowDebugPanel>());
            panel.FindProperty("gameFlow").objectReferenceValue = gameFlow;
            panel.FindProperty("area").rectValue = new Rect(10, 10, 240, 400);
            panel.FindProperty("alignRight").boolValue = true;
            panel.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>제목 + 결과 자리(TBD-12). 버튼은 화면마다 따로 붙인다.</summary>
        private static RectTransform BuildResultPanel(Transform canvas, string name, string heading, Color dim)
        {
            var root = CreateScreenPanel(name, canvas, dim, ResultSortingOrder);

            var title = CreateText("Title", root, heading, font, FontSize * 2, TextAnchor.MiddleCenter, Color.white);
            Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(300f, 40f));

            // 결과 필드가 확정되면 이 영역에 시간·처치 수·코인 등을 채운다.
            var result = CreateText("ResultSummary", root, "RESULT --", font, FontSize, TextAnchor.MiddleCenter, PlaceholderColor);
            Place(result.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(300f, 40f));

            // 같은 Canvas 안에서도 다른 패널 위에 그려지게 마지막 자식으로 둔다.
            root.SetAsLastSibling();
            return root;
        }

        private static UIPanel SavePrefab(RectTransform panel, string name)
        {
            PrefabUtility.SaveAsPrefabAssetAndConnect(panel.gameObject, $"{PrefabRoot}/{name}.prefab", InteractionMode.AutomatedAction);
            return panel.GetComponent<UIPanel>();
        }

        private static Button CreateButton(string name, Transform parent, string label, float y) =>
            CreateCenterButton(name, parent, label, font, FontSize, ButtonSize, ButtonColor, y);
    }
}
