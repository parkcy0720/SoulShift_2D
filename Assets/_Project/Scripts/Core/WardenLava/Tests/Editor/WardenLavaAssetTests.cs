#if UNITY_EDITOR
using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.WardenLava.Tests
{
    public sealed class WardenLavaAssetTests
    {
        [Test]
        public void OrganicMaterials_AndBakedAtlas_KeepColdBanksOutsideDamageMask()
        {
            var art = AssetDatabase.LoadMainAssetAtPath("Assets/_Project/ScriptableObjects/Map/WardenLavaArt.asset");
            var serialized = new SerializedObject(art);
            var molten = (Texture2D)serialized.FindProperty("moltenMaterial").objectReferenceValue;
            var basalt = (Texture2D)serialized.FindProperty("basaltMaterial").objectReferenceValue;
            foreach (var texture in new[] { molten, basalt })
            {
                Assert.That(texture, Is.Not.Null); Assert.That(texture.isReadable, Is.True);
                Assert.That(texture.filterMode, Is.EqualTo(FilterMode.Point));
            }
            var layoutType = Type.GetType("SoulShift.WardenLava.LavaRiftLayout, SoulShift.WardenLava.Rules", true);
            var layout = layoutType.GetMethod("Generate").Invoke(null, new object[] { 50, 34, 548, null });
            var raster = Type.GetType("SoulShift.WardenLava.LavaRiftRasterizer, Assembly-CSharp", true);
            var atlas = (Texture2D)raster.GetMethod("Bake").Invoke(null, new[] { layout, molten, basalt });
            try
            {
                Assert.That(atlas.width, Is.EqualTo(1600)); Assert.That(atlas.height, Is.EqualTo(1088));
                var field = layoutType.GetMethod("SignedDistance");
                for (var y = 3; y < atlas.height; y += 19) for (var x = 2; x < atlas.width; x += 23)
                {
                    var d = (double)field.Invoke(layout, new object[] { (x + .5) / 32, (y + .5) / 32 });
                    var color = atlas.GetPixel(x, y);
                    if (d >= 0) Assert.That(color.a, Is.EqualTo(1), "Every damaging pixel must be painted molten.");
                    if (d < -.55) Assert.That(color.a, Is.Zero, "No arbitrary rectangular backing around fissures.");
                }
            }
            finally { Object.DestroyImmediate(atlas); }
        }
        private const string Root = "Assets/_Project/Art/Map/Warden_AshfallChainwood_v1/Sprites";

        [Test]
        public void ImportedArt_Is173PointFilteredUncompressedSpritesAt32Ppu()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { Root });
            Assert.That(guids.Length, Is.EqualTo(173));
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), path);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(32), path);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point), path);
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), path);
                Assert.That(importer.mipmapEnabled, Is.False, path);
            }
        }

        [Test]
        public void RuntimeShoreGeometry_MatchesActualPngAlphaForAll47Tiles()
        {
            var geometry = Type.GetType("SoulShift.WardenLava.LavaTileGeometry, SoulShift.WardenLava.Rules", true);
            var distance = geometry.GetMethod("ShoreDistance");
            foreach (var path in Directory.GetFiles(Root + "/Lava47", "*.png"))
            {
                var name = Path.GetFileNameWithoutExtension(path); var mask = Convert.ToInt32(name.Substring(name.Length - 2), 16);
                var texture = new Texture2D(2, 2);
                try
                {
                    Assert.That(texture.LoadImage(File.ReadAllBytes(path)), Is.True);
                    var pixels = texture.GetPixels32();
                    for (var worldY = 0; worldY < 32; worldY++) for (var x = 0; x < 32; x++)
                    {
                        var expected = (double)distance.Invoke(null, new object[] { mask, x, 31 - worldY }) >= 0;
                        if ((pixels[worldY * 32 + x].a > 0) != expected)
                            Assert.Fail("PNG shore alpha differs from runtime: mask=" + mask.ToString("X2") + ", pixel=" + x + "," + worldY);
                    }
                }
                finally { Object.DestroyImmediate(texture); }
            }
        }

        [Test]
        public void StandaloneMapPrefab_IsConfigured_AndAddsNoColliders()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Map/WardenLavaMap.prefab");
            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.GetComponentsInChildren<Collider2D>(true), Is.Empty, "Runtime arena walls must not affect exploration.");
            var type = Type.GetType("SoulShift.WardenLava.WardenLavaMap, Assembly-CSharp", true);
            var runtime = prefab.GetComponent(type);
            Assert.That(runtime, Is.Not.Null);
            var serialized = new SerializedObject(runtime);
            Assert.That(serialized.FindProperty("art").objectReferenceValue, Is.Not.Null);
        }
    }
}
#endif
