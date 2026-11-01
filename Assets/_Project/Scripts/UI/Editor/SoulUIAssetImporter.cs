using System;
using UnityEditor;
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
                    importer.spritesheet =
                        new[]
                        {
                            Sprite("KillBadge", 0, 64, 192, 64),
                            Sprite("CoinBadge", 0, 0, 192, 64)
                        };
                    break;

                case "SoulUI_SkillIcons10_v1.png":
                    importer.spriteImportMode = SpriteImportMode.Multiple;
                    importer.spritesheet = SkillSprites();
                    break;

                case "SoulUI_CollapseGaugeStates_v1.png":
                    importer.spriteImportMode = SpriteImportMode.Multiple;
                    importer.spritesheet =
                        new[]
                        {
                            Sprite("Collapse_Normal", 0, 0, 120, 120),
                            Sprite("Collapse_Warning", 120, 0, 120, 120),
                            Sprite("Collapse_Danger", 240, 0, 120, 120)
                        };
                    break;

                default:
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePivot = new Vector2(0.5f, 0.5f);
                    break;
            }
        }

        private static SpriteMetaData[] SkillSprites()
        {
            var result = new SpriteMetaData[10];
            for (var index = 0; index < result.Length; index++)
            {
                var column = index % 5;
                var rowFromTop = index / 5;
                result[index] = Sprite($"Skill_{index:00}", column * 64, (1 - rowFromTop) * 64, 64, 64);
            }

            return result;
        }

        private static SpriteMetaData Sprite(string name, int x, int y, int width, int height)
        {
            return new SpriteMetaData
            {
                name = name,
                rect = new Rect(x, y, width, height),
                alignment = (int)SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f),
                border = Vector4.zero
            };
        }
    }
}
