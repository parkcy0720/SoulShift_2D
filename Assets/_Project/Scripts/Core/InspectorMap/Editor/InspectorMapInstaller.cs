#if UNITY_EDITOR
using System;
using System.IO;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.InspectorMap.Editor
{
    public static class InspectorMapInstaller
    {
        public const string ArtRoot = "Assets/_Project/Art/Map/Inspector_Observation_v1";
        public const string SettingsPath = "Assets/_Project/ScriptableObjects/Map/InspectorObservationArt.asset";
        public const string PrefabPath = "Assets/_Project/Prefabs/Map/InspectorObservationMap.prefab";

        [MenuItem("Tools/SoulShift/Map/Inspector/Build and Install Approved v2")]
        public static void BuildAndInstall()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (var path in Directory.GetFiles(ArtRoot, "*.png", SearchOption.AllDirectories)) Import(path.Replace('\\', '/'));
            var art = AssetDatabase.LoadAssetAtPath<InspectorMapArt>(SettingsPath);
            if (art == null) { art = ScriptableObject.CreateInstance<InspectorMapArt>(); AssetDatabase.CreateAsset(art, SettingsPath); }
            art.inspectorEnemy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/Enemy_BossMid2.asset");
            art.ground = new Sprite[256];
            for (var y = 0; y < 16; y++) for (var x = 0; x < 16; x++)
                art.ground[y * 16 + x] = AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/Ground/Inspector_ground_{y:00}_{x:00}.png");
            Sprite Load(string key) => AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/Sprites/Inspector_{key}.png");
            art.treeA = Load("tree_a"); art.treeB = Load("tree_b"); art.crescentArch = Load("crescent_arch"); art.eyeShrine = Load("eye_shrine");
            art.stump = Load("stump"); art.eyeStone = Load("eye_stone"); art.fern = Load("fern"); art.rubble = Load("rubble");
            art.leaves = Load("leaves"); art.pavingArc = Load("paving_arc"); art.root = Load("root"); art.column = Load("column"); art.moss = Load("moss");
            // #770: 발판은 윗판이 눌려 내려가는 click 3단계 그림을 쓴다(평소·눌리는 중·눌림).
            art.plateDormant = Load("plate_dormant_click_v1"); art.platePressing = Load("plate_pressing_click_v1");
            art.plateActive = Load("plate_active_click_v1"); art.trackThree = Load("track_three");
            if (!art.Validate(out var error)) throw new InvalidOperationException(error);
            EditorUtility.SetDirty(art);
            TryApplyTheme(AssetDatabase.LoadAssetAtPath<BossMapTheme>("Assets/_Project/ScriptableObjects/Map/BossThemes/Inspector.asset"));
            // #549's documented 3.6 = 1.8 x 2. This one shared data value also matches pending #564.
            var enemy = new SerializedObject(art.inspectorEnemy);
            enemy.FindProperty("moveSpeed").floatValue = 1.8f; enemy.ApplyModifiedPropertiesWithoutUndo();

            var prefabExists = File.Exists(PrefabPath);
            var root = prefabExists ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("InspectorObservationMap");
            try
            {
                var runtime = root.GetComponent<InspectorObservationMap>();
                if (runtime == null) runtime = root.AddComponent<InspectorObservationMap>();
                var settings = new SerializedObject(runtime); settings.FindProperty("art").objectReferenceValue = art;
                settings.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { if (prefabExists) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root); }
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            var instances = Object.FindObjectsByType<InspectorObservationMap>(FindObjectsSortMode.None);
            if (instances.Length == 0)
            {
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            }
            else if (instances.Length != 1) throw new InvalidOperationException("Main contains duplicate inspector map instances.");
            AssetDatabase.SaveAssets();
            Debug.Log("[Inspector549] Approved art imported, platform map installed once in Main. " + SoulShift.MapEffects.InspectorPlateBoost.PlateCount + " plates, movement x3 for 5s.");
        }

        private static void Import(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException("Missing art: " + path);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32; importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true; importer.wrapMode = TextureWrapMode.Clamp; importer.npotScale = TextureImporterNPOTScale.None;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; settings.spriteAlignment = (int)SpriteAlignment.Custom;
            var floor = path.Contains("/Ground/") || path.Contains("plate_") || path.Contains("track_three") || path.Contains("leaves") || path.Contains("paving_arc") || path.Contains("moss");
            settings.spritePivot = floor ? new Vector2(.5f, .5f) : new Vector2(.5f, 0f);
            importer.SetTextureSettings(settings); importer.SaveAndReimport();
        }

        /// <summary>Also used by the legacy theme builder so regenerating other themes preserves approved art.</summary>
        public static bool TryApplyTheme(BossMapTheme theme)
        {
            if (theme == null || theme.bossIndex != 1) return false;
            var art = AssetDatabase.LoadAssetAtPath<InspectorMapArt>(SettingsPath);
            if (art == null || !art.Validate(out _)) return false;
            theme.displayName = "영혼 감찰관 — 감시의 숲 · 초승달 관측 유적";
            theme.groundTint = Color.white; theme.fieldColor = Color.clear;
            theme.rimColor = new Color(.72f, .4f, .88f);
            foreach (var rule in theme.replacements)
            {
                switch (rule.sourceName)
                {
                    case "forest_tree": rule.sprite = art.treeA; break;
                    case "tree_stump": rule.sprite = art.stump; break;
                    case "fallen_log": rule.sprite = art.root; break;
                    case "forest_shrub": case "flower_grass": case "wooden_fence": rule.sprite = art.fern; break;
                    case "mossy_pillar": rule.sprite = art.column; break;
                    case "mossy_rock": rule.sprite = art.eyeStone; break;
                    case "orange_mushrooms": rule.sprite = art.moss; break;
                    case "lantern_post": rule.sprite = art.eyeStone; break;
                    case "ruined_arch_torch": rule.sprite = art.crescentArch; break;
                    case "stone_steps": rule.sprite = art.rubble; break;
                }
            }
            theme.groundDetails = Array.Empty<Sprite>();
            EditorUtility.SetDirty(theme); return true;
        }
    }
}
#endif
