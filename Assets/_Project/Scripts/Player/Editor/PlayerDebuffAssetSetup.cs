#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.Player.Editor
{
    /// <summary>새 v2 파일만 구성하고 Player 소유 표시기 참조만 연결한다. v1과 Scene은 수정하지 않는다.</summary>
    public static class PlayerDebuffAssetSetup
    {
        private const string Root = "Assets/_Project/Art/CombatFeedback/v2";
        private const string PlayerPath = "Assets/_Project/Prefabs/Player/Player.prefab";

        [MenuItem("Tools/SoulShift/Player/Build Grave Slow Indicator")]
        public static void BuildGraveSlow() => Build("GraveSlow", "graveSlowPrefab");

        [MenuItem("Tools/SoulShift/Player/Build Input Reversal Indicator")]
        public static void BuildInputReversal() => Build("InputReversal", "reversalPrefab");

        [MenuItem("Tools/SoulShift/Player/Build Lava Burn Indicator")]
        public static void BuildLavaBurn() => Build("LavaBurn", "lavaPrefab");

        [MenuItem("Tools/SoulShift/Player/Rebuild All Debuff Indicators")]
        public static void RebuildAll()
        {
            BuildFootAnchors();
            BuildGraveSlow();
            BuildInputReversal();
            BuildLavaBurn();
            ConfigureLavaTint();
        }

        private static void ConfigureLavaTint()
        {
            var player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var tint = player.GetComponent<PlayerLavaDamageTint>();
                if (tint == null) tint = player.AddComponent<PlayerLavaDamageTint>();
                var so = new SerializedObject(tint);
                so.FindProperty("tintMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/_Project/Scripts/Player/Resources/CombatImpact/ImpactSilhouette.mat");
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            AssetDatabase.SaveAssets();
            Debug.Log("LAVA_TINT_READY: foot flames retained + character red filter on actual lava damage.");
        }

        private static void BuildFootAnchors()
        {
            AssetDatabase.Refresh();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            var forms = new SerializedObject(prefab.GetComponent<PlayerSpriteAnimator>()).FindProperty("forms");
            var sprites = new HashSet<Sprite>();
            var groups = new List<HashSet<Sprite>>();
            for (int i = 0; i < forms.arraySize; i++)
            {
                var controller = forms.GetArrayElementAtIndex(i).FindPropertyRelative("controller").objectReferenceValue as RuntimeAnimatorController;
                if (controller == null) continue;
                var group = new HashSet<Sprite>();
                foreach (var clip in controller.animationClips)
                    foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                        if (binding.type == typeof(SpriteRenderer) && binding.propertyName == "m_Sprite")
                            foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                                if (key.value is Sprite sprite) { sprites.Add(sprite); group.Add(sprite); }
                groups.Add(group);
            }
            var textures = new Dictionary<string, Texture2D>();
            var sourcePixels = new Dictionary<string, Color32[]>();
            var entries = new List<PlayerSpriteFootAnchors.Entry>();
            try
            {
                foreach (var sprite in sprites.OrderBy(AssetDatabase.GetAssetPath).ThenBy(s => s.name))
                {
                    string path = AssetDatabase.GetAssetPath(sprite);
                    if (!textures.TryGetValue(path, out var texture))
                    {
                        texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (!texture.LoadImage(File.ReadAllBytes(path))) throw new InvalidOperationException(path);
                        textures.Add(path, texture);
                        sourcePixels.Add(path, texture.GetPixels32());
                    }
                    var rect = sprite.rect;
                    var pixels = sourcePixels[path];
                    bool found = false;
                    for (int y = 0; y < (int)rect.height && !found; y++)
                    {
                        int minX = int.MaxValue, maxX = int.MinValue;
                        for (int x = 0; x < (int)rect.width; x++)
                            if (pixels[((int)rect.y + y) * texture.width + (int)rect.x + x].a >= 128)
                            { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); }
                        if (minX == int.MaxValue) continue;
                        entries.Add(new PlayerSpriteFootAnchors.Entry
                        {
                            sprite = sprite,
                            localPoint = (new Vector2((minX + maxX + 1) * .5f, y + .5f) - sprite.pivot) / sprite.pixelsPerUnit
                        });
                        found = true;
                    }
                    if (!found) throw new InvalidOperationException("Empty player frame: " + sprite.name);
                }
            }
            finally { foreach (var texture in textures.Values) UnityEngine.Object.DestroyImmediate(texture); }
            // 한 프레임의 최하단 발끝을 따라가면 좌우 발이 바뀔 때 불꽃이 튄다.
            // 같은 육체/스킨의 모든 방향·프레임은 가운데 X=0과 발 높이 중앙값을 공유한다.
            var raw = entries.ToDictionary(e => e.sprite, e => e.localPoint);
            var stable = new Dictionary<Sprite, Vector2>();
            foreach (var group in groups)
            {
                var heights = group.Select(s => raw[s].y).OrderBy(y => y).ToArray();
                if (heights.Length == 0) continue;
                int middle = heights.Length / 2;
                float ground = heights.Length % 2 == 0 ? (heights[middle - 1] + heights[middle]) * .5f : heights[middle];
                foreach (var sprite in group) stable[sprite] = new Vector2(0f, ground);
            }
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                entry.stablePoint = stable[entry.sprite];
                entries[i] = entry;
            }
            string assetPath = Root + "/Status_PlayerFootAnchors.asset";
            var data = AssetDatabase.LoadAssetAtPath<PlayerSpriteFootAnchors>(assetPath);
            if (data == null) { data = ScriptableObject.CreateInstance<PlayerSpriteFootAnchors>(); AssetDatabase.CreateAsset(data, assetPath); }
            data.SetEntriesForEditor(entries.ToArray());
            EditorUtility.SetDirty(data);
            var player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var so = new SerializedObject(player.GetComponent<PlayerStatusIndicator>());
                so.FindProperty("footAnchors").objectReferenceValue = data;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            AssetDatabase.SaveAssets();
            Debug.Log("DEBUFF_FEET_READY: " + entries.Count + " source frames, " + groups.Count + " stable body anchors; no animation-foot jitter.");
        }

        private static void Build(string kind, string field)
        {
            AssetDatabase.Refresh();
            var sprites = new Sprite[4];
            for (int i = 0; i < sprites.Length; i++)
            {
                string path = $"{Root}/Sprites/Status_{kind}_{i}.png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (importer == null) throw new InvalidOperationException("Missing generated sprite: " + path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 32;
                var textureSettings = new TextureImporterSettings();
                importer.ReadTextureSettings(textureSettings);
                textureSettings.spriteAlignment = (int)SpriteAlignment.Custom;
                textureSettings.spritePivot = new Vector2(0.5f, kind == "LavaBurn" ? 0.43f : 0.5f);
                importer.SetTextureSettings(textureSettings);
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
                sprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprites[i] == null) throw new InvalidOperationException("Sprite import failed: " + path);
            }
            const float fps = 8f;
            string clipPath = $"{Root}/Animations/Status_{kind}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, clipPath); }
            clip.frameRate = fps;
            var keys = Enumerable.Range(0, 5).Select(i => new ObjectReferenceKeyframe
            {
                time = i / fps, value = sprites[i % sprites.Length]
            }).ToArray();
            AnimationUtility.SetObjectReferenceCurve(clip, new EditorCurveBinding
            {
                path = "", type = typeof(SpriteRenderer), propertyName = "m_Sprite"
            }, keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);

            string controllerPath = $"{Root}/Animations/Status_{kind}.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var state = controller.layers[0].stateMachine.AddState("Loop");
                state.motion = clip;
                controller.layers[0].stateMachine.defaultState = state;
            }
            var go = new GameObject("Status_" + kind);
            try
            {
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = sprites[0];
                var original = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/CombatFeedback/v1/Prefabs/Status_Slow.prefab");
                renderer.sharedMaterial = original.GetComponentInChildren<SpriteRenderer>(true).sharedMaterial;
                go.AddComponent<Animator>().runtimeAnimatorController = controller;
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Root}/Prefabs/Status_{kind}.prefab");
                var player = PrefabUtility.LoadPrefabContents(PlayerPath);
                try
                {
                    var indicator = player.GetComponent<PlayerStatusIndicator>();
                    if (indicator == null) throw new InvalidOperationException("PlayerStatusIndicator missing");
                    var serialized = new SerializedObject(indicator);
                    serialized.FindProperty(field).objectReferenceValue = prefab;
                    if (kind == "GraveSlow")
                    {
                        serialized.FindProperty("graveSlowOffset").vector2Value = Vector2.zero;
                        serialized.FindProperty("graveSlowScale").floatValue = 1.05f;
                    }
                    if (kind == "InputReversal") serialized.FindProperty("reversalScale").floatValue = 0.55f;
                    if (kind == "LavaBurn")
                    {
                        serialized.FindProperty("lavaOffset").vector2Value = Vector2.zero;
                        serialized.FindProperty("lavaScale").floatValue = 1.05f;
                    }
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(player, PlayerPath);
                }
                finally { PrefabUtility.UnloadPrefabContents(player); }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            AssetDatabase.SaveAssets();
            Debug.Log($"DEBUFF_ASSET_READY: {kind}: 4 x 64px, 32PPU, Point, 8fps / 0.5s loop; Player linked.");
        }
    }
}
#endif
