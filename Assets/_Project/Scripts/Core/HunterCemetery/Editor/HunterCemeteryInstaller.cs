#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.HunterCemetery.Editor
{
    /// <summary>
    /// 공포 묘지(#550) 설치: 승인 PNG를 아트 에셋(ScriptableObject)에 연결하고 어댑터 Prefab을 만들어 Main에 한 번 둔다.
    /// 새 PNG를 만들거나 임포트 설정(32 PPU·Point·피벗)을 덮어쓰지 않고 이미 지정된 설정을 검사만 한다.
    /// </summary>
    public static class HunterCemeteryInstaller
    {
        public const string ArtRoot = "Assets/_Project/Art/Map/Hunter_Final_Cemetery_v1";
        public const string ArtAssetPath = "Assets/_Project/ScriptableObjects/Map/HunterCemeteryArt.asset";
        public const string PrefabPath = "Assets/_Project/Prefabs/Map/HunterCemeteryMap.prefab";
        private const string MainScene = "Assets/Scenes/Main.unity";

        [MenuItem("Tools/SoulShift/Map/Hunter/Build and Install Fear Cemetery")]
        public static void BuildAndInstall()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before installing the cemetery map.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ValidateImports();
            var art = AssetDatabase.LoadAssetAtPath<HunterCemeteryArt>(ArtAssetPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<HunterCemeteryArt>();
                Directory.CreateDirectory(Path.GetDirectoryName(ArtAssetPath));
                AssetDatabase.CreateAsset(art, ArtAssetPath);
            }

            Fill(art);
            if (!art.Validate(out var error)) throw new InvalidOperationException(error);
            EditorUtility.SetDirty(art);

            var existed = File.Exists(PrefabPath);
            var root = existed ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("HunterCemeteryMap");
            try
            {
                var map = root.GetComponent<HunterCemeteryMap>();
                if (map == null) map = root.AddComponent<HunterCemeteryMap>();
                var data = new SerializedObject(map);
                data.FindProperty("art").objectReferenceValue = art;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (existed) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root);
            }

            var scene = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            var instances = Object.FindObjectsByType<HunterCemeteryMap>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (instances.Length == 0)
            {
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            else if (instances.Length != 1) throw new InvalidOperationException("Main contains duplicate cemetery map instances.");

            AssetDatabase.SaveAssets();
            Debug.Log("[HunterCemetery] Art linked, adapter prefab installed once in Main. The map stays off until Activate() is called.");
        }

        private static Sprite Load(string folder, string name) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/{folder}/HunterCemetery_{name}.png");

        private static void Fill(HunterCemeteryArt art)
        {
            art.ground = new Sprite[256];
            // 파일 이름의 행 번호 0이 원본 그림의 맨 윗줄이다(좌상단부터 행 우선).
            for (var row = 0; row < 16; row++)
                for (var column = 0; column < 16; column++)
                    art.ground[row * 16 + column] = Load("Ground", $"Ground_{row:00}_{column:00}");
            art.cryptDoor = Load("Sprites", "crypt_door"); art.bellArch = Load("Sprites", "bell_arch");
            art.deadTreeA = Load("Sprites", "dead_tree_a"); art.deadTreeB = Load("Sprites", "dead_tree_b");
            art.openSarcophagus = Load("Sprites", "open_sarcophagus"); art.coffinSlab = Load("Sprites", "coffin_slab");
            art.smallHeadstone = Load("Sprites", "small_headstone"); art.crossHeadstone = Load("Sprites", "cross_headstone");
            art.scytheHeadstone = Load("Sprites", "scythe_headstone"); art.brokenCross = Load("Sprites", "broken_cross");
            art.graveMound = Load("Sprites", "grave_mound"); art.graveRubble = Load("Sprites", "grave_rubble");
            art.flagstonePatch = Load("Sprites", "flagstone_patch"); art.funeralFlowers = Load("Sprites", "funeral_flowers");
            art.thornBush = Load("Sprites", "thorn_bush"); art.bones = Load("Sprites", "bones");
            art.mist = new[] { Load("FX", "mist_00"), Load("FX", "mist_01"), Load("FX", "mist_02"), Load("FX", "mist_03") };
            art.motes = new[] { Load("FX", "motes_00"), Load("FX", "motes_01"), Load("FX", "motes_02"), Load("FX", "motes_03") };
        }

        /// <summary>32 PPU·Point·무압축·Mipmap 끔·NPOT 유지를 검사한다. 어긋나면 예외(임포트 설정은 고치지 않는다).</summary>
        public static void ValidateImports()
        {
            var paths = Directory.GetFiles(ArtRoot, "*.png", SearchOption.AllDirectories);
            if (paths.Length != 280) throw new InvalidOperationException("Expected 280 cemetery PNGs, found " + paths.Length);
            foreach (var raw in paths)
            {
                var path = raw.Replace('\\', '/');
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null || importer.spritePixelsPerUnit != 32 || importer.filterMode != FilterMode.Point || importer.mipmapEnabled
                    || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.npotScale != TextureImporterNPOTScale.None)
                    throw new InvalidOperationException("Cemetery PNG import settings mismatch: " + path);
                if (path.Contains("/Ground/") && AssetDatabase.LoadAssetAtPath<Sprite>(path).rect.size != new Vector2(32, 32))
                    throw new InvalidOperationException("Ground tile is not 32x32: " + path);
            }
        }
    }
}
#endif
