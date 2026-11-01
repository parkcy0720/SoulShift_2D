using System;
using UnityEditor;
using UnityEngine;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// Issue #129 스킬 선택 UI 에셋(Art/UI/SkillSelection)의 픽셀 임포트와 9-slice 테두리를 고정한다.
    /// 원본은 SoulUI와 같은 2배 크기라 화면에는 절반으로 표시한다(Docs/ArtPipeline/SkillSelectionAssets_v1.md).
    /// </summary>
    public sealed class SkillSelectionAssetImporter : AssetPostprocessor
    {
        public const string ArtRoot = "Assets/_Project/Art/UI/SkillSelection";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot + "/", StringComparison.Ordinal)) return;
            if (assetImporter is not TextureImporter importer) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.spritePivot = new Vector2(0.5f, 0.5f);
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;

            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);

            importer.spriteBorder = BorderFor(System.IO.Path.GetFileName(assetPath));
        }

        /// <summary>원본 픽셀 기준 9-slice 테두리(왼쪽, 아래, 오른쪽, 위). 장식이 모두 이 안에 있어 늘려도 깨지지 않는다.</summary>
        public static Vector4 BorderFor(string file)
        {
            if (file.StartsWith("SoulUI_SkillPanel_9Slice", StringComparison.Ordinal)) return new Vector4(48, 48, 48, 48);
            if (file.StartsWith("SoulUI_CandidateCard_", StringComparison.Ordinal)
                && file.Contains("_9Slice")) return new Vector4(24, 24, 24, 24);
            if (file.StartsWith("SoulUI_Button_", StringComparison.Ordinal)
                && file.Contains("_9Slice")) return new Vector4(18, 10, 18, 10);
            return Vector4.zero;
        }
    }
}
