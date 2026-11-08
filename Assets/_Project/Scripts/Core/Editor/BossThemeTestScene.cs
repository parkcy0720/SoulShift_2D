using SoulShift.Bosses;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// 보스 맵 전환을 빠르게 보는 확인용 Scene. Main을 복사해 BossMapThemes를 배치하고,
    /// 보스가 몇 초 만에 화면 안에서 나오도록 값만 바꾼다. Main.unity는 저장하지 않는다.
    /// </summary>
    [InitializeOnLoad]
    public static class BossThemeTestScene
    {
        private const string SourceScenePath = "Assets/Scenes/Main.unity";
        private const string TestScenePath = "Assets/Scenes/Test/BossThemeTest.unity";
        private const string AutoStartKey = "SoulShift.BossThemeTest.AutoStart";
        // 보스 시각 300·600·900초가 실제 5·10·15초가 된다.
        private const float TestRunClockScale = 60f;
        // 화면 세로 반높이(약 5.6유닛) 안쪽이라 포탈·등장 연출이 보인다. Main 기본값은 10.
        private const float TestBossSpawnDistance = 4f;

        static BossThemeTestScene()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        [MenuItem("Tools/SoulShift/Map/Boss Themes/Create Test Scene and Play")]
        public static void CreateAndPlay()
        {
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
            // 열린 Scene의 저장 여부는 사용자가 고른다(확인 화면).
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            AssetDatabase.DeleteAsset(TestScenePath);
            if (!AssetDatabase.CopyAsset(SourceScenePath, TestScenePath))
            {
                Debug.LogError("[BossThemeTest] Main.unity를 복사하지 못했습니다: " + SourceScenePath);
                return;
            }
            var scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);

            // Scene을 연 뒤에 에셋을 불러야 연결이 비지 않는다.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossMapThemeBuilder.PrefabPath);
            if (prefab == null) { Debug.LogError("[BossThemeTest] BossMapThemes.prefab이 없습니다."); return; }
            PrefabUtility.InstantiatePrefab(prefab, scene);

            var clock = Object.FindFirstObjectByType<RunClock>();
            if (clock != null)
            {
                var so = new SerializedObject(clock);
                so.FindProperty("debugTimeScale").floatValue = TestRunClockScale;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var director = Object.FindFirstObjectByType<BossDirector>();
            if (director != null)
            {
                var so = new SerializedObject(director);
                so.FindProperty("spawnDistance").floatValue = TestBossSpawnDistance;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.SaveScene(scene);

            SessionState.SetBool(AutoStartKey, true);
            EditorApplication.EnterPlaymode();
        }

        // Play에 들어가면 START 버튼을 누른 것처럼 바로 시작한다.
        private static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(AutoStartKey, false)) return;
            SessionState.SetBool(AutoStartKey, false);
            var flow = Object.FindFirstObjectByType<GameFlow>();
            if (flow != null) flow.StartGame();
            Debug.Log("[BossThemeTest] 시작: 보스 5초·10초·15초(실제 시간), 플레이어에서 4유닛 거리에 등장.");
        }
    }
}
