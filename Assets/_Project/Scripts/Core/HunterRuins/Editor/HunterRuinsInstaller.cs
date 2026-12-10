#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.HunterRuins.Editor
{
    /// <summary>
    /// 마력 유적(#551) 설치: 승인 PNG를 아트 에셋(ScriptableObject)에 연결하고 어댑터 Prefab을 만들어 Main에 한 번 둔다.
    /// 새 PNG를 만들거나 임포트 설정(32 PPU·Point·피벗)을 덮어쓰지 않고 이미 지정된 설정을 검사만 한다.
    /// </summary>
    public static class HunterRuinsInstaller
    {
        public const string ArtRoot = "Assets/_Project/Art/Map/Hunter_Final_Ruins_v1";
        public const string BurstRoot = "Assets/_Project/Art/Map/HunterRuins_Burst_v2";
        public const string ArtAssetPath = "Assets/_Project/ScriptableObjects/Map/HunterRuinsArt.asset";
        public const string PrefabPath = "Assets/_Project/Prefabs/Map/HunterRuinsMap.prefab";
        private const string MainScene = "Assets/Scenes/Main.unity";

        [MenuItem("Tools/SoulShift/Map/Hunter/Build and Install Mana Ruins")]
        public static void BuildAndInstall()
        {
            BuildAssets();
            var scene = EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            var instances = Object.FindObjectsByType<HunterRuinsMap>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (instances.Length == 0)
            {
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            else if (instances.Length != 1) throw new InvalidOperationException("Main contains duplicate ruins map instances.");

            AssetDatabase.SaveAssets();
            Debug.Log("[HunterRuins] Art linked, adapter prefab installed once in Main. The map stays off until Activate() is called.");
        }

        /// <summary>아트 에셋과 어댑터 Prefab만 만든다(Main은 건드리지 않는다).</summary>
        public static void BuildAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play before installing the ruins map.");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ValidateImports();
            var art = AssetDatabase.LoadAssetAtPath<HunterRuinsArt>(ArtAssetPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<HunterRuinsArt>();
                Directory.CreateDirectory(Path.GetDirectoryName(ArtAssetPath));
                AssetDatabase.CreateAsset(art, ArtAssetPath);
            }

            Fill(art);
            if (!art.Validate(out var error)) throw new InvalidOperationException(error);
            EditorUtility.SetDirty(art);

            var existed = File.Exists(PrefabPath);
            var root = existed ? PrefabUtility.LoadPrefabContents(PrefabPath) : new GameObject("HunterRuinsMap");
            try
            {
                var map = root.GetComponent<HunterRuinsMap>();
                if (map == null) map = root.AddComponent<HunterRuinsMap>();
                var data = new SerializedObject(map);
                data.FindProperty("art").objectReferenceValue = art;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                if (existed) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
        }

        private static Sprite Load(string folder, string name) =>
            AssetDatabase.LoadAssetAtPath<Sprite>($"{ArtRoot}/{folder}/HunterRuins_{name}.png");

        private static void Fill(HunterRuinsArt art)
        {
            art.ground = new Sprite[256];
            // 파일 이름의 행 번호 0이 원본 그림의 맨 윗줄이다(좌상단부터 행 우선).
            for (var row = 0; row < 16; row++)
                for (var column = 0; column < 16; column++)
                    art.ground[row * 16 + column] = Load("Ground", $"Ground_{row:00}_{column:00}");
            art.astralArch = Load("Sprites", "astral_arch"); art.obeliskGate = Load("Sprites", "obelisk_gate");
            art.marbleColumn = Load("Sprites", "marble_column"); art.brokenColumn = Load("Sprites", "broken_column");
            art.balustrade = Load("Sprites", "balustrade"); art.bookshelfLectern = Load("Sprites", "bookshelf_lectern");
            art.armillaryRing = Load("Sprites", "armillary_ring"); art.crystalPedestal = Load("Sprites", "crystal_pedestal");
            art.columnDrum = Load("Sprites", "column_drum"); art.marbleRubble = Load("Sprites", "marble_rubble");
            art.stoneFragments = Load("Sprites", "stone_fragments"); art.booksScrolls = Load("Sprites", "books_scrolls");
            art.flagstonePatch = Load("Sprites", "flagstone_patch");
            art.conduitStraight = Load("Sprites", "conduit_straight"); art.conduitCorner = Load("Sprites", "conduit_corner");
            art.conduitJunction = Load("Sprites", "conduit_junction");
            // #792: 예고는 v2 첫 프레임(바닥 원과 섬광)을 들고 있고 진하기만 올린다.
            var ring = AssetDatabase.LoadAssetAtPath<Sprite>($"{BurstRoot}/HunterRuins_burst_v2_00.png");
            art.telegraph = new[] { ring, ring, ring, ring };
            art.burst = new Sprite[4];
            for (var i = 0; i < 4; i++) art.burst[i] = AssetDatabase.LoadAssetAtPath<Sprite>($"{BurstRoot}/HunterRuins_burst_v2_{Mathf.Max(1, i):00}.png");
        }

        /// <summary>32 PPU·Point·무압축·Mipmap 끔·NPOT 유지를 검사한다. 어긋나면 예외(임포트 설정은 고치지 않는다).</summary>
        public static void ValidateImports()
        {
            var paths = Directory.GetFiles(ArtRoot, "*.png", SearchOption.AllDirectories);
            if (paths.Length != 280) throw new InvalidOperationException("Expected 280 ruins PNGs, found " + paths.Length);
            foreach (var raw in paths)
            {
                var path = raw.Replace('\\', '/');
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null || importer.spritePixelsPerUnit != 32 || importer.filterMode != FilterMode.Point || importer.mipmapEnabled
                    || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.npotScale != TextureImporterNPOTScale.None)
                    throw new InvalidOperationException("Ruins PNG import settings mismatch: " + path);
                if (path.Contains("/Ground/") && AssetDatabase.LoadAssetAtPath<Sprite>(path).rect.size != new Vector2(32, 32))
                    throw new InvalidOperationException("Ground tile is not 32x32: " + path);
            }
        }
    }
}
#endif
