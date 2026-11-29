using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SoulShift.Enemies;
using Object = UnityEngine.Object;

namespace SoulShift.Core.EditorTools
{
    /// <summary>원본 시트에서 게임용 소품과 독립 Prefab만 만든다. 공용 맵과 메인 Scene은 저장하지 않는다.</summary>
    public static class BossMapThemeBuilder
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Map/BossThemes/BossMapThemes.prefab";
        private const string ArtRoot = "Assets/_Project/Art/Map/BossThemes_v1";
        private const string DataRoot = "Assets/_Project/ScriptableObjects/Map/BossThemes";
        private static readonly string[] Keys = { "Warden", "Inspector", "Hunter" };
        private static readonly string[] Labels = { "철쇄 집행관 — 철쇄의 숲", "감찰관 — 감시의 숲", "영혼 사냥꾼 — 영혼의 성소" };
        private static readonly string[] Parts = { "grass", "dirt", "paving", "transition", "tree", "old_tree", "shrub", "pillar", "landmark_a", "landmark_b", "rock", "light_prop", "ritual", "scar", "trap", "rubble" };
        private static readonly int[] Widths = { 64, 64, 64, 64, 168, 144, 64, 64, 104, 104, 80, 64, 96, 96, 96, 64 };
        // 보스별 필드 색(임시 연출값). 집행관=핏빛 빨강·불씨 테두리, 감찰관=진한 보라, 사냥꾼=검정에 가까운 어둠·청록 테두리.
        private static readonly Color[] RimColors = { new Color(1f, 0.36f, 0.24f), new Color(0.8f, 0.42f, 1f), new Color(0.45f, 0.95f, 0.9f) };
        private static readonly Color[] FieldColors = { new Color(0.62f, 0.04f, 0.06f, 0.38f), new Color(0.4f, 0.08f, 0.75f, 0.42f), new Color(0.02f, 0.03f, 0.06f, 0.55f) };
        private static readonly Color[] GroundTints = { new Color(0.72f, 0.65f, 0.59f), new Color(0.68f, 0.62f, 0.74f), new Color(0.62f, 0.72f, 0.75f) };
        public const string RimMaterialPath = ArtRoot + "/BossFieldRim.mat";
        private const string ShadowMaterialPath = ArtRoot + "/BossFieldShadow.mat";
        private const string TintMaterialPath = ArtRoot + "/BossFieldTint.mat";
        private const string FxRoot = ArtRoot + "/Fx";
        private const int SparkFrameCount = 4;

        [MenuItem("Tools/SoulShift/Map/Boss Themes/Build Assets and Prefab")]
        public static void Build()
        {
            Directory.CreateDirectory(DataRoot);
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            var themes = new BossMapTheme[3];
            for (var index = 0; index < Keys.Length; index++) themes[index] = BuildTheme(index);
            var go = new GameObject("BossMapThemes");
            try
            {
                var controller = go.AddComponent<BossMapThemeController>();
                var serialized = new SerializedObject(controller);
                var property = serialized.FindProperty("themes");
                property.arraySize = themes.Length;
                for (var i = 0; i < themes.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = themes[i];
                ApplyFieldFx(serialized);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally { Object.DestroyImmediate(go); }
            AssetDatabase.SaveAssets();
            Debug.Log("[BossMapTheme] 소품 48종·테마 3종·독립 Prefab 생성 완료. 메인 Scene은 변경하지 않았습니다.");
        }

        /// <summary>테두리 띠·반짝이 텍스처의 가져오기 설정과 머티리얼 2개를 맞추고 컨트롤러에 연결한다. 테마·소품은 건드리지 않는다.</summary>
        public static void ApplyFieldFx(SerializedObject controller)
        {
            controller.FindProperty("rimMaterial").objectReferenceValue = BuildRimMaterial();
            controller.FindProperty("rimShadowMaterial").objectReferenceValue = BuildUnlitMaterial(ShadowMaterialPath, null);
            controller.FindProperty("fieldTintMaterial").objectReferenceValue = BuildLitMaterial(TintMaterialPath);
            var themes = controller.FindProperty("themes");
            for (var i = 0; i < themes.arraySize; i++)
                if (themes.GetArrayElementAtIndex(i).objectReferenceValue is BossMapTheme theme) ApplyThemeColors(theme, theme.bossIndex);
            var frames = controller.FindProperty("sparkleFrames");
            frames.arraySize = SparkFrameCount;
            for (var i = 0; i < SparkFrameCount; i++)
                frames.GetArrayElementAtIndex(i).objectReferenceValue = ImportFxSprite($"{FxRoot}/boss_field_spark_{i}.png");
        }

        /// <summary>바닥 어둡기(곱하기)·필드 색 층·테두리 색을 보스별 값으로 맞춘다.</summary>
        public static void ApplyThemeColors(BossMapTheme theme, int index)
        {
            // 최종 보스(2)는 포탈 외곽선 없이 판 뒤집기만 보이게 경계 테두리를 끈다(#638).
            theme.showFieldRim = index != 2;
            EditorUtility.SetDirty(theme);
            if (SoulShift.InspectorMap.Editor.InspectorMapInstaller.TryApplyTheme(theme)) return;
            theme.groundTint = GroundTints[index];
            theme.fieldColor = FieldColors[index];
            theme.rimColor = RimColors[index];
            EditorUtility.SetDirty(theme);
        }

        [MenuItem("Tools/SoulShift/Map/Boss Themes/Apply Field FX to Prefab")]
        public static void ApplyFieldFxToPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var serialized = new SerializedObject(root.GetComponent<BossMapThemeController>());
                ApplyFieldFx(serialized);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("[BossMapTheme] 테두리 띠·반짝이 연결 완료.");
        }

        // 테두리는 어두운 맵에서도 빛나 보이도록 조명을 받지 않는 셰이더를 쓴다. 에셋으로 두어 빌드에 셰이더가 포함되게 한다.
        public static Material BuildRimMaterial()
        {
            // 띠 텍스처는 길이 방향으로 반복되므로 Repeat, 픽셀이 번지지 않게 Point.
            var path = $"{FxRoot}/boss_field_rim.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Texture2D texture = null;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.filterMode = FilterMode.Point;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            return BuildUnlitMaterial(RimMaterialPath, texture);
        }

        private static Material BuildUnlitMaterial(string path, Texture2D texture)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null) { Debug.LogWarning("[BossMapTheme] Sprite-Unlit 셰이더가 없어 머티리얼을 만들지 못했습니다: " + path); return null; }
                material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(material, path);
            }
            if (texture != null && material.mainTexture != texture) { material.mainTexture = texture; EditorUtility.SetDirty(material); }
            return material;
        }

        // 필드 색 층은 바닥과 같은 2D 조명을 받아야 어두운 숲에서 혼자 떠 보이지 않는다.
        private static Material BuildLitMaterial(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Lit-Default");
            if (shader == null) { Debug.LogWarning("[BossMapTheme] Sprite-Lit 셰이더가 없어 머티리얼을 만들지 못했습니다: " + path); return null; }
            material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Sprite ImportFxSprite(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) { Debug.LogWarning("[BossMapTheme] 반짝이 프레임이 없습니다: " + path); return null; }
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static BossMapTheme BuildTheme(int index)
        {
            var key = Keys[index];
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var sprites = new Sprite[16];
            try
            {
                if (!ImageConversion.LoadImage(source, File.ReadAllBytes($"{ArtRoot}/{key}_EnvironmentAtlas_v1.png")))
                    throw new InvalidDataException(key + " 원본 시트를 읽지 못했습니다.");
                var folder = $"{ArtRoot}/Sprites/{key}";
                Directory.CreateDirectory(folder);
                for (var i = 0; i < 16; i++)
                {
                    var path = $"{folder}/{key.ToLowerInvariant()}_{Parts[i]}.png";
                    ExtractCell(source, i, Widths[i], path);
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 32f;
                    importer.filterMode = FilterMode.Point;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.mipmapEnabled = false;
                    importer.alphaIsTransparency = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.npotScale = TextureImporterNPOTScale.None;
                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = i < 4 || i >= 12 ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, 0f);
                    settings.spriteMeshType = SpriteMeshType.FullRect;
                    importer.SetTextureSettings(settings);
                    importer.SaveAndReimport();
                    sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                }
            }
            finally { Object.DestroyImmediate(source); }

            var themePath = $"{DataRoot}/{key}.asset";
            var theme = AssetDatabase.LoadAssetAtPath<BossMapTheme>(themePath);
            if (theme == null) { theme = ScriptableObject.CreateInstance<BossMapTheme>(); AssetDatabase.CreateAsset(theme, themePath); }
            theme.bossIndex = index;
            theme.displayName = Labels[index];
            theme.bossEnemy = AssetDatabase.LoadAssetAtPath<EnemyDefinition>("Assets/_Project/Data/Enemies/Enemy_Boss" + (index == 0 ? "Mid1" : index == 1 ? "Mid2" : "Final") + ".asset");
            ApplyThemeColors(theme, index);
            BossMapTheme.PropReplacement Rule(string id, int sprite) => new BossMapTheme.PropReplacement { sourceName = id, sprite = sprites[sprite] };
            theme.replacements = new[] {
                Rule("forest_tree", 4), Rule("tree_stump", 5), Rule("fallen_log", 5),
                Rule("forest_shrub", 6), Rule("flower_grass", 6), Rule("wooden_fence", 6),
                Rule("mossy_pillar", 7), Rule("mossy_rock", 10), Rule("orange_mushrooms", 11),
                Rule("lantern_post", index == 0 ? 8 : 11), Rule("ruined_arch_torch", index == 0 ? 9 : 8), Rule("stone_steps", 15) };
            theme.groundDetails = new[] { sprites[12], sprites[13], sprites[14], sprites[15], sprites[0], sprites[1], sprites[2], sprites[3] };
            if (index == 1) SoulShift.InspectorMap.Editor.InspectorMapInstaller.TryApplyTheme(theme);
            EditorUtility.SetDirty(theme);
            return theme;
        }

        // 고정 격자를 나눈 뒤 투명 여백을 제거하고 원본 숲의 픽셀 밀도에 맞춘다. 색이나 테마는 다시 그리지 않는다.
        private static void ExtractCell(Texture2D source, int index, int targetWidth, string output)
        {
            var left = Mathf.RoundToInt((index % 4) * source.width / 4f);
            var right = Mathf.RoundToInt(((index % 4) + 1) * source.width / 4f);
            var bottom = Mathf.RoundToInt((3 - index / 4) * source.height / 4f);
            var top = Mathf.RoundToInt((4 - index / 4) * source.height / 4f);
            var xMin = right; var yMin = top; var xMax = left; var yMax = bottom;
            for (var y = bottom; y < top; y++)
                for (var x = left; x < right; x++)
                {
                    if (source.GetPixel(x, y).a < 0.2f) continue;
                    xMin = Math.Min(xMin, x); xMax = Math.Max(xMax, x); yMin = Math.Min(yMin, y); yMax = Math.Max(yMax, y);
                }
            if (xMax < xMin || yMax < yMin) throw new InvalidDataException("빈 셀: " + index);
            var width = xMax - xMin + 1;
            var height = yMax - yMin + 1;
            var targetHeight = Mathf.Max(1, Mathf.RoundToInt(height * targetWidth / (float)width));
            var texture = new Texture2D(targetWidth, targetHeight, TextureFormat.RGBA32, false);
            try
            {
                var pixels = new Color32[targetWidth * targetHeight];
                for (var y = 0; y < targetHeight; y++)
                    for (var x = 0; x < targetWidth; x++)
                    {
                        var color = source.GetPixel(xMin + Mathf.Min(width - 1, (int)((x + 0.5f) * width / targetWidth)),
                            yMin + Mathf.Min(height - 1, (int)((y + 0.5f) * height / targetHeight)));
                        if (color.a < 0.2f) color = Color.clear;
                        pixels[y * targetWidth + x] = color;
                    }
                texture.SetPixels32(pixels);
                texture.Apply();
                File.WriteAllBytes(output, texture.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(texture); }
        }

        [MenuItem("Tools/SoulShift/Map/Boss Themes/Preview/Warden")]
        public static void PreviewWarden() => Preview(0);
        [MenuItem("Tools/SoulShift/Map/Boss Themes/Preview/Inspector")]
        public static void PreviewInspector() => Preview(1);
        [MenuItem("Tools/SoulShift/Map/Boss Themes/Preview/Hunter")]
        public static void PreviewHunter() => Preview(2);
        [MenuItem("Tools/SoulShift/Map/Boss Themes/Preview/Restore Forest")]
        public static void RestorePreview()
        {
            var controller = Object.FindFirstObjectByType<BossMapThemeController>();
            if (controller != null) controller.ResetMap();
        }

        private static void Preview(int index)
        {
            var controller = Object.FindFirstObjectByType<BossMapThemeController>();
            var map = Object.FindFirstObjectByType<MapBounds>();
            if (controller == null || map == null) { Debug.LogWarning("[BossMapTheme] 숲과 BossMapThemes Prefab을 먼저 배치하세요."); return; }
            controller.Initialize(map);
            controller.ShowTheme(index, map.WorldArea.center, true);
            SceneView.RepaintAll();
        }

        /// <summary>현재 Main을 읽어 프리뷰만 저장한다. 실행 전후 Scene 파일은 그대로 둔다.</summary>
        public static void CapturePreviews()
        {
            if (!Application.isBatchMode)
            {
                Debug.LogWarning("[BossMapTheme] 프리뷰 촬영은 별도 배치 실행에서만 지원합니다. 에디터에서는 Preview 메뉴를 사용하세요.");
                return;
            }
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            var map = Object.FindFirstObjectByType<MapBounds>();
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            var controller = instance.GetComponent<BossMapThemeController>();
            var camera = Camera.main;
            var previous = camera.targetTexture;
            var rt = RenderTexture.GetTemporary(1280, 720, 24);
            try
            {
                controller.Initialize(map);
                camera.transform.position = new Vector3(map.WorldArea.center.x, map.WorldArea.center.y, -10f);
                camera.targetTexture = rt;
                var canvasObjects = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
                foreach (var canvas in canvasObjects) canvas.enabled = false;
                Directory.CreateDirectory("reports/BossMapThemes");
                for (var index = -1; index < 3; index++)
                {
                    controller.ShowTheme(index, map.WorldArea.center, true);
                    camera.Render();
                    var active = RenderTexture.active;
                    RenderTexture.active = rt;
                    var texture = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    texture.Apply();
                    File.WriteAllBytes("reports/BossMapThemes/" + (index < 0 ? "Forest" : Keys[index]) + ".png", texture.EncodeToPNG());
                    Object.DestroyImmediate(texture);
                    RenderTexture.active = active;
                }
                controller.ResetMap();
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(instance);
                // 저장하지 않고 다시 열어 프리뷰 변경을 모두 버린다.
                EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);
            }
            Debug.Log("[BossMapTheme] 기존 조명으로 보스별 프리뷰 4장을 저장했습니다.");
        }
    }
}
