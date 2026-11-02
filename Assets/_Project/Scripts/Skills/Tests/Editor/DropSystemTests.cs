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
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(item.gameObject.activeSelf, Is.False);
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

        [Test]
        public void Reset_ReusesSameInstance_WithFreshRewardSpriteAndTransform()
        {
            var texture = Keep(new Texture2D(2, 2));
            var sprite = Keep(Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero));
            Set(coin, "sprite", sprite);
            Assert.That(system.TrySpawn(coin, Vector3.one, out var original), Is.True);
            original.transform.localScale = Vector3.one * 4f;
            original.transform.rotation = Quaternion.Euler(0, 0, 45);
            original.enabled = false;
            system.ResetForNewRun();
            system.ResetForNewRun();
            Assert.That(system.Count, Is.Zero);
            Assert.That(system.PooledCount, Is.EqualTo(1));
            Assert.That(system.TrySpawn(potion, Vector3.left, out var reused), Is.True);
            Assert.That(reused, Is.SameAs(original));
            Assert.That(reused.Kind, Is.EqualTo(DropKind.Potion));
            Assert.That(reused.Amount, Is.EqualTo(3));
            Assert.That(reused.GetComponent<SpriteRenderer>().sprite, Is.Null);
            Assert.That(reused.transform.position, Is.EqualTo(Vector3.left));
            Assert.That(reused.transform.rotation, Is.EqualTo(Quaternion.identity));
            Assert.That(reused.transform.localScale, Is.EqualTo(template.transform.localScale));
            Assert.That(reused.isActiveAndEnabled, Is.True);
            Assert.That(system.Count, Is.EqualTo(1));
            Assert.That(system.PooledCount, Is.Zero);
        }

        [Test]
        public void RepeatedRuns_ReusePeakCapacity_AndPreserveAllUncollectedRewards()
        {
            var identities = new HashSet<int>();
            for (var run = 0; run < 5; run++)
            {
                for (var i = 0; i < 12; i++)
                {
                    Assert.That(system.TrySpawn(coin, Vector3.right * i, out var item), Is.True);
                    identities.Add(item.GetInstanceID());
                }
                Assert.That(system.Count, Is.EqualTo(12));
                Assert.That(system.PooledCount, Is.Zero);
                system.ResetForNewRun();
                Assert.That(system.PooledCount, Is.EqualTo(12));
            }
            Assert.That(identities.Count, Is.EqualTo(12));
        }

        [Test]
        public void InvalidRequest_DoesNotTakePooledItem_AndDestroyedEntryIsSkipped()
        {
            system.TrySpawn(coin, Vector3.zero, out var original);
            system.ResetForNewRun();
            Assert.That(system.TrySpawn(null, Vector3.zero, out _), Is.False);
            Assert.That(system.PooledCount, Is.EqualTo(1));
            Object.DestroyImmediate(original.gameObject);
            Assert.That(system.TrySpawn(coin, Vector3.one, out var next), Is.True);
            Assert.That(next.IsInitialized, Is.True);
            Assert.That(system.PooledCount, Is.Zero);
            Assert.That(system.Count, Is.EqualTo(1));
        }

        [Test]
        public void PrefabChange_DoesNotReuseDifferentTemplate()
        {
            system.TrySpawn(coin, Vector3.zero, out var original);
            system.ResetForNewRun();
            var other = Keep(new GameObject("OtherTemplate"));
            other.SetActive(false);
            Set(system, "itemPrefab", other.AddComponent<DropItem>());
            system.TrySpawn(coin, Vector3.zero, out var next);
            Assert.That(next, Is.Not.SameAs(original));
            Assert.That(system.PooledCount, Is.EqualTo(1));
            Set(system, "itemPrefab", template);
            system.TrySpawn(coin, Vector3.zero, out var reused);
            Assert.That(reused, Is.SameAs(original));
        }

        [Test]
        public void DestroyingOwner_RemovesActiveAndPooledChildren()
        {
            system.TrySpawn(coin, Vector3.zero, out var pooledItem);
            system.TrySpawn(coin, Vector3.zero, out var activeItem);
            system.ResetForNewRun();
            system.TrySpawn(coin, Vector3.zero, out activeItem);
            Object.DestroyImmediate(system.gameObject);
            Assert.That(pooledItem == null, Is.True);
            Assert.That(activeItem == null, Is.True);
        }

        private T Keep<T>(T value) where T : Object { created.Add(value); return value; }

        [TestCase(0f, 0f, 1)]
        [TestCase(1f, 0.99999994f, 2)]
        [TestCase(0.2f, 0f, 2)]
        [TestCase(0.2f, 0.19999999f, 2)]
        [TestCase(0.2f, 0.2f, 1)]
        [TestCase(0.2f, 0.99999994f, 1)]
        public void GuaranteedCoin_OnlyPotionUsesProbability(float probability, float sample, int count)
        {
            Set(settings, "policy", (int)DropPolicy.CoinAndOptionalPotion);
            Set(settings, "potionProbability", probability);
            var state = Random.state;
            Assert.That(settings.TryChooseRewards(sample, out var first, out var second), Is.True);
            Assert.That(Random.state, Is.EqualTo(state));
            Assert.That(first, Is.SameAs(coin));
            Assert.That(second, Is.EqualTo(count == 2 ? potion : null));
            Assert.That(system.SpawnRewardsFromSettings(settings, sample, Vector3.one), Is.EqualTo(count));
            var items = system.GetComponentsInChildren<DropItem>();
            Assert.That(items.Length, Is.EqualTo(count));
            Assert.That(items[0].Kind, Is.EqualTo(DropKind.Coin));
            Assert.That(items[0].Amount, Is.EqualTo(coin.Amount));
            if (count == 2)
            {
                Assert.That(items[1].Kind, Is.EqualTo(DropKind.Potion));
                Assert.That(items[1].Amount, Is.EqualTo(potion.Amount));
            }
            foreach (var item in items) Assert.That(item.transform.position, Is.EqualTo(Vector3.one));
            // Legacy single-result callers must never silently discard a bonus.
            Assert.That(settings.TryChoose(sample, out var legacy), Is.False);
            Assert.That(legacy, Is.Null);
            Assert.That(system.TrySpawnFromSettings(settings, sample, Vector3.zero, out _), Is.False);
            Assert.That(system.Count, Is.EqualTo(count));
        }

        [TestCase(-1f)]
        [TestCase(1.1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void GuaranteedCoin_InvalidPotionProbabilityRejectsWholePlan(float probability)
        {
            Set(settings, "policy", (int)DropPolicy.CoinAndOptionalPotion);
            Set(settings, "potionProbability", probability);
            Assert.That(settings.IsValid, Is.False);
            Assert.That(settings.TryChooseRewards(0f, out var first, out var second), Is.False);
            Assert.That(first, Is.Null);
            Assert.That(second, Is.Null);
            Assert.That(system.SpawnRewardsFromSettings(settings, 0f, Vector3.zero), Is.Zero);
            Assert.That(system.Count, Is.Zero);
        }

        [TestCase(-0.01f)]
        [TestCase(1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void RewardPlan_RejectsInvalidSampleWithoutSpawning(float sample)
        {
            Set(settings, "policy", (int)DropPolicy.CoinAndOptionalPotion);
            Set(settings, "potionProbability", 0.2f);
            Assert.That(settings.TryChooseRewards(sample, out var first, out var second), Is.False);
            Assert.That(first, Is.Null);
            Assert.That(second, Is.Null);
            Assert.That(system.SpawnRewardsFromSettings(settings, sample, Vector3.zero), Is.Zero);
            Assert.That(system.Count, Is.Zero);
        }

        [Test]
        public void RewardPlan_PreservesLegacyChoiceAndRejectsUnknownPolicy()
        {
            Set(settings, "coinProbability", 0.5f);
            Assert.That(system.SpawnRewardsFromSettings(settings, 0f, Vector3.zero), Is.EqualTo(1));
            Assert.That(system.SpawnRewardsFromSettings(settings, 0.5f, Vector3.zero), Is.EqualTo(1));
            var items = system.GetComponentsInChildren<DropItem>();
            Assert.That(items[0].Kind, Is.EqualTo(DropKind.Coin));
            Assert.That(items[1].Kind, Is.EqualTo(DropKind.Potion));
            Set(settings, "policy", 42);
            Assert.That(settings.IsValid, Is.False);
            Assert.That(system.SpawnRewardsFromSettings(settings, 0f, Vector3.zero), Is.Zero);
            Assert.That(system.Count, Is.EqualTo(2));
        }

        [Test]
        public void RewardPlan_RespectsDisabledSystemAndInactiveTemplateContract()
        {
            Set(settings, "policy", (int)DropPolicy.CoinAndOptionalPotion);
            Set(settings, "potionProbability", 1f);
            system.enabled = false;
            Assert.That(system.SpawnRewardsFromSettings(settings, 0f, Vector3.zero), Is.Zero);
            system.enabled = true;
            template.gameObject.SetActive(true);
            Assert.That(system.SpawnRewardsFromSettings(settings, 0f, Vector3.zero), Is.Zero);
            Assert.That(system.Count, Is.Zero);
        }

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
