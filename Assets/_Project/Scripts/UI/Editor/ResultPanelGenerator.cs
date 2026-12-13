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
    /// 화면 모양은 GameScreenBuilder(#131)와 같다. TitleShopTest에는 RunClock·플레이어가 없어 결과 카드는 숨겨진다.
    /// </summary>
    public static class ResultPanelGenerator
    {
        private const string PrefabRoot = "Assets/_Project/Prefabs/UI";
        private const string TestScenePath = "Assets/Scenes/Test/TitleShopTest.unity";
        private const string GameOverName = "GameOverPanel";
        private const string ClearName = "ClearPanel";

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

            EnsureFolder(PrefabRoot);
            var gameFlow = so.FindProperty("gameFlow").objectReferenceValue as GameFlow;

            // 게임 오버: 재시작·타이틀(FR-U05). 클리어: 타이틀만(전이표에 CLEAR → PLAY 없음)
            var gameOver = GameScreenBuilder.BuildGameOverPanel(canvas.transform);
            var clear = GameScreenBuilder.BuildClearPanel(canvas.transform);
            GameScreenBuilder.ConnectResult(gameOver, gameFlow, null, null, null);
            GameScreenBuilder.ConnectResult(clear, gameFlow, null, null, null);
            var gameOverPanel = SavePrefab(gameOver, GameOverName);
            var clearPanel = SavePrefab(clear, ClearName);
            var restart = FindChildButton(gameOver, "RestartButton");
            var gameOverTitle = FindChildButton(gameOver, "TitleButton");
            var clearTitle = FindChildButton(clear, "TitleButton");

            so.Update();
            so.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel;
            so.FindProperty("gameOverRestartButton").objectReferenceValue = restart;
            so.FindProperty("gameOverTitleButton").objectReferenceValue = gameOverTitle;
            so.FindProperty("clearPanel").objectReferenceValue = clearPanel;
            so.FindProperty("clearTitleButton").objectReferenceValue = clearTitle;
            so.ApplyModifiedPropertiesWithoutUndo();

            EnsureDebugPanel(gameFlow);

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

        private static UIPanel SavePrefab(GameObject panel, string name)
        {
            PrefabUtility.SaveAsPrefabAssetAndConnect(panel, $"{PrefabRoot}/{name}.prefab", InteractionMode.AutomatedAction);
            return panel.GetComponent<UIPanel>();
        }

        private static Button FindChildButton(GameObject panel, string name) =>
            panel.GetComponentsInChildren<Button>(true).First(button => button.name == name);
    }
}
