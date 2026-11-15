using NUnit.Framework;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class KnightCompositionTests
    {
        [Test] public void CatalogAndPrefabContainThreeDistinctConfirmedDefinitions()
        {
            const string path="Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/";
            var catalog=AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(path+"BodySkillCandidates_Knight.asset");
            Assert.That(catalog,Is.Not.Null);Assert.That(catalog.IsValid,Is.True);
            Assert.That(catalog.GetCandidates("knight",out var candidates),Is.EqualTo(SkillCandidateLookupResult.Success));
            Assert.That(candidates.Count,Is.EqualTo(5)); // #292 불굴의 의지·#293 전장의 포효는 PlayerAutomaticSkills/PlayerOnlySkills
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path+"KnightAutomaticSkills.prefab");
            Assert.That(prefab,Is.Not.Null);var skills=prefab.GetComponents<AutoSkillBehaviour>();Assert.That(skills.Length,Is.EqualTo(3));
            for(var i=0;i<skills.Length;i++)
            {
                var so=new SerializedObject(skills[i]);
                Assert.That(so.FindProperty("definition").objectReferenceValue,Is.EqualTo(candidates[i]));
                Assert.That(so.FindProperty("targetLayers").intValue,Is.Zero);
                Assert.That(so.FindProperty("source").objectReferenceValue,Is.Null);
            }
        }
    }
}
