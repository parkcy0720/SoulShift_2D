using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class AllSkillCatalogTests
    {
        private const string Root = "Assets/_Project/Scripts/Skills/Automatic/Characters/";

        [Test]
        public void CombinedCatalogMatchesFourProductionBodiesAndTwelvePrefabDefinitions()
        {
            var all = AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(Root + "BodySkillCandidates_All.asset");
            Assert.That(all, Is.Not.Null);
            Assert.That(all.IsValid, Is.True);
            Assert.That(new SerializedObject(all).FindProperty("bodies").arraySize, Is.EqualTo(4));
            var ids = new HashSet<string>();
            var characters = new[] { "Knight", "Mage", "Assassin", "Golem" };
            var bodyNames = new[] { "Warrior", "Mage", "Assassin", "Golem" };
            for (var i = 0; i < characters.Length; i++)
            {
                var character = characters[i];
                var body = AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_" + bodyNames[i] + ".asset");
                Assert.That(body, Is.Not.Null);
                var bodyId = new SerializedObject(body).FindProperty("id").stringValue;
                Assert.That(all.GetCandidates(bodyId, out var candidates), Is.EqualTo(SkillCandidateLookupResult.Success));
                Assert.That(candidates.Count, Is.EqualTo(3), bodyId);
                var single = AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(Root + character + "/BodySkillCandidates_" + character + ".asset");
                Assert.That(single.GetCandidates(bodyId, out var original), Is.EqualTo(SkillCandidateLookupResult.Success));
                CollectionAssert.AreEqual(original, candidates, bodyId);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + character + "/" + character + "AutomaticSkills.prefab");
                var skills = prefab.GetComponents<AutoSkillBehaviour>();
                Assert.That(skills.Length, Is.EqualTo(3));
                for (var j = 0; j < candidates.Count; j++)
                {
                    Assert.That(ids.Add(candidates[j].Id), Is.True, candidates[j].Id);
                    Assert.That(candidates[j].IsValid, Is.True, candidates[j].Id);
                    Assert.That(new SerializedObject(skills[j]).FindProperty("definition").objectReferenceValue, Is.SameAs(candidates[j]));
                    for (var level = 1; level <= SkillDefinition.MaxLevel; level++)
                        Assert.That(candidates[j].TryGetLevelData(level, out _), Is.True, candidates[j].Id + " Lv" + level);
                }
            }
            Assert.That(ids.Count, Is.EqualTo(12));
        }
    }
}
