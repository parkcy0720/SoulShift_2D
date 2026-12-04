using System;
using UnityEditor;
using UnityEngine;

namespace SoulShift.UI.EditorTools
{
    /// <summary>
    /// Issue #131 시작·게임 오버·클리어 화면 에셋(Art/UI/GameScreens)의 임포트와 9-slice 테두리를 고정한다.
    /// 이 세트는 640x360 기준 1배 원본이라 화면에 그대로 표시한다(Docs/ArtPipeline/GameScreenAssets_v1.md).
    /// </summary>
    public sealed class GameScreenAssetImporter : AssetPostprocessor
    {
        public const string ArtRoot = "Assets/_Project/Art/UI/GameScreens";
        public const string LogoFile = "SoulShift_Logo_2D.png";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtRoot + "/", StringComparison.Ordinal) &&
                !assetPath.StartsWith("Assets/_Project/Resources/UI/QuitConfirmation/", StringComparison.Ordinal)) return;
            if (assetImporter is not TextureImporter importer) return;

            var file = System.IO.Path.GetFileName(assetPath);
            var smooth = IsHighResolution(file);

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.spritePivot = new Vector2(0.5f, 0.5f);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;

            // 로고와 제목 v3는 고해상도 원본을 줄여 쓰므로 Point로 두면 계단이 깨진다.
            // 그 그림들만 밉맵과 Trilinear로 줄이고, 나머지 픽셀 아트는 Point로 1배 표시한다.
            importer.filterMode = smooth ? FilterMode.Trilinear : FilterMode.Point;
            importer.mipmapEnabled = smooth;

            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);

            importer.spriteBorder = BorderFor(file);
        }

        /// <summary>
        /// 화면보다 큰 해상도로 그려 줄여 쓰는 그림인지. 로고(2172x724)와 PAUSE·GAME OVER·CLEAR 제목 v3(#694, 높이 216을 72로 표시)다.
        /// </summary>
        public static bool IsHighResolution(string file) =>
            file == LogoFile || (file.StartsWith("SoulUI_Title_", StringComparison.Ordinal) && file.EndsWith("_v3.png", StringComparison.Ordinal));

        /// <summary>원본 픽셀 기준 9-slice 테두리(왼쪽, 아래, 오른쪽, 위).</summary>
        public static Vector4 BorderFor(string file)
        {
            if (file.StartsWith("SoulUI_QuitPanel_9Slice_", StringComparison.Ordinal))
                return new Vector4(8, 8, 8, 8);
            if (file.StartsWith("SoulUI_QuitButton_", StringComparison.Ordinal) && file.Contains("_9Slice"))
                return new Vector4(10, 6, 10, 6);
            if (file.StartsWith("SoulUI_MenuButton_", StringComparison.Ordinal) && file.Contains("_9Slice"))
                return new Vector4(6, 5, 6, 5);
            if (file.StartsWith("SoulUI_ResultPanel_", StringComparison.Ordinal) && file.Contains("_9Slice"))
                return new Vector4(8, 8, 8, 8);
            if (file.StartsWith("SoulUI_ResultStatCard_", StringComparison.Ordinal) && file.Contains("_9Slice"))
                return new Vector4(6, 6, 6, 6);
            // 설정 화면(#518): 슬라이더 바 3, 채움 2·1, 키캡 4(모서리·테두리 두께만 고정하고 가운데를 늘린다).
            if (file.StartsWith("SoulUI_Settings_SliderTrack_", StringComparison.Ordinal)) return new Vector4(3, 3, 3, 3);
            if (file.StartsWith("SoulUI_Settings_SliderFill_", StringComparison.Ordinal)) return new Vector4(2, 1, 2, 1);
            if (file.StartsWith("SoulUI_Settings_KeyCap_", StringComparison.Ordinal)) return new Vector4(4, 4, 4, 4);
            return Vector4.zero;
        }
    }
}
