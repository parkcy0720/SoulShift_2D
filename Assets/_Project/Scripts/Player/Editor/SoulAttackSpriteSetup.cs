using System.Collections.Generic;
using System.Linq;
using SoulShift.Player;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>영혼 공격 시트 4장을 고정 셀로 분할하고 Player Prefab의 SoulAttackEffect에 프레임을 연결한다. 다시 실행해도 안전하다.</summary>
    public static class SoulAttackSpriteSetup
    {
        private const string ArtRoot = "Assets/_Project/Art/Characters/Generated/SoulBasicAttack_v1";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";

        private const string AttackSheet = ArtRoot + "/soul_attack_8dir.png";
        private const string CastSheet = ArtRoot + "/soul_cast_fx.png";
        private const string HitSheet = ArtRoot + "/soul_hit_fx.png";
        private const string TetherSheet = ArtRoot + "/soul_tether_8dir.png";

        [MenuItem("Tools/SoulShift/Art/Apply Soul Attack Sprites")]
        public static void Apply()
        {
            // 시트 크기 기준 셀: 영혼 자세 64px 6×8, 시전·적중 64px 7×1, 끈 128px 7×8. 행은 위에서 아래로 S,SW,W,NW,N,NE,E,SE.
            var attack = SliceSheet(AttackSheet, "soul_attack_8dir", 64, 6, 8);
            var cast = SliceSheet(CastSheet, "soul_cast_fx", 64, 7, 1);
            var hit = SliceSheet(HitSheet, "soul_hit_fx", 64, 7, 1);
            var tether = SliceSheet(TetherSheet, "soul_tether_8dir", 128, 7, 8);

            var root = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                var effect = root.GetComponent<SoulAttackEffect>();
                if (effect == null) effect = root.AddComponent<SoulAttackEffect>();

                var so = new SerializedObject(effect);
                SetSprites(so.FindProperty("attackPoseFrames"), attack);
                SetSprites(so.FindProperty("castFrames"), cast);
                SetSprites(so.FindProperty("hitFrames"), hit);
                SetSprites(so.FindProperty("tetherFrames"), tether);
                so.FindProperty("attackPoseColumns").intValue = 6;
                so.FindProperty("tetherColumns").intValue = 7;
                so.ApplyModifiedProperties();
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            Debug.Log($"영혼 공격 스프라이트 연결 완료: 자세 {attack.Length}, 시전 {cast.Length}, 적중 {hit.Length}, 끈 {tether.Length}");
        }

        private static void SetSprites(SerializedProperty array, Sprite[] sprites)
        {
            array.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }

        internal static Sprite[] SliceSheet(string path, string prefix, int cell, int columns, int rows)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.IO.FileNotFoundException(path);

            importer.textureType = TextureImporterType.Sprite;
            // 시트가 기본 최대 크기(2048)보다 크면 줄어들지 않게 올린다. 작은 시트의 설정은 건드리지 않는다.
            int sheetSize = Mathf.Max(columns, rows) * cell;
            if (sheetSize > importer.maxTextureSize) importer.maxTextureSize = Mathf.NextPowerOfTwo(sheetSize);
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);

            int height = rows * cell;
            var rects = new List<SpriteRect>();
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    string name = prefix + "_" + (row * columns + column);
                    rects.Add(new SpriteRect
                    {
                        name = name,
                        rect = new Rect(column * cell, height - (row + 1) * cell, cell, cell),
                        alignment = SpriteAlignment.Center,
                        pivot = new Vector2(0.5f, 0.5f),
                        spriteID = previous.TryGetValue(name, out var id) ? id : GUID.Generate()
                    });
                }
            }

            provider.SetSpriteRects(rects.ToArray());
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();

            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
            return rects.Select(r => sprites[r.name]).ToArray();
        }
    }
}
