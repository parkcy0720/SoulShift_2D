using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    /// <summary>원본 잡몹을 보존하며 맵별 시트·걷기 클립·오버라이드 컨트롤러만 생성한다.</summary>
    public static class MapMobArtBuilder
    {
        private const string SourceRoot = "Assets/_Project/Art/Characters/Generated/MobShadowA_v1";
        private const string TargetRoot = "Assets/_Project/Art/Characters/Generated/MobMapVariants_v1";
        private static readonly string[] Variants = { "lava", "platform", "graveyard", "ruins" };
        private static readonly string[] Directions = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };

        // batch 검증은 사용자가 지정한 복사본에서만 실행한다.
        public static void BatchBuild()
        {
            var project = Path.GetFileName(Path.GetDirectoryName(Application.dataPath));
            if (!string.Equals(project, "SoulShift_check", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("BatchBuild must run in SoulShift_check.");
            var args = Environment.GetCommandLineArgs();
            var inputFlag = Array.IndexOf(args, "-mobArtInput");
            if (inputFlag < 0 || inputFlag + 1 >= args.Length)
                throw new ArgumentException("Missing -mobArtInput.");
            Build(args[inputFlag + 1]);
        }

        private static void Build(string inputDirectory)
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Exit Play mode first.");
            var sourceSheet = SourceRoot + "/mob_shadow_a_walk_8dir.png";
            var sourceController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                SourceRoot + "/MobShadowA.controller");
            if (sourceController == null) throw new FileNotFoundException(SourceRoot);
            var sourceGuid = AssetDatabase.AssetPathToGUID(sourceSheet);
            foreach (var variant in Variants)
            {
                var folder = TargetRoot + "/" + variant;
                Directory.CreateDirectory(folder + "/Animations");
                AssetDatabase.Refresh();
                var sheet = folder + "/mob_" + variant + "_walk_8dir.png";
                if (!File.Exists(sheet) && !AssetDatabase.CopyAsset(sourceSheet, sheet))
                    throw new IOException("Cannot copy sprite metadata: " + sheet);
                // Unity의 CopyAsset으로 신규 GUID·원본 분할 설정을 만든 뒤 이미지 바이트만 교체한다.
                File.Copy(Path.Combine(inputDirectory, Path.GetFileName(sheet)), sheet, true);
                AssetDatabase.ImportAsset(sheet, ImportAssetOptions.ForceSynchronousImport |
                    ImportAssetOptions.ForceUpdate);
                var importer = (TextureImporter)AssetImporter.GetAtPath(sheet);
                importer.filterMode = FilterMode.Point;
                importer.spritePixelsPerUnit = 32;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(sheet);
                var sprites = AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>()
                    .ToDictionary(sprite => sprite.name);
                if (texture.width != 256 || texture.height != 512 || sprites.Count != 32)
                    throw new InvalidOperationException("Invalid sheet layout: " + sheet);
                if (AssetDatabase.AssetPathToGUID(sheet) == sourceGuid)
                    throw new InvalidOperationException("Source GUID reused.");
                foreach (var sprite in sprites.Values)
                    if (sprite.rect.width != 64 || sprite.rect.height != 64)
                        throw new InvalidOperationException("Invalid cell: " + sprite.name);

                var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                foreach (var direction in Directions)
                {
                    var original = AssetDatabase.LoadAssetAtPath<AnimationClip>(
                        SourceRoot + "/Animations/MobShadowA_Walk_" + direction + ".anim");
                    if (original == null) throw new FileNotFoundException(direction);
                    var clipPath = folder + "/Animations/Mob_" + variant + "_Walk_" + direction + ".anim";
                    if (!File.Exists(clipPath) &&
                        !AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original), clipPath))
                        throw new IOException(clipPath);
                    var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    clip.name = "Mob_" + variant + "_Walk_" + direction;
                    clip.frameRate = 8;
                    foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(original))
                    {
                        var frames = AnimationUtility.GetObjectReferenceCurve(original, binding);
                        foreach (var frame in frames)
                            if (!(frame.value is Sprite) || !sprites.ContainsKey(frame.value.name))
                                throw new InvalidOperationException("Missing frame sprite: " + clipPath);
                        for (var i = 0; i < frames.Length; i++)
                            frames[i].value = sprites[frames[i].value.name];
                        AnimationUtility.SetObjectReferenceCurve(clip, binding, frames);
                    }
                    if (!clip.isLooping || Math.Abs(clip.length - 0.5f) > 0.001f)
                        throw new InvalidOperationException("Invalid walk timing: " + clipPath);
                    EditorUtility.SetDirty(clip);
                    overrides.Add(new KeyValuePair<AnimationClip, AnimationClip>(original, clip));
                }

                var controllerPath = folder + "/Mob_" + variant + ".overrideController";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(controllerPath);
                if (controller == null)
                {
                    controller = new AnimatorOverrideController(sourceController);
                    AssetDatabase.CreateAsset(controller, controllerPath);
                }
                controller.runtimeAnimatorController = sourceController;
                controller.ApplyOverrides(overrides);
                if (controller.overridesCount != 8)
                    throw new InvalidOperationException("Expected eight direction overrides.");
                EditorUtility.SetDirty(controller);
                Debug.Log("MAP_MOB_ART_PASS " + variant + ": 256x512, 32 sprites, 64px, 32PPU, Point, eight looping 8FPS clips.");
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
    }
}
