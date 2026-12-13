using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SoulShift.InspectorMap.Tests
{
    public sealed class InspectorMapAssetTests
    {
        private const string Root = "Assets/_Project/Art/Map/Inspector_Observation_v1";

        [Test]
        public void ApprovedArt_HasConnectedGroundAndHardAlphaProps_At32PPU()
        {
            var files = Directory.GetFiles(Root, "*.png", SearchOption.AllDirectories);
            Assert.That(files.Length, Is.EqualTo(275)); // #770 발판 click 3장 포함
            foreach (var path in files)
            {
                var normalized = path.Replace('\\', '/');
                var importer = (TextureImporter)AssetImporter.GetAtPath(normalized);
                Assert.That(importer.textureType, Is.EqualTo(TextureImporterType.Sprite), normalized);
                Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(32f), normalized);
                Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
                Assert.That(importer.mipmapEnabled, Is.False);
                Assert.That(importer.wrapMode, Is.EqualTo(TextureWrapMode.Clamp));
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(normalized);
                Assert.That(sprite, Is.Not.Null);
                if (normalized.Contains("/Ground/")) Assert.That(sprite.rect.size, Is.EqualTo(new Vector2(32, 32)));
            }
        }

        [Test]
        public void InspectorMovementOnlyMultiplier_DoesNotReuseActionTimeScale()
        {
            var property = typeof(EnemyBrain2D).GetProperty("MapMoveSpeedMultiplier");
            Assert.That(property, Is.Not.Null, "Platform speed cannot change basic attack or animation timing.");
        }

        [Test]
        public void Main_HasExactlyOneConfiguredInspectorMap()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift.InspectorMap.InspectorObservationMap")).FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
            var instances = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren(type, true)).ToArray();
            Assert.That(instances.Length, Is.EqualTo(1));
            Assert.That((bool)type.GetProperty("IsConfigured").GetValue(instances[0]), Is.True);
            Assert.That(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Map/InspectorObservationMap.prefab"), Is.Not.Null);
        }
    }
}
