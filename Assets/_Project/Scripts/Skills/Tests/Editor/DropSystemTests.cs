using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Tests
{
    public sealed class DropSystemTests
    {
        private readonly List<Object> created = new List<Object>();
        private DropSystem system;
        private DropItem template;
        private DropDefinition coin;
        private DropDefinition potion;
        private DropSettings settings;

        [SetUp]
        public void SetUp()
        {
            var owner = Keep(new GameObject("DropSystemTests"));
            system = owner.AddComponent<DropSystem>();
            var templateObject = Keep(new GameObject("DropTemplate"));
            templateObject.SetActive(false);
            template = templateObject.AddComponent<DropItem>();
            Set(system, "itemPrefab", template);
            coin = Definition(DropKind.Coin, 7);
            potion = Definition(DropKind.Potion, 3);
            settings = Keep(ScriptableObject.CreateInstance<DropSettings>());
            Set(settings, "coin", coin);
            Set(settings, "potion", potion);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void UnconfiguredData_RejectsWithoutCreatingReward()
        {
            var empty = Keep(ScriptableObject.CreateInstance<DropDefinition>());
            Assert.That(empty.IsValid, Is.False);
            Assert.That(settings.IsValid, Is.False);
            Assert.That(system.TrySpawn(empty, Vector3.zero, out var item), Is.False);
            Assert.That(item, Is.Null);
            Assert.That(system.TrySpawnFromSettings(settings, 0.5f, Vector3.zero, out item), Is.False);
            Assert.That(item, Is.Null);
            Assert.That(system.Count, Is.Zero);
        }

        [TestCase(0f, 0f, DropKind.Potion)]
        [TestCase(1f, 0.999f, DropKind.Coin)]
        [TestCase(0.25f, 0.249f, DropKind.Coin)]
        [TestCase(0.25f, 0.25f, DropKind.Potion)]
        public void Choice_IsExclusiveAtProbabilityBoundaries(float probability, float sample, DropKind expected)
        {
            Set(settings, "coinProbability", probability);
            var randomState = Random.state;
            Assert.That(settings.TryChoose(sample, out var definition), Is.True);
            Assert.That(definition.Kind, Is.EqualTo(expected));
            Assert.That(Random.state, Is.EqualTo(randomState));
            Assert.That(system.TrySpawnFromSettings(settings, sample, Vector3.one, out var item), Is.True);
            Assert.That(item.Kind, Is.EqualTo(expected));
            Assert.That(system.Count, Is.EqualTo(1));
        }

        [TestCase(-0.1f)]
        [TestCase(1.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidProbability_IsRejected(float probability)
        {
            Set(settings, "coinProbability", probability);
            Assert.That(settings.TryChoose(0.5f, out var definition), Is.False);
            Assert.That(definition, Is.Null);
        }

        [TestCase(-0.1f)]
        [TestCase(1f)]
        [TestCase(float.NaN)]
        [TestCase(float.NegativeInfinity)]
        public void InvalidSample_IsRejected(float sample)
        {
            Set(settings, "coinProbability", 0.5f);
            Assert.That(settings.TryChoose(sample, out var definition), Is.False);
            Assert.That(definition, Is.Null);
        }

        [Test]
        public void WrongKindOrMissingDefinition_RejectsEntireSettings()
        {
            Set(settings, "coinProbability", 1f);
            Set(settings, "potion", coin);
            Assert.That(settings.TryChoose(0f, out _), Is.False);
            Set(settings, "potion", null);
            Assert.That(settings.IsValid, Is.False);
            Set(settings, "potion", potion);
            Set(coin, "amount", -1);
            Assert.That(settings.IsValid, Is.False);
            Set(coin, "amount", 7);
            Set(coin, "kind", 42);
            Assert.That(coin.IsValid, Is.False);
        }

        [Test]
        public void Spawn_CopiesRewardAndPosition_AndSurvivesDisable()
        {
            var position = new Vector3(4f, -2f, 0f);
            Assert.That(system.TrySpawn(coin, position, out var item), Is.True);
            Assert.That(item.IsInitialized, Is.True);
            Assert.That(item.transform.position, Is.EqualTo(position));
            Assert.That(item.transform.parent, Is.EqualTo(system.transform));
            Assert.That(item.gameObject.activeSelf, Is.True);
            Assert.That(item.GetComponent<SpriteRenderer>(), Is.Not.Null);
            Set(coin, "amount", 99);
            Assert.That(item.Amount, Is.EqualTo(7));
            system.enabled = false;
            Assert.That(system.Count, Is.EqualTo(1));
            Assert.That(system.TrySpawn(potion, position, out _), Is.False);
            system.enabled = true;
            Assert.That(system.Count, Is.EqualTo(1));
            system.gameObject.SetActive(false);
            Assert.That(system.TrySpawn(potion, position, out _), Is.False);
            system.ResetForNewRun();
            Assert.That(item == null, Is.True);
            Assert.That(system.Count, Is.Zero);
            system.ResetForNewRun();
            system.gameObject.SetActive(true);
            Assert.That(system.TrySpawn(potion, position, out var next), Is.True);
            Assert.That(next.Amount, Is.EqualTo(3));
        }

        [Test]
        public void InvalidSpawn_DoesNotChangeExistingDrop()
        {
            Assert.That(system.TrySpawn(coin, Vector3.zero, out var existing), Is.True);
            Assert.That(system.TrySpawn(null, Vector3.zero, out var item), Is.False);
            Assert.That(item, Is.Null);
            Assert.That(system.TrySpawn(coin, new Vector3(float.NaN, 0, 0), out item), Is.False);
            Assert.That(system.TrySpawn(coin, new Vector3(0, float.PositiveInfinity, 0), out item), Is.False);
            Assert.That(system.TrySpawn(coin, new Vector3(0, 0, float.NegativeInfinity), out item), Is.False);
            template.gameObject.SetActive(true);
            Assert.That(system.TrySpawn(coin, Vector3.zero, out item), Is.False);
            Set(system, "itemPrefab", null);
            Assert.That(system.TrySpawn(coin, Vector3.zero, out item), Is.False);
            Assert.That(system.Count, Is.EqualTo(1));
            Assert.That(existing.Amount, Is.EqualTo(7));
            Object.DestroyImmediate(existing.gameObject);
            Assert.That(system.Count, Is.Zero);
        }

        private T Keep<T>(T value) where T : Object { created.Add(value); return value; }

        private DropDefinition Definition(DropKind kind, int amount)
        {
            var definition = Keep(ScriptableObject.CreateInstance<DropDefinition>());
            Set(definition, "kind", (int)kind);
            Set(definition, "amount", amount);
            return definition;
        }

        private static void Set(Object target, string name, object value)
        {
            var serialized = new SerializedObject(target);
            var field = serialized.FindProperty(name);
            if (value is int integer) field.intValue = integer;
            else if (value is float number) field.floatValue = number;
            else field.objectReferenceValue = (Object)value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
