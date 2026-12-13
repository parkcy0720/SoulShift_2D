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
        public static readonly Color NameColor = new Color(.94f, .95f, .97f, 1f);
        // 2026-11-10 이름 결정(01 §12, 03): 1차 철쇄 집행관·2차 영혼 감찰관·최종 영혼 사냥꾼.
        public static readonly string[] DisplayNames = { "철쇄 집행관", "영혼 감찰관", "영혼 사냥꾼" };
        private static readonly string[] IconNames = { "Warden", "Inspector", "Hunter" };

        [MenuItem("Tools/SoulShift/UI/Boss Health/Build Prefab")]
        public static void Build()
        {
            var frame = Import("Frame"); var track = Import("Track"); var trail = Import("DamageTrail");
            var fills = new[] { Import("Fill_Warden"), Import("Fill_Inspector"), Import("Fill_Hunter") };
            var root = CreateRect("BossHealthHUD", null);
            try
            {
                Place(root, new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(300f, 45f));
                var group = root.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f; group.interactable = false; group.blocksRaycasts = false;
                var panel = root.gameObject.AddComponent<UIPanel>();
                var font = LoadPixelFont(NameFontPath);
                // 시안의 보스 이름: 크고 밝은 크림색(약 255,255,220). Galmuri11 12px(메뉴 글꼴과 같은 크기).
                var nameFont = LoadPixelFont(MenuFontPath);
                var name = CreateShadowText("BossName", root, string.Empty, nameFont, MenuFontSize, TextAnchor.MiddleCenter, NameColor);
                Place(name.rectTransform, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(300f, 14f));
                var bar = CreateRect("BossBar", root);
                Place(bar, new Vector2(0.5f, 1f), new Vector2(0f, -15f), new Vector2(300f, 22f));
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
                var names = serialized.FindProperty("bossDisplayNames"); names.arraySize = DisplayNames.Length;
                for (var i = 0; i < DisplayNames.Length; i++) names.GetArrayElementAtIndex(i).stringValue = DisplayNames[i];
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
            ApplyLayoutV2ToPrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("[BossHealthHUD] 전용 HUD Prefab 생성 완료. 공용 Scene·Prefab은 변경하지 않았습니다.");
        }

        /// <summary>
        /// 기존 BossHealthHUD.prefab을 HUD v2 체력판(#368)으로 바꾼다. 오브젝트·컨트롤러 참조는 유지하고 그림·위치·이름만 바꾼다.
        /// 판 그림이 체력 칸 바탕을 가지므로 예전 Track은 끄고, 판을 맨 뒤·채움을 그 위·이름을 맨 위에 둔다.
        /// </summary>
        public static void ApplyLayoutV2ToPrefab()
        {
            HUDLayoutV2Builder.ImportArt();
            using (var scope = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
            {
                var root = (RectTransform)scope.prefabContentsRoot.transform;
                Place(root, new Vector2(0.5f, 1f), new Vector2(0f, -HUDLayoutV2Builder.BossTop), HUDLayoutV2Builder.BossSize);
                var bar = (RectTransform)root.Find("BossBar");
                var name = (RectTransform)root.Find("BossName");
                if (bar == null || name == null) throw new System.InvalidOperationException("[BossHealthHUD] BossBar·BossName이 없습니다.");
                Stretch(bar);

                var frame = (RectTransform)bar.Find("Frame");
                frame.GetComponent<Image>().sprite = HUDLayoutV2Builder.Sprite("SoulUI_BS_BossCompact");
                HUDLayoutV2Builder.PlaceLocal(frame, new Rect(0f, 0f, HUDLayoutV2Builder.BossSize.x, HUDLayoutV2Builder.BossSize.y));
                frame.SetSiblingIndex(0);
                var track = bar.Find("Track");
                if (track != null)
                {
                    var image = track.GetComponent<Image>();
                    image.enabled = true;
                    image.sprite = HUDLayoutV2Builder.Sprite("SoulUI_BS_BossCompact_Track");
                    HUDLayoutV2Builder.PlaceLocal((RectTransform)track, new Rect(13,17,174,5));
                }
                var hpRect = new Rect(13.5f, 17.5f, 173f, 4f);
                foreach (var layer in new[] { "DamageTrail", "Health", "HpText" })
                    HUDLayoutV2Builder.PlaceLocal((RectTransform)bar.Find(layer), hpRect);

                var iconRect = (RectTransform)bar.Find("BossIcon");
                if (iconRect == null) iconRect = CreateRect("BossIcon", bar);
                HUDLayoutV2Builder.PlaceLocal(iconRect, new Rect(21f, 11f, 21f, 21f));
                var icon = iconRect.GetComponent<Image>() ?? iconRect.gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                icon.enabled = false;
                iconRect.gameObject.SetActive(false);

                HUDLayoutV2Builder.PlaceLocal(name, new Rect(14f, 5f, 80f, 10f));
                var nameText = name.GetComponent<Text>();
                nameText.font = LoadPixelFont(NameFontPath);
                nameText.fontSize = NameFontSize;
                nameText.color = NameColor;
                nameText.alignment = TextAnchor.MiddleLeft;
                name.SetAsLastSibling();

                var controller = root.GetComponent<BossHealthHUD>();
                var serialized = new SerializedObject(controller);
                serialized.FindProperty("bossIcon").objectReferenceValue = null;
                serialized.FindProperty("bossIconSprites").arraySize = 0;
                var fills = serialized.FindProperty("bossFillSprites");
                fills.arraySize = 3;
                for (var i = 0; i < 3; i++) fills.GetArrayElementAtIndex(i).objectReferenceValue = HUDLayoutV2Builder.Sprite("SoulUI_BS_Fill_Boss");
                bar.Find("Health").GetComponent<Image>().sprite = HUDLayoutV2Builder.Sprite("SoulUI_BS_Fill_Boss");
                bar.Find("DamageTrail").GetComponent<Image>().sprite = HUDLayoutV2Builder.Sprite("SoulUI_BS_Fill_Trail");
                var countdown = root.Find("Countdown")?.GetComponent<Text>()
                    ?? CreateShadowText("Countdown", root, string.Empty, LoadPixelFont(SmallFontPath), SmallFontSize, TextAnchor.MiddleRight, Color.white);
                HUDLayoutV2Builder.PlaceLocal(countdown.rectTransform, new Rect(105,5,81,10));
                serialized.FindProperty("countdownText").objectReferenceValue = countdown;
                serialized.FindProperty("showNumbers").boolValue = false;
                var names = serialized.FindProperty("bossDisplayNames"); names.arraySize = DisplayNames.Length;
                for (var i = 0; i < DisplayNames.Length; i++) names.GetArrayElementAtIndex(i).stringValue = DisplayNames[i];
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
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
