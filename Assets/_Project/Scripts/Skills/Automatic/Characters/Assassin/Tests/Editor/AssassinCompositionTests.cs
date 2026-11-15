using NUnit.Framework;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class AssassinCompositionTests
    {
        [Test] public void CatalogAndPrefabContainDistinctConfirmedDefinitions()
        {
            const string path="Assets/_Project/Scripts/Skills/Automatic/Characters/Assassin/";
            var catalog=AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(path+"BodySkillCandidates_Assassin.asset");
            Assert.That(catalog,Is.Not.Null);Assert.That(catalog.IsValid,Is.True);
            Assert.That(catalog.GetCandidates("assassin",out var candidates),Is.EqualTo(SkillCandidateLookupResult.Success));
            Assert.That(candidates.Count,Is.EqualTo(5)); // #297 그림자 질주·#296 망자의 발걸음은 PlayerAutomaticSkills/PlayerOnlySkills
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path+"AssassinAutomaticSkills.prefab");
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
