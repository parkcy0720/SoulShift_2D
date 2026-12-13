using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Tests
{
    public sealed class BodySkillCandidateCatalogTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (var i = created.Count - 1; i >= 0; i--) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void Lookup_UsesExactBodyId_AndKeepsConfiguredOrder()
        {
            var first = Skill("first");
            var second = Skill("second");
            var catalog = Catalog(new[] { "knight", "mage" },
                new[] { first, second }, new[] { second });

            Assert.That(catalog.GetCandidates("knight", out var knight), Is.EqualTo(SkillCandidateLookupResult.Success));
            CollectionAssert.AreEqual(new[] { first, second }, knight);
            Assert.That(catalog.GetCandidates("mage", out var mage), Is.EqualTo(SkillCandidateLookupResult.Success));
            CollectionAssert.AreEqual(new[] { second }, mage);
            Assert.That(catalog.GetCandidates("Knight", out var missing), Is.EqualTo(SkillCandidateLookupResult.BodyNotConfigured));
            Assert.That(missing, Is.Empty);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("knight ")]
        [TestCase(" knight")]
        [TestCase("\tknight")]
        public void InvalidBodyId_IsDistinctFromMissingBody(string bodyId)
        {
            var catalog = Catalog(Array.Empty<string>());
            Assert.That(catalog.GetCandidates(bodyId, out var result), Is.EqualTo(SkillCandidateLookupResult.InvalidBodyId));
            Assert.That(result, Is.Empty);
            Assert.That(catalog.GetCandidates("missing", out _), Is.EqualTo(SkillCandidateLookupResult.BodyNotConfigured));
        }

        [Test]
        public void ExplicitEmptyCandidates_SucceedWithoutFallbackOrRandomConsumption()
        {
            var catalog = Catalog(new[] { "knight" }, Array.Empty<SkillDefinition>());
            var randomState = UnityEngine.Random.state;
            Assert.That(catalog.GetCandidates("knight", out var result), Is.EqualTo(SkillCandidateLookupResult.Success));
            Assert.That(result, Is.Empty);
            Assert.That(UnityEngine.Random.state, Is.EqualTo(randomState));
        }

        [Test]
        public void DuplicateBodyId_RejectsAmbiguousCatalog()
        {
            var catalog = Catalog(new[] { "knight", "knight" },
                new[] { Skill("a") }, new[] { Skill("b") });
            AssertInvalid(catalog);
        }

        [Test]
        public void DuplicateSkillIdAcrossAssets_RejectsEntry()
        {
            AssertInvalid(Catalog(new[] { "knight" }, new[] { Skill("same"), Skill("same") }));
        }

        [Test]
        public void NullOrInvalidSkill_RejectsCatalogWithoutReturningPartialList()
        {
            AssertInvalid(Catalog(new[] { "knight" }, new[] { Skill("valid"), null }));
            AssertInvalid(Catalog(new[] { "knight" }, new[] { Skill("valid"), Skill(" ") }));
        }

        [Test]
        public void InvalidOtherBody_DoesNotBlockValidEntry()
        {
            var valid = Skill("valid");
            var catalog = Catalog(new[] { "knight", "mage", " " },
                new[] { valid }, new SkillDefinition[] { null }, Array.Empty<SkillDefinition>());
            Assert.That(catalog.IsValid, Is.False);
            Assert.That(catalog.GetCandidates("knight", out var result), Is.EqualTo(SkillCandidateLookupResult.Success));
            CollectionAssert.AreEqual(new[] { valid }, result);
            Assert.That(catalog.GetCandidates("mage", out result), Is.EqualTo(SkillCandidateLookupResult.InvalidConfiguration));
            Assert.That(result, Is.Empty);
        }

        [TestCase("knight ")]
        [TestCase(" knight")]
        public void PaddedConfiguredBodyId_IsInvalid(string bodyId)
        {
            var catalog = Catalog(new[] { bodyId }, Array.Empty<SkillDefinition>());
            Assert.That(catalog.IsValid, Is.False);
            Assert.That(catalog.GetCandidates(bodyId, out var result), Is.EqualTo(SkillCandidateLookupResult.InvalidBodyId));
            Assert.That(result, Is.Empty);
        }

        [Test]
        public void DuplicateOtherBodyId_DoesNotBlockValidEntry()
        {
            var catalog = Catalog(new[] { "knight", "mage", "mage" },
                Array.Empty<SkillDefinition>(), Array.Empty<SkillDefinition>(), Array.Empty<SkillDefinition>());
            Assert.That(catalog.IsValid, Is.False);
            Assert.That(catalog.GetCandidates("knight", out _), Is.EqualTo(SkillCandidateLookupResult.Success));
            Assert.That(catalog.GetCandidates("mage", out var result), Is.EqualTo(SkillCandidateLookupResult.InvalidConfiguration));
            Assert.That(result, Is.Empty);
        }

        [Test]
        public void OnValidate_IdentifiesInvalidEntryAndCandidateIndex()
        {
            var catalog = Catalog(new[] { "knight" }, Array.Empty<SkillDefinition>());
            var entries = (BodySkillCandidates[])typeof(BodySkillCandidateCatalog)
                .GetField("bodies", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(catalog);
            typeof(BodySkillCandidates).GetField("candidates", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(entries[0], new SkillDefinition[] { null });
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning,
                new System.Text.RegularExpressions.Regex(@"Bodies\[0\] \(knight\): Candidates\[0\]"));
            typeof(BodySkillCandidateCatalog).GetMethod("OnValidate", BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(catalog, null);
        }

        [Test]
        public void ReturnedList_IsReadOnly_AndDoesNotTrackInspectorArrayChanges()
        {
            var first = Skill("first");
            var second = Skill("second");
            var catalog = Catalog(new[] { "knight" }, new[] { first });
            catalog.GetCandidates("knight", out var snapshot);
            Assert.Throws<NotSupportedException>(() => ((IList<SkillDefinition>)snapshot)[0] = second);

            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("bodies").GetArrayElementAtIndex(0)
                .FindPropertyRelative("candidates").GetArrayElementAtIndex(0).objectReferenceValue = second;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(snapshot[0], Is.SameAs(first));
            catalog.GetCandidates("knight", out var updated);
            Assert.That(updated[0], Is.SameAs(second));
        }

        [Test]
        public void Lookup_DoesNotFilterOwnedMaxLevelOrMutatePendingReplacement()
        {
            var owner = new GameObject("CandidateLookupTests");
            created.Add(owner);
            var inventory = owner.AddComponent<SkillInventory>();
            var owned = Skill("owned");
            inventory.TryStore(owned, 5, out _);
            for (var i = 1; i < SkillInventory.Capacity; i++) inventory.TryStore(Skill("filler-" + i), 1, out _);
            var offer = Skill("offer");
            Assert.That(inventory.TryBeginReplacement(offer), Is.True);
            var calls = 0;
            inventory.Changed += () => calls++;
            var catalog = Catalog(new[] { "knight" }, new[] { owned, offer });
            catalog.GetCandidates("knight", out var result);

            CollectionAssert.AreEqual(new[] { owned, offer }, result);
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(5));
            Assert.That(inventory.Count, Is.EqualTo(10));
            Assert.That(inventory.PendingReplacement, Is.SameAs(offer));
            Assert.That(calls, Is.Zero);
        }

        [Test]
        public void RuntimeAssetInvalidation_IsDetectedOnNextLookup()
        {
            var skill = Skill("valid");
            var catalog = Catalog(new[] { "knight" }, new[] { skill });
            Assert.That(catalog.IsValid, Is.True);
            SetSkillId(skill, "");
            AssertInvalid(catalog);
        }

        [Test]
        public void NullSerializedContainers_AreRejected()
        {
            var catalog = Catalog(new[] { "knight" }, Array.Empty<SkillDefinition>());
            var field = typeof(BodySkillCandidateCatalog).GetField("bodies", BindingFlags.NonPublic | BindingFlags.Instance);
            var entries = (BodySkillCandidates[])field.GetValue(catalog);
            typeof(BodySkillCandidates).GetField("candidates", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(entries[0], null);
            AssertInvalid(catalog);
            entries[0] = null;
            Assert.That(catalog.IsValid, Is.False);
            Assert.That(catalog.GetCandidates("knight", out var missing), Is.EqualTo(SkillCandidateLookupResult.BodyNotConfigured));
            Assert.That(missing, Is.Empty);
            field.SetValue(catalog, null);
            AssertInvalid(catalog);
        }

        private static void AssertInvalid(BodySkillCandidateCatalog catalog)
        {
            Assert.That(catalog.IsValid, Is.False);
            Assert.That(catalog.GetCandidates("knight", out var result), Is.EqualTo(SkillCandidateLookupResult.InvalidConfiguration));
            Assert.That(result, Is.Empty);
        }

        private SkillDefinition Skill(string id)
        {
            var skill = ScriptableObject.CreateInstance<SkillDefinition>();
            created.Add(skill);
            SetSkillId(skill, id);
            return skill;
        }

        private static void SetSkillId(SkillDefinition skill, string id)
        {
            var serialized = new SerializedObject(skill);
            serialized.FindProperty("id").stringValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private BodySkillCandidateCatalog Catalog(string[] bodyIds, params SkillDefinition[][] skills)
        {
            var catalog = ScriptableObject.CreateInstance<BodySkillCandidateCatalog>();
            created.Add(catalog);
            var serialized = new SerializedObject(catalog);
            var entries = serialized.FindProperty("bodies");
            entries.arraySize = bodyIds.Length;
            for (var i = 0; i < bodyIds.Length; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("bodyId").stringValue = bodyIds[i];
                var candidates = entry.FindPropertyRelative("candidates");
                candidates.arraySize = skills[i].Length;
                for (var j = 0; j < skills[i].Length; j++) candidates.GetArrayElementAtIndex(j).objectReferenceValue = skills[i][j];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }
    }
}
