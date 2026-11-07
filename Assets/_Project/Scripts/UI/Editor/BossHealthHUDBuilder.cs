using System.IO;
using SoulShift.Bosses;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static SoulShift.UI.EditorTools.UIBuildUtil;

namespace SoulShift.UI.EditorTools
{
    /// <summary>전용 HUD Prefab만 만든다. 기존 HUD·Main·보스 Prefab은 저장하거나 수정하지 않는다.</summary>
    public static class BossHealthHUDBuilder
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/UI/BossHealthHUD.prefab";
        private const string Art = "Assets/_Project/Art/UI/BossHealth_v1/SoulUI_BossHealth_";

        [MenuItem("Tools/SoulShift/UI/Boss Health/Build Prefab")]
        public static void Build()
        {
            var frame = Import("Frame"); var track = Import("Track"); var trail = Import("DamageTrail");
            var fills = new[] { Import("Fill_Warden"), Import("Fill_Inspector"), Import("Fill_Hunter") };
            var root = CreateRect("BossHealthHUD", null);
            try
            {
                Place(root, new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(300f, 42f));
                var group = root.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
                var panel = root.gameObject.AddComponent<UIPanel>();
                var font = LoadPixelFont(NameFontPath);
                var name = CreateShadowText("BossName", root, string.Empty, font, NameFontSize, TextAnchor.MiddleCenter, Color.white);
                Place(name.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(300f, 12f));
                var bar = CreateRect("BossBar", root);
                Place(bar, new Vector2(0.5f, 1f), new Vector2(0f, -13f), new Vector2(300f, 22f));
                Image Layer(string label, Sprite sprite, Vector2 size, bool filled)
                {
                    var rect = CreateRect(label, bar);
                    Place(rect, new Vector2(0.5f, 0.5f), Vector2.zero, size);
                    var image = rect.gameObject.AddComponent<Image>();
                    image.sprite = sprite;
                    image.raycastTarget = false;
                    if (filled) { image.type = Image.Type.Filled; image.fillMethod = Image.FillMethod.Horizontal; image.fillOrigin = (int)Image.OriginHorizontal.Left; }
                    return image;
                }
                Layer("Track", track, new Vector2(246f, 6f), false);
                var damage = Layer("DamageTrail", trail, new Vector2(246f, 6f), true);
                var health = Layer("Health", fills[0], new Vector2(246f, 6f), true);
                Layer("Frame", frame, new Vector2(300f, 22f), false);
                var hp = CreateText("HpText", bar, string.Empty, font, 8, TextAnchor.MiddleCenter, Color.white);
                Stretch(hp.rectTransform); hp.enabled = false;
                var controller = root.gameObject.AddComponent<BossHealthHUD>();
                var serialized = new SerializedObject(controller);
                serialized.FindProperty("panel").objectReferenceValue = panel;
                serialized.FindProperty("healthFill").objectReferenceValue = health;
                serialized.FindProperty("damageFill").objectReferenceValue = damage;
                serialized.FindProperty("bossName").objectReferenceValue = name;
                serialized.FindProperty("hpText").objectReferenceValue = hp;
                var sprites = serialized.FindProperty("bossFillSprites"); sprites.arraySize = 3;
                var definitions = serialized.FindProperty("bossDefinitions"); definitions.arraySize = 3;
                for (var i = 0; i < 3; i++)
                {
                    sprites.GetArrayElementAtIndex(i).objectReferenceValue = fills[i];
                    var key = i == 0 ? "Mid1" : i == 1 ? "Mid2" : "Final";
                    definitions.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/Boss_" + key + ".asset");
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
                PrefabUtility.SaveAsPrefabAsset(root.gameObject, PrefabPath);
                AssetDatabase.SaveAssets();
            }
            finally { Object.DestroyImmediate(root.gameObject); }
            Debug.Log("[BossHealthHUD] 전용 HUD Prefab 생성 완료. 공용 Scene·Prefab은 변경하지 않았습니다.");
        }

        private static Sprite Import(string name)
        {
            var path = Art + name + "_v1.png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new FileNotFoundException(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
