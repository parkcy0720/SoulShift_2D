using System;
using System.IO;
using SoulShift.Player;
using UnityEditor;
using UnityEngine;

namespace SoulShift.EditorTools
{
    public static class PlayerIdentityVisualSetup
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string MaterialPath = "Assets/_Project/Scripts/Player/PlayerOutline.mat";
        private const string SoulPath = "Assets/_Project/Art/Characters/PlayerIdentity/SoulHead_Round_v2.png";

        [MenuItem("Tools/SoulShift/Art/Apply Player Identity Visual")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Scripts/Player/PlayerSilhouette.shader");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Player silhouette shader is missing or invalid.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            var importer = AssetImporter.GetAtPath(SoulPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Soul head image is missing.");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 32;
            importer.maxTextureSize = 64;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.isReadable = true;
            importer.SaveAndReimport();
            // 임포트 해상도 제한만으로는 Sprite의 월드 크기가 줄지 않으므로 파일 자체를 64px로 저장한다.
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(SoulPath);
            if (icon == null || icon.width != 64) throw new InvalidOperationException("Soul head texture resize failed.");
            File.WriteAllBytes(SoulPath, icon.EncodeToPNG());
            AssetDatabase.ImportAsset(SoulPath, ImportAssetOptions.ForceUpdate);
            importer = (TextureImporter)AssetImporter.GetAtPath(SoulPath);
            importer.isReadable = false;
            importer.SaveAndReimport();
            var frames = new[] { AssetDatabase.LoadAssetAtPath<Sprite>(SoulPath) };
            if (frames[0] == null) throw new InvalidOperationException("Soul head sprite import failed.");
            const string markerMaterialPath = "Assets/_Project/Scripts/Player/PlayerSoulMarker.mat";
            var markerShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Scripts/Player/PlayerSoulMarker.shader");
            if (markerShader == null || ShaderUtil.ShaderHasError(markerShader)) throw new InvalidOperationException("Soul marker shader is missing or invalid.");
            var markerMaterial = AssetDatabase.LoadAssetAtPath<Material>(markerMaterialPath);
            if (markerMaterial == null)
            {
                markerMaterial = new Material(markerShader);
                AssetDatabase.CreateAsset(markerMaterial, markerMaterialPath);
            }
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var visual = root.GetComponent<PlayerIdentityVisual>();
                if (visual == null) visual = root.AddComponent<PlayerIdentityVisual>();
                var so = new SerializedObject(visual);
                so.FindProperty("outlineMaterial").objectReferenceValue = material;
                so.FindProperty("soulMarkerMaterial").objectReferenceValue = markerMaterial;
                so.FindProperty("soulScale").floatValue = 0.4f;
                var array = so.FindProperty("soulFrames");
                array.arraySize = frames.Length;
                for (int i = 0; i < frames.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Player identity applied: cyan silhouette outline + dedicated round soul head sprite. Shared Scenes and enemy prefabs unchanged.");
        }
    }
}
