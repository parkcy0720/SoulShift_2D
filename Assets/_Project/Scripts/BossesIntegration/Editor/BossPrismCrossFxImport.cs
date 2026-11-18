using System.IO;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 교차 광선(#504) 연출 PNG의 Import 설정을 맞춘다: Sprite(2D and UI) Single, 32 PPU, Point 필터, 압축 없음, Mip Maps 끔, Full Rect.
    /// 광선 본체 타일만 가로 Wrap = Repeat(길이에 맞춰 이어 붙이려고)이고 나머지는 모두 Clamp다. 여러 번 실행해도 같다.
    /// </summary>
    public static class BossPrismCrossFxImport
    {
        public const string Folder = "Assets/_Project/Art/BossSkillVfx/PrismCross/Resources";
        private const string BeamTileFile = "PrismCross_BeamTile_v1.png";

        [MenuItem("Tools/SoulShift/Art/Apply Prism Cross Fx Import")]
        public static void Apply()
        {
            foreach (var file in Directory.GetFiles(Folder, "*.png"))
            {
                var path = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogError($"[PrismCrossFxImport] 가져오기 설정을 읽지 못했습니다: {path}");
                    continue;
                }

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 32f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.maxTextureSize = 128;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);

                importer.wrapModeU = Path.GetFileName(path) == BeamTileFile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }
    }
}
