using System;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace SoulShift.Mobs.EditorTools
{
    // Batch entry point. Only creates elite-owned art assets; never edits scenes or prefabs.
    public static class EliteFxAssets
    {
        public const string FxFolder = "Assets/_Project/Art/Effects/Elite/Resources/EliteFx/";
        public const string BagFolder = "Assets/_Project/Art/Items/EliteCoinBag/";

        public static void Build()
        {
            AssetDatabase.Refresh();
            Slice(FxFolder + "EliteVanish.png", 128, 8);
            Slice(BagFolder + "EliteCoinBag.png", 32, 4);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(FxFolder + "EliteOutline.shader");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Elite outline shader failed");
            var path = FxFolder + "EliteOutline.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                material.SetColor("_OutlineColor", new Color(1f, 0.08f, 0.12f, 1f));
                material.SetFloat("_OutlinePixels", 1f);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetFloat("_OutlinePixels", 1f);
            EditorUtility.SetDirty(material);
            var frames = AssetDatabase.LoadAllAssetsAtPath(BagFolder + "EliteCoinBag.png").OfType<Sprite>().OrderBy(s => s.name).ToArray();
            path = BagFolder + "EliteCoinBag_Sparkle.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            clip.frameRate = 4;
            var keys = new ObjectReferenceKeyframe[4];
            for (var i = 0; i < keys.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / 4f, value = frames[i % 4] };
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
            Debug.Log("[EliteFx] PASS: shader/material, 8 vanish frames, 4 coin-bag frames + loop clip; Point/32PPU/uncompressed.");
        }

        private static void Slice(string path, int size, int count)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 32;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            var textureSettings = new TextureImporterSettings();
            importer.ReadTextureSettings(textureSettings);
            textureSettings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(textureSettings);
            importer.SaveAndReimport();
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (provider == null) throw new InvalidOperationException("No sprite data provider: " + path);
            provider.InitSpriteEditorDataProvider();
            if (!provider.HasDataProvider(typeof(ISpriteNameFileIdDataProvider))) throw new InvalidOperationException("No name/ID provider: " + path);
            var old = provider.GetSpriteRects();
            var rects = Enumerable.Range(0, count).Select(i => new SpriteRect
            {
                name = System.IO.Path.GetFileNameWithoutExtension(path) + "_" + i.ToString("00"),
                rect = new Rect(i * size, 0, size, size),
                alignment = SpriteAlignment.Center, pivot = new Vector2(0.5f, 0.5f),
                spriteID = i < old.Length ? old[i].spriteID : GUID.Generate()
            }).ToArray();
            provider.SetSpriteRects(rects);
            provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
            if (AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Count() != count) throw new InvalidOperationException("Wrong frame count: " + path);
        }
    }
}
