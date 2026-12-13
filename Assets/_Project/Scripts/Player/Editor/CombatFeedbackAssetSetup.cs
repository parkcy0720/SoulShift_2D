using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>공격 예고·상태이상 아트의 임포트와 전용 재생 프리팹 생성. 전투 코드는 수정하지 않는다.</summary>
    public static class CombatFeedbackAssetSetup
    {
        public const string Root = "Assets/_Project/Art/CombatFeedback/v1";
        public static readonly string[] Names =
        {
            "Telegraph_Area", "Telegraph_Impact", "Telegraph_Charge",
            "Status_Stun", "Status_Slow", "Status_Knockback", "Status_Snowflake"
        };

        [Serializable] private sealed class SpriteInfo
        {
            public string id;
            public int width;
            public int height;
            public int pixelsPerUnit = 32;
            public Rect visiblePixelBounds;
            public float visibleRadiusUnits;
            public string forward;
            public bool loop;
            public float animationSeconds;
        }
        [Serializable] private sealed class Manifest { public SpriteInfo[] sprites; }

        [MenuItem("Tools/SoulShift/Art/Build Combat Feedback Assets")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            foreach (string folder in new[] { "Materials", "Animations", "Prefabs" }) Directory.CreateDirectory(Root + "/" + folder);
            AssetDatabase.Refresh();
            string materialPath = Root + "/Materials/CombatFeedback_Unlit.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null) throw new InvalidOperationException("URP 2D unlit shader missing.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            var infos = new SpriteInfo[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                string id = Names[i];
                bool warning = id.StartsWith("Telegraph_");
                bool knockback = id == "Status_Knockback";
                bool snowflake = id == "Status_Snowflake";
                int size = warning ? 128 : snowflake ? 32 : 64;
                string path = Root + "/Sprites/" + id + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new FileNotFoundException(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 32;
                importer.maxTextureSize = size;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.isReadable = true;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                importer.SaveAndReimport();
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (texture.width != size || texture.height != size) throw new InvalidOperationException(id + ": wrong image dimensions");
                var pixels = texture.GetPixels32();
                int transparent = pixels.Count(p => p.a < 8);
                if (transparent < pixels.Length / 4) throw new InvalidOperationException(id + ": transparent background missing");
                if (id == "Telegraph_Area" && pixels[(size / 2) * size + size / 2].a > 8)
                    throw new InvalidOperationException("Area warning center must remain transparent.");
                int minX = size, minY = size, maxX = -1, maxY = -1;
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    if (pixels[y * size + x].a < 128) continue;
                    minX = Math.Min(minX, x); minY = Math.Min(minY, y);
                    maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y);
                }
                if (maxX < minX) throw new InvalidOperationException(id + ": empty image");
                float duration = knockback ? 0.24f : warning ? 0.8f : snowflake ? 2.4f : 1.2f;
                infos[i] = new SpriteInfo
                {
                    id = id, width = size, height = size,
                    visiblePixelBounds = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1),
                    visibleRadiusUnits = Mathf.Max(Mathf.Max(size * 0.5f - minX, maxX + 1 - size * 0.5f),
                        Mathf.Max(size * 0.5f - minY, maxY + 1 - size * 0.5f)) / 32f,
                    forward = id == "Telegraph_Charge" ? "+Y" : knockback ? "+X" : "none",
                    loop = !knockback, animationSeconds = duration
                };
                // GPU 임포트 제한과 별도로 실제 PNG도 게임용 픽셀 크기로 정규화한다.
                File.WriteAllBytes(path, texture.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.isReadable = false;
                importer.SaveAndReimport();
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null || Mathf.Abs(sprite.pixelsPerUnit - 32) > 0.01f || sprite.bounds.size.x > size / 32f + 0.01f)
                    throw new InvalidOperationException(id + ": Sprite size / PPU mismatch");
                BuildPrefab(id, sprite, material, warning, knockback, duration);
            }
            File.WriteAllText(Root + "/sprite-manifest.json", JsonUtility.ToJson(new Manifest { sprites = infos }, true));
            AssetDatabase.Refresh();
            AssetDatabase.SaveAssets();
            Debug.Log("COMBAT_FEEDBACK_ASSETS_PASS: 7 transparent sprites, 7 animation clips/controllers/prefabs, 32 PPU, Point, alpha and bounds verified. Existing combat/AI/scenes unchanged.");
        }

        private static void BuildPrefab(string id, Sprite sprite, Material material, bool warning, bool knockback, float duration)
        {
            string clipPath = Root + "/Animations/" + id + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, clipPath); }
            clip.ClearCurves();
            clip.frameRate = 12;
            var alpha = knockback ? AnimationCurve.Linear(0, 1, duration, 0) :
                new AnimationCurve(new Keyframe(0, warning ? 0.35f : 0.8f), new Keyframe(duration * 0.5f, warning ? 0.8f : 1), new Keyframe(duration, warning ? 0.35f : 0.8f));
            clip.SetCurve("", typeof(SpriteRenderer), "m_Color.a", alpha);
            if (id == "Status_Stun") clip.SetCurve("", typeof(Transform), "m_LocalPosition.y",
                new AnimationCurve(new Keyframe(0, 0), new Keyframe(duration * 0.5f, 0.06f), new Keyframe(duration, 0)));
            if (knockback) clip.SetCurve("", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Linear(0, 0, duration, 0.25f));
            if (id == "Status_Snowflake")
            {
                // 천천히 위아래로 떠다니며 살짝 흔들린다(#430). 한 주기 2.4초.
                clip.SetCurve("", typeof(Transform), "m_LocalPosition.y",
                    new AnimationCurve(new Keyframe(0, 0), new Keyframe(duration * 0.5f, 0.12f), new Keyframe(duration, 0)));
                clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.z",
                    new AnimationCurve(new Keyframe(0, -10f), new Keyframe(duration * 0.5f, 10f), new Keyframe(duration, -10f)));
            }
            var clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
            clipSettings.loopTime = !knockback;
            AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
            EditorUtility.SetDirty(clip);
            string controllerPath = Root + "/Animations/" + id + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            var machine = controller.layers[0].stateMachine;
            var state = machine.states.FirstOrDefault(s => s.state.name == "Play").state;
            if (state == null) state = machine.AddState("Play");
            state.motion = clip;
            machine.defaultState = state;
            EditorUtility.SetDirty(controller);
            var root = new GameObject(id);
            try
            {
                var child = new GameObject("Visual");
                child.transform.SetParent(root.transform, false);
                var renderer = child.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sharedMaterial = material;
                renderer.sortingOrder = warning ? -20 : -10;
                var animator = child.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.SaveAsPrefabAsset(root, Root + "/Prefabs/" + id + ".prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
