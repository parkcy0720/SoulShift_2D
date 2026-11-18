using System.IO;
using UnityEditor;
using UnityEngine;

namespace SoulShift.IntegrationEditor
{
    /// <summary>
    /// 영혼 폭탄(#505) 연출 PNG의 Import 설정을 맞춘다: Sprite(2D and UI) Single, 32 PPU, Point 필터, 압축 없음, Mip Maps 끔, Full Rect, Wrap Clamp.
    /// 구체 32x32px 6프레임과 폭발 128x128px 7프레임 모두 같은 설정이다. 여러 번 실행해도 같다.
    /// </summary>
    public static class BossSoulBombFxImport
    {
        public const string Folder = "Assets/_Project/Art/BossSkillVfx/SoulBomb/Resources";

        [MenuItem("Tools/SoulShift/Art/Apply Soul Bomb Fx Import")]
        public static void Apply()
        {
            foreach (var file in Directory.GetFiles(Folder, "*.png"))
            {
                var path = file.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    Debug.LogError($"[SoulBombFxImport] 가져오기 설정을 읽지 못했습니다: {path}");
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

                importer.wrapModeU = TextureWrapMode.Clamp;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }
    }
}
