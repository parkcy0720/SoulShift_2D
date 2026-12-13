using System;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace SoulShift.UI.EditorTools
{
    /// <summary>Issue #118 SoulUI 전용 픽셀 임포트와 시트 이름을 한곳에서 고정한다.</summary>
    public sealed class SoulUIAssetImporter : AssetPostprocessor
    {
        private const string Root = SoulUIAssetValidation.ArtRoot + "/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root, StringComparison.Ordinal)) return;
            if (assetImporter is not TextureImporter importer) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;

            // Unity 6에서는 spriteMeshType/spriteAlignment가 TextureImporter에서
            // TextureImporterSettings로 이동했다.
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);

            var file = System.IO.Path.GetFileName(assetPath);
            switch (file)
            {
                case "SoulUI_CounterBadges_v1.png":
                    importer.spriteImportMode = SpriteImportMode.Multiple;
                    SetSpriteRects(importer,
                        Sprite("KillBadge", 0, 64, 192, 64),
                        Sprite("CoinBadge", 0, 0, 192, 64));
                    break;

                case "SoulUI_SkillIcons10_v1.png":
                    importer.spriteImportMode = SpriteImportMode.Multiple;
                    SetSpriteRects(importer, SkillSprites());
                    break;

                case "SoulUI_CollapseGaugeStates_v1.png":
                    importer.spriteImportMode = SpriteImportMode.Multiple;
                    SetSpriteRects(importer,
                        Sprite("Collapse_Normal", 0, 0, 120, 120),
                        Sprite("Collapse_Warning", 120, 0, 120, 120),
                        Sprite("Collapse_Danger", 240, 0, 120, 120));
                    break;

                default:
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePivot = new Vector2(0.5f, 0.5f);
                    break;
            }
        }

        // TextureImporter.spritesheet는 사용 중단(CS0618)이라 Sprite Editor 데이터 공급자로 분할을 쓴다.
        // 같은 이름은 기존 spriteID를 재사용해 HUD.prefab 등이 가리키는 스프라이트 참조가 바뀌지 않게 한다.
        private static void SetSpriteRects(TextureImporter importer, params SpriteRect[] rects)
        {
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();

            var previous = provider.GetSpriteRects().ToDictionary(rect => rect.name, rect => rect.spriteID);
            foreach (var rect in rects)
            {
                rect.spriteID = previous.TryGetValue(rect.name, out var id) ? id : GUID.Generate();
            }

            provider.SetSpriteRects(rects);
            var names = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            names.SetNameFileIdPairs(rects.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
            provider.Apply();
        }

        private static SpriteRect[] SkillSprites()
        {
            var result = new SpriteRect[10];
            for (var index = 0; index < result.Length; index++)
            {
                var column = index % 5;
                var rowFromTop = index / 5;
                result[index] = Sprite($"Skill_{index:00}", column * 64, (1 - rowFromTop) * 64, 64, 64);
            }

            return result;
        }

        private static SpriteRect Sprite(string name, int x, int y, int width, int height)
        {
            return new SpriteRect
            {
                name = name,
                rect = new Rect(x, y, width, height),
                alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = Vector4.zero
            };
        }
    }
}
