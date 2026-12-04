using System;
using System.Collections.Generic;
using System.IO;
using SoulShift.Player;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Player.Editor
{
    /// <summary>
    /// 시간 종료 보스 점프 일격(#686) 8방향 자세 시트 12장(보스 3종 x 웅크림·공중·내려찍기·착지)을 게임용으로 가져온다.
    /// manifest.json의 사각형으로 Multiple 슬라이스를 만들고 32 PPU·Point·무압축·피벗(발 위치=불투명 영역 아래 가운데)을 설정한 뒤,
    /// Resources/BossTimeOverJumpData.asset에 방향별 그림·크기 배율·대사를 채운다. 다시 실행해도 안전하다.
    /// 메뉴 Tools/SoulShift/Art/Apply Boss Time Over Jump Art, 또는 batch -executeMethod SoulShift.Player.Editor.BossTimeOverJumpArtImporter.Apply.
    /// 원본 폴더는 기본 Temp/BossJump8Direction(프로젝트 루트 기준)이고, 환경 변수 BOSS_JUMP_SOURCE로 바꿀 수 있다.
    /// </summary>
    public static class BossTimeOverJumpArtImporter
    {
        public const string ArtRoot = "Assets/_Project/Art/BossTimeOver";
        public const string DataPath = ArtRoot + "/Resources/BossTimeOverJumpData.asset";
        private const string DefaultSource = "Temp/BossJump8Direction";
        private const string IdleRoot = "Assets/_Project/Art/Characters/Generated/BossLocomotion_v7/Sheets";
        private const float Ppu = 32f;
        private const byte AlphaThreshold = 40;

        private static readonly string[] Bosses = { "warden", "inspector", "hunter" };
        private static readonly string[] Names = { "철쇄 집행관", "영혼 감찰관", "영혼 사냥꾼" };
        // 12/3 회의 확정 문구(명세서 22.5 "보스 처치·시간 초과 대사").
        private static readonly string[] Lines =
        {
            "도망은 여기까지다. 운명을 받아들여라.",
            "관찰 종료. 네게 더 이상의 기회는 없다.",
            "우매한 자여. 발악은 여기까지다.",
        };
        private static readonly string[] Phases = { "crouch", "air", "dive", "land" };
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        [Serializable] private sealed class RectData { public int x, y, width, height; }
        [Serializable] private sealed class CellData { public string direction; public RectData unityRect; }
        [Serializable] private sealed class SheetData { public string boss, phase, path; public CellData[] cells; }
        [Serializable] private sealed class Manifest { public SheetData[] sheets; }

        [MenuItem("Tools/SoulShift/Art/Apply Boss Time Over Jump Art")]
        public static void Apply()
        {
            var source = Environment.GetEnvironmentVariable("BOSS_JUMP_SOURCE");
            Apply(string.IsNullOrEmpty(source) ? DefaultSource : source);
        }

        public static void Apply(string sourceDir)
        {
            var projectRoot = Directory.GetParent(Application.dataPath).FullName;
            var sourceRoot = Path.IsPathRooted(sourceDir) ? sourceDir : Path.Combine(projectRoot, sourceDir);
            var manifestPath = Path.Combine(sourceRoot, "manifest.json");
            if (!File.Exists(manifestPath)) throw new FileNotFoundException("manifest.json이 없습니다.", manifestPath);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(manifestPath));
            if (manifest == null || manifest.sheets == null || manifest.sheets.Length != Bosses.Length * Phases.Length)
                throw new InvalidDataException("manifest의 시트가 12개가 아닙니다.");

            // 1) 복사
            foreach (var sheet in manifest.sheets)
            {
                var dest = Path.Combine(projectRoot, ArtRoot, sheet.boss, sheet.phase + ".png");
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(Path.Combine(sourceRoot, sheet.path), dest, true);
            }

            AssetDatabase.Refresh();

            // 2) 가져오기 설정
            foreach (var sheet in manifest.sheets) Slice(sheet, projectRoot);
            AssetDatabase.Refresh();

            // 3) 데이터 에셋
            var data = AssetDatabase.LoadAssetAtPath<BossTimeOverJumpData>(DataPath);
            if (data == null)
            {
                Directory.CreateDirectory(Path.Combine(projectRoot, ArtRoot, "Resources"));
                data = ScriptableObject.CreateInstance<BossTimeOverJumpData>();
                AssetDatabase.CreateAsset(data, DataPath);
            }

            var entries = new BossTimeOverJumpData.BossEntry[Bosses.Length];
            for (var b = 0; b < Bosses.Length; b++)
            {
                var existing = data.Find(b);
                var entry = new BossTimeOverJumpData.BossEntry
                {
                    bossIndex = b,
                    bossId = Bosses[b],
                    displayName = Names[b],
                    line = existing != null && !string.IsNullOrEmpty(existing.line) ? existing.line : Lines[b],
                    spriteScale = ScaleFor(Bosses[b], projectRoot),
                };
                entry.crouch = Poses(Bosses[b], "crouch");
                entry.air = Poses(Bosses[b], "air");
                entry.dive = Poses(Bosses[b], "dive");
                entry.land = Poses(Bosses[b], "land");
                entries[b] = entry;
            }

            data.bosses = entries;
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BossTimeOverJump] 12시트·96자세 가져오기 완료. 배율 {entries[0].spriteScale:0.000}/{entries[1].spriteScale:0.000}/{entries[2].spriteScale:0.000}");
        }

        private static void Slice(SheetData sheet, string projectRoot)
        {
            var assetPath = $"{ArtRoot}/{sheet.boss}/{sheet.phase}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            var pixels = Read(Path.Combine(projectRoot, assetPath), out var w, out var h);
            var metas = new List<SpriteMetaData>();
            foreach (var cell in sheet.cells)
            {
                var rect = new RectInt(cell.unityRect.x, cell.unityRect.y, cell.unityRect.width, cell.unityRect.height);
                var box = Opaque(pixels, w, rect);
                var pivot = new Vector2(
                    Mathf.Clamp01((box.xMin + box.width * 0.5f - rect.x) / rect.width),
                    Mathf.Clamp01((box.yMin - rect.y) / (float)rect.height));
                metas.Add(new SpriteMetaData
                {
                    name = $"{sheet.boss}_{sheet.phase}_{cell.direction}",
                    rect = new Rect(rect.x, rect.y, rect.width, rect.height),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = pivot,
                });
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = Ppu;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 2048;
#pragma warning disable CS0618
            importer.spritesheet = metas.ToArray();
#pragma warning restore CS0618
            importer.SaveAndReimport();
        }

        private static BossTimeOverJumpData.PoseSet Poses(string boss, string phase)
        {
            var set = new BossTimeOverJumpData.PoseSet();
            var all = AssetDatabase.LoadAllAssetsAtPath($"{ArtRoot}/{boss}/{phase}.png");
            for (var d = 0; d < Directions.Length; d++)
            {
                var wanted = $"{boss}_{phase}_{Directions[d]}";
                foreach (var item in all)
                    if (item is Sprite sprite && sprite.name == wanted) set.directions[d] = sprite;
            }

            return set;
        }

        // 보스 대기 그림(S 방향 첫 프레임)의 몸통 크기에 점프 그림(웅크림 S)의 몸통 크기를 맞추는 배율.
        private static float ScaleFor(string boss, string projectRoot)
        {
            var idlePath = $"{IdleRoot}/{boss}_idle_8dir.png";
            var idleImporter = AssetImporter.GetAtPath(idlePath) as TextureImporter;
            var idlePpu = idleImporter != null ? idleImporter.spritePixelsPerUnit : Ppu;
            var idle = Read(Path.Combine(projectRoot, idlePath), out var iw, out var ih);
            var idleBox = Opaque(idle, iw, new RectInt(0, ih - 256, 256, 256));

            var crouchPath = $"{ArtRoot}/{boss}/crouch.png";
            var crouch = Read(Path.Combine(projectRoot, crouchPath), out var cw, out var ch);
            var cell = Math.Max(1, cw / 4);
            var crouchBox = Opaque(crouch, cw, new RectInt(0, ch - ch / 2, cell, ch / 2));

            var ratio = 0.5f * (idleBox.width / (float)crouchBox.width + idleBox.height / (float)crouchBox.height);
            return Mathf.Round(ratio * (Ppu / idlePpu) * 1000f) / 1000f;
        }

        private static Color32[] Read(string file, out int width, out int height)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                texture.LoadImage(File.ReadAllBytes(file));
                width = texture.width;
                height = texture.height;
                return texture.GetPixels32();
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        // rect는 Unity 좌표(왼쪽 아래 원점). 불투명(알파 > 임계값) 영역의 경계를 같은 좌표로 돌려준다.
        private static RectInt Opaque(Color32[] pixels, int width, RectInt rect)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (var y = rect.yMin; y < rect.yMax; y++)
            {
                for (var x = rect.xMin; x < rect.xMax; x++)
                {
                    if (pixels[y * width + x].a <= AlphaThreshold) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            }

            return maxX < 0 ? rect : new RectInt(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }
    }
}
