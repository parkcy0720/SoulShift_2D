#if UNITY_EDITOR
using System;
using SoulShift.InspectorMap;
using SoulShift.WardenLava;
using UnityEditor;
using UnityEngine;

namespace SoulShift.HunterMapAssets.Editor
{
    /// <summary>Connects Hunter-only art to the existing runtime prefabs. Never opens or saves Main.</summary>
    public static class HunterRuntimeArtInstaller
    {
        public const string PlatformArtPath = "Assets/_Project/ScriptableObjects/Map/HunterPlatformRuntimeArt.asset";
        private const string ArtRoot = "Assets/_Project/Art/Map/";

        [MenuItem("Tools/SoulShift/Map/Hunter/Connect Final Boss Lava and Platform Art")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before installing art.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var lava = AssetDatabase.LoadAssetAtPath<HunterMapArt>(ArtRoot + "Hunter_Final_Lava_v1/HunterLavaArt.asset");
            var platform = AssetDatabase.LoadAssetAtPath<HunterMapArt>(ArtRoot + "Hunter_Final_Platform_v1/HunterPlatformArt.asset");
            if (lava == null || platform == null) throw new InvalidOperationException("Hunter art catalogs are missing.");
            foreach (var path in new[] { ArtRoot + "Hunter_Final_Lava_v1/Materials/HunterLava_Molten_128.png",
                ArtRoot + "Hunter_Final_Lava_v1/Materials/HunterLava_Bank_128.png" })
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.isReadable = true; importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false; importer.SaveAndReimport();
            }
            var original = AssetDatabase.LoadAssetAtPath<InspectorMapArt>("Assets/_Project/ScriptableObjects/Map/InspectorObservationArt.asset");
            var runtime = AssetDatabase.LoadAssetAtPath<InspectorMapArt>(PlatformArtPath);
            if (runtime == null) { runtime = ScriptableObject.CreateInstance<InspectorMapArt>(); AssetDatabase.CreateAsset(runtime, PlatformArtPath); }
            runtime.name = "HunterPlatformRuntimeArt"; runtime.inspectorEnemy = original.inspectorEnemy;
            runtime.ground = platform.ground;
            runtime.spriteMaterial = platform.spriteMaterial;
            runtime.treeA = platform.Find("tree_a"); runtime.treeB = platform.Find("tree_b");
            runtime.crescentArch = platform.Find("crescent_arch"); runtime.eyeShrine = platform.Find("eye_shrine");
            runtime.stump = platform.Find("stump"); runtime.eyeStone = platform.Find("eye_stone");
            runtime.fern = platform.Find("fern"); runtime.rubble = platform.Find("rubble"); runtime.leaves = platform.Find("leaves");
            runtime.pavingArc = platform.Find("paving_arc"); runtime.root = platform.Find("root"); runtime.column = platform.Find("column");
            runtime.moss = platform.Find("moss"); runtime.plateDormant = platform.Find("plate_dormant");
            runtime.plateActive = platform.Find("plate_active"); runtime.trackThree = platform.Find("track_three");
            runtime.sensorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArtRoot + "Hunter_Final_Platform_v1/Prefabs/HunterPlatform_SensorAnimated.prefab");
            if (!runtime.Validate(out var error) || runtime.sensorPrefab == null) throw new InvalidOperationException(error ?? "Hunter sensor prefab missing.");
            EditorUtility.SetDirty(runtime);
            Connect("Assets/_Project/Prefabs/Map/WardenLavaMap.prefab", typeof(WardenLavaMap), lava);
            Connect("Assets/_Project/Prefabs/Map/InspectorObservationMap.prefab", typeof(InspectorObservationMap), runtime);
            AssetDatabase.SaveAssets();
            Debug.Log("[HunterRuntimeArt] Dedicated lava catalog and platform sprites/FX connected. Original boss art and Main preserved.");
        }

        private static void Connect(string path, Type type, UnityEngine.Object art)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var data = new SerializedObject(root.GetComponent(type));
                var property = data.FindProperty("hunterArt");
                if (property == null) throw new InvalidOperationException("Hunter art field missing: " + type.Name);
                property.objectReferenceValue = art; data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
#endif
