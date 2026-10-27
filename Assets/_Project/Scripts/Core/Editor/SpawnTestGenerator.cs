using System.IO;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// Tools > SoulShift > Spawn 메뉴로 적 생성 확인용 SpawnTest Scene을 만든다.
    /// 숲 맵 확인 Scene(ForestMapTest)을 복사하고 GameFlow·RunClock·SpawnDirector를 더한다.
    /// 생성 설정(SpawnSettings.asset)은 처음 한 번만 만들고, 이후에는 Inspector에서 고친 값을 유지한다.
    /// </summary>
    public static class SpawnTestGenerator
    {
        private const string SourceScenePath = "Assets/Scenes/Test/ForestMapTest.unity";
        private const string TestScenePath = "Assets/Scenes/Test/SpawnTest.unity";
        private const string SettingsPath = "Assets/_Project/ScriptableObjects/Spawn/SpawnSettings.asset";
        private const string EnemyPrefabPath = "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab";

        // 5·10분 구간을 몇 초 안에 확인하도록 테스트 Scene에서만 시간을 빠르게 돌린다.
        private const float TestRunClockScale = 60f;

        [MenuItem("Tools/SoulShift/Spawn/Create Spawn Test Scene", priority = 0)]
        public static void CreateSpawnTestScene()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[SpawnTest] Play 중에는 실행할 수 없습니다. Play를 끄고 다시 실행하세요.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourceScenePath) == null)
            {
                Debug.LogError($"[SpawnTest] {SourceScenePath}가 없습니다. Tools > SoulShift > Map으로 숲 맵 Scene을 먼저 만드세요.");
                return;
            }

            LoadOrCreateSettings();

            AssetDatabase.DeleteAsset(TestScenePath);
            AssetDatabase.CopyAsset(SourceScenePath, TestScenePath);
            var scene = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Single);

            // Scene을 열면 메모리에 있던 에셋 객체가 정리될 수 있어, 연결하기 직전에 경로로 다시 불러온다.
            var settings = AssetDatabase.LoadAssetAtPath<SpawnSettings>(SettingsPath);

            // 적은 Player 태그로 대상을 찾는다(B의 EnemyBrain2D).
            var player = Object.FindFirstObjectByType<PlayerMovement>();
            if (player != null)
            {
                player.gameObject.tag = "Player";
            }

            var flowObject = new GameObject("GameFlow");
            var flow = flowObject.AddComponent<GameFlow>();

            var debug = new SerializedObject(flowObject.AddComponent<GameFlowDebugPanel>());
            debug.FindProperty("gameFlow").objectReferenceValue = flow;
            debug.FindProperty("alignRight").boolValue = true;
            debug.ApplyModifiedPropertiesWithoutUndo();

            var clock = flowObject.AddComponent<RunClock>();
            var clockSo = new SerializedObject(clock);
            clockSo.FindProperty("gameFlow").objectReferenceValue = flow;
            clockSo.FindProperty("debugTimeScale").floatValue = TestRunClockScale;
            clockSo.ApplyModifiedPropertiesWithoutUndo();

            var enemies = new GameObject("Enemies");
            var director = new GameObject("SpawnDirector").AddComponent<SpawnDirector>();
            var so = new SerializedObject(director);
            so.FindProperty("gameFlow").objectReferenceValue = flow;
            so.FindProperty("runClock").objectReferenceValue = clock;
            so.FindProperty("mapBounds").objectReferenceValue = Object.FindFirstObjectByType<MapBounds>();
            so.FindProperty("settings").objectReferenceValue = settings;
            so.FindProperty("viewCamera").objectReferenceValue = Camera.main;
            so.FindProperty("enemyParent").objectReferenceValue = enemies.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[SpawnTest] 생성 완료: {TestScenePath}. Play → 오른쪽 StartGame, WASD 이동. " +
                      $"RunClock {TestRunClockScale}배라 5분 구간은 약 5초, 10분 구간은 약 10초 뒤 시작한다.");
        }

        private static SpawnSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SpawnSettings>(SettingsPath);
            if (settings != null)
            {
                return settings;
            }

            EnsureFolder(Path.GetDirectoryName(SettingsPath));
            settings = ScriptableObject.CreateInstance<SpawnSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);

            // 지금 있는 적이 Enemy_Warrior 하나뿐이라 모든 구간에 넣어 둔다. 적 종류가 늘면 Inspector에서 추가한다.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            var so = new SerializedObject(settings);
            var phases = so.FindProperty("phases");
            for (var i = 0; i < phases.arraySize; i++)
            {
                var list = phases.GetArrayElementAtIndex(i).FindPropertyRelative("enemies");
                list.arraySize = 1;
                var entry = list.GetArrayElementAtIndex(0);
                entry.FindPropertyRelative("prefab").objectReferenceValue = prefab;
                entry.FindPropertyRelative("weight").floatValue = 1f;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            if (prefab == null)
            {
                Debug.LogWarning($"[SpawnTest] {EnemyPrefabPath}를 찾지 못했습니다. SpawnSettings의 적 Prefab을 직접 연결하세요.");
            }

            AssetDatabase.SaveAssets();
            return settings;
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
