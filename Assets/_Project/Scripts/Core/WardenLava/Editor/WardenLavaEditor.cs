#if UNITY_EDITOR
using System;
using System.IO;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.WardenLava.Editor
{
    public static class WardenLavaEditor
    {
        public const string ArtRoot = "Assets/_Project/Art/Map/Warden_AshfallChainwood_v1/Sprites/";
        public const string SettingsPath = "Assets/_Project/ScriptableObjects/Map/WardenLavaArt.asset";
        public const string PrefabPath = "Assets/_Project/Prefabs/Map/WardenLavaMap.prefab";
        public const string ScenePath = "Assets/Scenes/Main.unity";

        [MenuItem("Tools/SoulShift/Map/Warden Lava/Build and Install")]
        public static void BuildAndInstall()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var art = AssetDatabase.LoadAssetAtPath<WardenLavaArt>(SettingsPath);
            if (art == null) { art = ScriptableObject.CreateInstance<WardenLavaArt>(); AssetDatabase.CreateAsset(art, SettingsPath); }
            art.wardenEnemy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/Enemy_BossMid1.asset");
            art.ground = Variants("AshEarth"); art.lavaInterior = Variants("LavaInterior");
            art.lavaByMask = Table("Lava47", "LavaBlob");
            art.mossByMask = Table("DeadMoss47", "DeadMoss47");
            art.slateByMask = Table("BrokenSlate47", "BrokenSlate47");
            art.moltenMaterial = MaterialTexture("LavaFlow_A");
            art.basaltMaterial = MaterialTexture("BasaltBank_A");
            MaterialTexture("LavaFlow_B"); MaterialTexture("BasaltBank_B");
            art.landmarks = new[]
            {
                Landmark("Furnace", .88f, .86f), Landmark("Cage_Collapsed", .88f, .14f),
                Landmark("Brazier", .82f, .15f), Landmark("Slag_Cooled", .12f, .12f),
                Landmark("Decal_ChainCoil", .22f, .83f), Landmark("Decal_ScorchedRoots", .76f, .78f)
            };
            if (!art.Validate(out var error)) throw new InvalidOperationException(error);
            EditorUtility.SetDirty(art);
            UpdateWardenTheme();
            var root = new GameObject("WardenLavaMap");
            try
            {
                var arena = root.AddComponent<BossCombatArena>();
                var arenaData = new SerializedObject(arena);
                arenaData.FindProperty("boundaryRock").objectReferenceValue = Prop("Rock_Dark");
                arenaData.FindProperty("boundaryPillar").objectReferenceValue = Prop("Pillar_ChainAnchor");
                arenaData.ApplyModifiedPropertiesWithoutUndo();
                var runtime = root.AddComponent<WardenLavaMap>();
                var serialized = new SerializedObject(runtime);
                serialized.FindProperty("art").objectReferenceValue = art; serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var existing = UnityEngine.Object.FindObjectsByType<WardenLavaMap>(FindObjectsSortMode.None);
            if (existing.Length == 0)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                PrefabUtility.InstantiatePrefab(prefab, scene);
            }
            else if (existing.Length > 1) throw new InvalidOperationException("Duplicate Warden lava map instances in Main.");
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[WardenLava] Installed approved art, settings, prefab and one explicit Main instance.");
        }

        private static WardenLavaArt.Landmark Landmark(string name, float x, float y) => new WardenLavaArt.Landmark { sprite = Prop(name), normalizedPosition = new Vector2(x, y) };
        private static Texture2D MaterialTexture(string name)
        {
            var path = "Assets/_Project/Art/Map/Warden_AshfallChainwood_v2/Materials/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new InvalidOperationException("Missing v2 material: " + path);
            importer.textureType = TextureImporterType.Default; importer.isReadable = true;
            importer.filterMode = FilterMode.Point; importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.wrapMode = TextureWrapMode.Mirror;
            importer.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        private static Sprite Prop(string name) => Load("Props/Warden_" + name + ".png");
        private static Sprite[] Variants(string material)
        {
            var result = new Sprite[4];
            for (var i = 0; i < 4; i++) result[i] = Load("Tiles/Warden_" + material + "_" + (i + 1).ToString("00") + ".png");
            return result;
        }
        private static Sprite[] Table(string directory, string name)
        {
            var table = new Sprite[256];
            for (var m = 0; m < 256; m++) if (LavaTileGeometry.NormalizeMask(m) == m)
                table[m] = Load(directory + "/Warden_" + name + "_" + m.ToString("X2") + ".png");
            return table;
        }
        private static Sprite Load(string path)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtRoot + path);
            if (sprite == null) throw new InvalidOperationException("Missing sprite: " + ArtRoot + path);
            return sprite;
        }

        private static void UpdateWardenTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<BossMapTheme>("Assets/_Project/ScriptableObjects/Map/BossThemes/Warden.asset");
            if (theme == null) throw new InvalidOperationException("Existing Warden theme is required.");
            theme.groundTint = Color.white; theme.fieldColor = Color.clear;
            theme.displayName = "철쇄 집행관 — 재가 내리는 철쇄 수림";
            foreach (var replacement in theme.replacements)
            {
                switch (replacement.sourceName)
                {
                    case "forest_tree": replacement.sprite = Prop("Tree_Chain_BlueGray"); break;
                    case "tree_stump": replacement.sprite = Prop("Stump_Chain"); break;
                    case "fallen_log": replacement.sprite = Prop("Rubble_Stone"); break;
                    case "forest_shrub": replacement.sprite = Prop("Decal_ScorchedRoots"); break;
                    case "flower_grass": replacement.sprite = Prop("Decal_Shackle"); break;
                    case "wooden_fence": replacement.sprite = Prop("Cage_Collapsed"); break;
                    case "mossy_pillar": replacement.sprite = Prop("Pillar_ChainAnchor"); break;
                    case "mossy_rock": replacement.sprite = Prop("Rock_Dark"); break;
                    case "orange_mushrooms": replacement.sprite = Prop("Slag_Cooled"); break;
                    case "lantern_post": replacement.sprite = Prop("Lantern_Post"); break;
                    case "ruined_arch_torch": replacement.sprite = Prop("Arch_ChainGate"); break;
                    case "stone_steps": replacement.sprite = Prop("Rubble_Stone"); break;
                }
            }
            EditorUtility.SetDirty(theme);
        }
    }
}
#endif
