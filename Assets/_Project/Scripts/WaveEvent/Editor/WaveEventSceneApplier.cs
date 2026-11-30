using System;
using SoulShift.Bosses;
using SoulShift.WaveEvent;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// 웨이브 이벤트(#629)를 Main 씬에 둔다. Main을 다시 생성하지 않고 SpawnDirector 오브젝트에 컨트롤러와 어댑터만 붙인다.
    /// 이미 있으면 같은 컴포넌트에 다시 연결하므로 여러 번 실행해도 하나씩만 남는다(MainSceneBuilder의 Apply 도구들과 같은 방식).
    /// </summary>
    public static class WaveEventSceneApplier
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string SettingsPath = "Assets/_Project/ScriptableObjects/Spawn/WaveEventSettings.asset";

        [MenuItem("Tools/SoulShift/Main/Apply Wave Event To Main", priority = 15)]
        public static void ApplyWaveEventToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[WaveEvent] Play 중에는 적용할 수 없습니다.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException($"Scene 저장에 실패했습니다: {ScenePath}");
        }

        private static void Apply()
        {
            var flow = UnityEngine.Object.FindFirstObjectByType<GameFlow>();
            var director = UnityEngine.Object.FindFirstObjectByType<SpawnDirector>();
            var bossDirector = UnityEngine.Object.FindFirstObjectByType<BossDirector>();
            var bounds = UnityEngine.Object.FindFirstObjectByType<MapBounds>();
            var player = GameObject.FindGameObjectWithTag("Player");
            if (flow == null || director == null || bossDirector == null || bounds == null || player == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·SpawnDirector·BossDirector·MapBounds·Player(태그)가 먼저 있어야 합니다.");

            var spawnSettings = (SpawnSettings)new SerializedObject(director).FindProperty("settings").objectReferenceValue;
            if (spawnSettings == null)
                throw new InvalidOperationException("SpawnDirector.settings가 비어 있습니다.");

            var settings = AssetDatabase.LoadAssetAtPath<WaveEventSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<WaveEventSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
                AssetDatabase.SaveAssets();
            }

            var controllers = UnityEngine.Object.FindObjectsByType<WaveEventController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var adapters = UnityEngine.Object.FindObjectsByType<SpawnDirectorWaveSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in controllers)
                if (c.gameObject != director.gameObject) throw new InvalidOperationException("[WaveEvent] SpawnDirector가 아닌 곳에 WaveEventController가 있어 저장하지 않고 멈춥니다: " + c.name);
            foreach (var a in adapters)
                if (a.gameObject != director.gameObject) throw new InvalidOperationException("[WaveEvent] SpawnDirector가 아닌 곳에 SpawnDirectorWaveSpawner가 있어 저장하지 않고 멈춥니다: " + a.name);

            var host = director.gameObject;
            var adapter = host.GetComponent<SpawnDirectorWaveSpawner>() ?? host.AddComponent<SpawnDirectorWaveSpawner>();
            Set(adapter, "director", director);
            Set(adapter, "mapBounds", bounds);
            Set(adapter, "settings", spawnSettings);

            var controller = host.GetComponent<WaveEventController>() ?? host.AddComponent<WaveEventController>();
            Set(controller, "gameFlow", flow);
            Set(controller, "settings", settings);
            Set(controller, "center", player.transform);
            Set(controller, "spawnerBehaviour", adapter);
            Set(controller, "bossDirector", bossDirector);
        }

        private static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var so = new SerializedObject(target);
            var prop = so.FindProperty(field);
            if (prop == null) throw new InvalidOperationException($"{target.GetType().Name}에 {field} 필드가 없습니다.");
            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
