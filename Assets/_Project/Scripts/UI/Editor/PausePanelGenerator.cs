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

            var so = new SerializedObject(controller);
            var canvas = FindScreenCanvas(so);
            if (canvas == null)
            {
                Debug.LogError("[PausePanel] GameScreenController의 startPanel이 들어 있는 Canvas를 찾지 못했습니다.");
                return;
            }

            RemoveOldPanel(so, "pausePanel", canvas.transform, PanelName);

            // 모양은 시작·결과 화면과 같은 SoulUI 생성 함수(#160)를 쓴다.
            var panel = GameScreenBuilder.BuildPausePanel(canvas.transform);
            var resume = panel.transform.Find("ResumeButton").GetComponent<Button>();
            var settings = panel.transform.Find("SettingsButton").GetComponent<Button>();
            var title = panel.transform.Find("TitleButton").GetComponent<Button>();

            // 같은 Canvas 안에서도 다른 패널 위에 그려지게 마지막 자식으로 둔다.
            panel.transform.SetAsLastSibling();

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
    }
}
