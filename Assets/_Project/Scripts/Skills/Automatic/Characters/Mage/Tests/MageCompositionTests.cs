using NUnit.Framework;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class MageCompositionTests
    {
        [Test] public void CatalogAndPrefabContainThreeDistinctConfirmedDefinitions()
        {
            const string path="Assets/_Project/Scripts/Skills/Automatic/Characters/Mage/";
            var catalog=AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(path+"BodySkillCandidates_Mage.asset");
            Assert.That(catalog,Is.Not.Null);Assert.That(catalog.IsValid,Is.True);
            Assert.That(catalog.GetCandidates("mage",out var candidates),Is.EqualTo(SkillCandidateLookupResult.Success));
            Assert.That(candidates.Count,Is.EqualTo(5)); // #294·#295: 4th·5th live in PlayerAutomaticSkills/PlayerOnlySkills
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path+"MageAutomaticSkills.prefab");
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
