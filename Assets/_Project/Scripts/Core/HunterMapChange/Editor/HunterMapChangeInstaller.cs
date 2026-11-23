#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.HunterMapChange.Editor
{
    /// <summary>영혼 사냥꾼 맵 변경(#552) 컨트롤러 Prefab을 만들고 Main에 한 번 둔다. 맵 어댑터는 Scene에서 찾으므로 연결할 참조가 없다.</summary>
    public static class HunterMapChangeInstaller
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Map/HunterMapChange.prefab";
        private const string MainScene = "Assets/Scenes/Main.unity";

        [MenuItem("Tools/SoulShift/Map/Hunter/Build and Install Map Change")]
        public static void BuildAndInstall()
        {
            BuildPrefab();
            var scene = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            var instances = Object.FindObjectsByType<HunterMapChangeController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (instances.Length == 0)
            {
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            else if (instances.Length != 1) throw new InvalidOperationException("Main contains duplicate map change controllers.");
        }

        /// <summary>Prefab만 만든다(Main은 건드리지 않는다).</summary>
        public static void BuildPrefab()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before installing.");
            if (File.Exists(PrefabPath)) return;
            var root = new GameObject("HunterMapChange");
            try
            {
                root.AddComponent<HunterMapChangeController>();
                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
