#if UNITY_EDITOR
using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.HunterMapChange.Tests
{
    public sealed class HunterRuntimeArtTests
    {
        private static SerializedProperty HunterArt(string path, string type)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var component = prefab.GetComponent(Type.GetType(type + ", Assembly-CSharp", true));
            var property = new SerializedObject(component).FindProperty("hunterArt");
            Assert.That(property, Is.Not.Null, "Hunter mode needs its own serialized art reference.");
            Assert.That(property.objectReferenceValue, Is.Not.Null, "Hunter art must be connected in the Main prefab.");
            return property;
        }

        [Test]
        public void LavaPrefab_ConnectsHunterCatalog_WithoutReplacingWardenArt()
        {
            var hunter = HunterArt("Assets/_Project/Prefabs/Map/WardenLavaMap.prefab", "SoulShift.WardenLava.WardenLavaMap");
            Assert.That(AssetDatabase.GetAssetPath(hunter.objectReferenceValue), Does.Contain("Hunter_Final_Lava_v1/HunterLavaArt.asset"));
            var original = hunter.serializedObject.FindProperty("art").objectReferenceValue;
            Assert.That(AssetDatabase.GetAssetPath(original), Does.EndWith("/WardenLavaArt.asset"));
        }

        [Test]
        public void PlatformPrefab_ConnectsHunterSprites_WithoutReplacingInspectorArt()
        {
            var hunter = HunterArt("Assets/_Project/Prefabs/Map/InspectorObservationMap.prefab", "SoulShift.InspectorMap.InspectorObservationMap");
            var data = new SerializedObject(hunter.objectReferenceValue);
            foreach (var name in new[] { "ground", "treeA", "plateDormant" })
            {
                var property = data.FindProperty(name);
                var asset = property.isArray ? property.GetArrayElementAtIndex(0).objectReferenceValue : property.objectReferenceValue;
                Assert.That(AssetDatabase.GetAssetPath(asset), Does.Contain("Hunter_Final_Platform_v1/"));
            }
            Assert.That(AssetDatabase.GetAssetPath(hunter.serializedObject.FindProperty("art").objectReferenceValue), Does.EndWith("/InspectorObservationArt.asset"));
        }

        [Test]
        public void HunterLava_UsesTheSameCellularGeneratorAsWarden()
        {
            var type = Type.GetType("SoulShift.WardenLava.LavaRiftLayout, SoulShift.WardenLava.Rules", true);
            var generate = type.GetMethod("GenerateCellular");
            Assert.That(generate, Is.Not.Null, "Visual and damage masks must share the cellular generator in both lava maps.");
            var settings = Activator.CreateInstance(Type.GetType("SoulShift.WardenLava.LavaCellularSettings, SoulShift.WardenLava.Rules", true));
            var hunter = generate.Invoke(null, new object[] { 40, 28, 548, null, settings });
            Assert.That((bool)type.GetProperty("IsCoverageWithinTolerance").GetValue(hunter), Is.True);
            Assert.That((double)type.GetProperty("MoltenCoverage").GetValue(hunter), Is.EqualTo(.5).Within(.15));
        }
    }
}
#endif
