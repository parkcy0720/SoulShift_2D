using System;
using SoulShift.InspectorMap;
using SoulShift.WaveEvent;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// 발판 웨이브(#683)를 Main 씬에 둔다. WaveEventSceneApplier가 만든 SpawnDirector 오브젝트(어댑터·정규 컨트롤러가 있는 곳)에
    /// PlateWaveController만 더한다. 이미 있으면 같은 컴포넌트에 다시 연결하므로 여러 번 실행해도 하나만 남는다.
    /// 먼저 "Apply Wave Event To Main"이 적용돼 있어야 한다.
    /// </summary>
    public static class PlateWaveSceneApplier
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";
        private const string SettingsPath = "Assets/_Project/ScriptableObjects/Spawn/PlateWaveSettings.asset";
        private const string BaseSettingsPath = "Assets/_Project/ScriptableObjects/Spawn/WaveEventSettings.asset";

        [MenuItem("Tools/SoulShift/Main/Apply Plate Wave To Main", priority = 16)]
        public static void ApplyPlateWaveToMain()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogWarning("[PlateWave] Play 중에는 적용할 수 없습니다.");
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
            var adapter = UnityEngine.Object.FindFirstObjectByType<SpawnDirectorWaveSpawner>(FindObjectsInactive.Include);
            var regular = UnityEngine.Object.FindFirstObjectByType<WaveEventController>(FindObjectsInactive.Include);
            var map = UnityEngine.Object.FindFirstObjectByType<InspectorObservationMap>(FindObjectsInactive.Include);
            var player = GameObject.FindGameObjectWithTag("Player");
            if (flow == null || adapter == null || regular == null || map == null || player == null)
                throw new InvalidOperationException("Main.unity에 GameFlow·SpawnDirectorWaveSpawner·WaveEventController·InspectorObservationMap·Player(태그)가 먼저 있어야 합니다(Apply Wave Event To Main 먼저).");

            var settings = AssetDatabase.LoadAssetAtPath<PlateWaveSettings>(SettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<PlateWaveSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }

            Set(settings, "baseSettings", AssetDatabase.LoadAssetAtPath<WaveEventSettings>(BaseSettingsPath));
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();

            var host = adapter.gameObject;
            var controller = host.GetComponent<PlateWaveController>() ?? host.AddComponent<PlateWaveController>();
            Set(controller, "gameFlow", flow);
            Set(controller, "settings", settings);
            Set(controller, "center", player.transform);
            Set(controller, "spawnerBehaviour", adapter);
            Set(controller, "plateMap", map);
            Set(controller, "regularWave", regular);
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
