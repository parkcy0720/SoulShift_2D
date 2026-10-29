using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Tests
{
    public sealed class TestDropCollectionSource : DropCollectionSource
    {
        public bool Allowed = true;
        public override bool CanCollect => Allowed;
    }

    public sealed class DropCollectorTests
    {
        private readonly List<Object> created = new List<Object>();
        private DropSystem drops;
        private DropCollector collector;
        private TestDropCollectionSource source;
        private CoinWallet wallet;
        private DropDefinition coin;
        private DropDefinition potion;
        private float oldTimeScale;

        [SetUp]
        public void SetUp()
        {
            oldTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            drops = Keep(new GameObject("Drops")).AddComponent<DropSystem>();
            var template = Keep(new GameObject("Template"));
            template.SetActive(false);
            Set(drops, "itemPrefab", template.AddComponent<DropItem>());
            source = Keep(new GameObject("CollectorSource")).AddComponent<TestDropCollectionSource>();
            wallet = Keep(new GameObject("Wallet")).AddComponent<CoinWallet>();
            collector = Keep(new GameObject("Collector")).AddComponent<DropCollector>();
            Configure(collector);
            coin = Definition(DropKind.Coin, 7);
            potion = Definition(DropKind.Potion, 3);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
            Time.timeScale = oldTimeScale;
        }

        [Test]
        public void Movement_UsesScaledStep_AndPreservesSpriteDepth()
        {
            var item = Spawn(coin, new Vector3(2f, 0f, 4f));
            collector.ProcessDrops(0.5f);
            Assert.That(item.transform.position, Is.EqualTo(new Vector3(1.5f, 0f, 4f)));
            Assert.That(wallet.Balance, Is.Zero);
            collector.ProcessDrops(2f);
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(item.gameObject.activeSelf, Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.Zero);
            collector.ProcessDrops(2f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [Test]
        public void Range_ExcludesOutside_AndIncludesBoundary()
        {
            var outside = Spawn(coin, new Vector3(3.01f, 0f, 0f));
            var edge = Spawn(coin, new Vector3(3f, 0f, 0f));
            collector.ProcessDrops(1f);
            Assert.That(outside.transform.position.x, Is.EqualTo(3.01f));
            Assert.That(edge.transform.position.x, Is.EqualTo(2f));
        }

        [Test]
        public void SoulGate_StopsMidFlight_AndLeavesNearbyRewardUntilBodyReturns()
        {
            var item = Spawn(coin, Vector3.right);
            collector.ProcessDrops(0.5f);
            source.Allowed = false;
            collector.ProcessDrops(10f);
            Assert.That(item.transform.position.x, Is.EqualTo(0.5f));
            source.transform.position = item.transform.position;
            collector.ProcessDrops(10f);
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.Zero);
            source.Allowed = true;
            collector.ProcessDrops(0.01f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [Test]
        public void Pause_StopsEvenOverlappingPickup()
        {
            var item = Spawn(coin, Vector3.zero);
            Time.timeScale = 0f;
            collector.ProcessDrops(1f);
            Assert.That(item != null, Is.True);
            Assert.That(wallet.Balance, Is.Zero);
            Time.timeScale = 1f;
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidTime_DoesNotMoveOrConsume(float time)
        {
            var item = Spawn(coin, Vector3.zero);
            collector.ProcessDrops(time);
            Assert.That(item != null, Is.True);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [TestCase("magnetRadius", 0f)]
        [TestCase("magnetRadius", float.NaN)]
        [TestCase("magnetSpeed", -1f)]
        [TestCase("magnetSpeed", float.PositiveInfinity)]
        [TestCase("pickupRadius", 0f)]
        [TestCase("pickupRadius", 4f)]
        public void InvalidConfiguration_PreservesReward(string field, float value)
        {
            Set(collector, field, value);
            var item = Spawn(coin, Vector3.zero);
            Assert.That(collector.IsConfigured, Is.False);
            collector.ProcessDrops(1f);
            Assert.That(item != null, Is.True);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void MissingSourceOrWallet_DisablesCollection()
        {
            Spawn(coin, Vector3.zero);
            Set(collector, "source", null);
            collector.ProcessDrops(1f);
            Set(collector, "source", source);
            Set(collector, "wallet", null);
            collector.ProcessDrops(1f);
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void Potion_IsNeitherMovedNorConsumed()
        {
            var item = Spawn(potion, Vector3.right);
            collector.ProcessDrops(10f);
            Assert.That(item.transform.position, Is.EqualTo(Vector3.right));
            source.transform.position = Vector3.right;
            collector.ProcessDrops(10f);
            Assert.That(item != null, Is.True);
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void Overflow_KeepsReward_AndCanRetryAfterWalletReset()
        {
            wallet.TryAdd(int.MaxValue);
            var item = Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(item != null, Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(int.MaxValue));
            wallet.ResetForNewRun();
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.Zero);
        }

        [Test]
        public void ReentrantCollector_CannotPayClaimedItemTwice()
        {
            var other = Keep(new GameObject("OtherCollector")).AddComponent<DropCollector>();
            Configure(other);
            Spawn(coin, Vector3.zero);
            var calls = 0;
            wallet.Changed += () => { calls++; collector.ProcessDrops(1f); other.ProcessDrops(1f); };
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.Zero);
        }

        [Test]
        public void ListenerException_AfterPaymentDoesNotLeavePaidReward()
        {
            Spawn(coin, Vector3.zero);
            wallet.Changed += () => throw new InvalidOperationException("Listener failed");
            Assert.Throws<InvalidOperationException>(() => collector.ProcessDrops(1f));
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.Zero);
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [Test]
        public void StateChangeDuringPayout_StopsRemainingItems()
        {
            Spawn(coin, Vector3.zero);
            Spawn(coin, Vector3.zero);
            wallet.Changed += () => source.Allowed = false;
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.EqualTo(1));
        }

        [Test]
        public void ResetDuringPayout_DiscardsOldSnapshot_AndDefersNewDrops()
        {
            Spawn(coin, Vector3.zero);
            Spawn(coin, Vector3.zero);
            wallet.Changed += () => { drops.ResetForNewRun(); Spawn(coin, Vector3.zero); };
            Assert.DoesNotThrow(() => collector.ProcessDrops(1f));
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.EqualTo(1));
        }

        [Test]
        public void DisabledComponents_PreserveDrops_AndExplicitResetStillWorks()
        {
            Spawn(coin, Vector3.zero);
            collector.enabled = false;
            collector.ProcessDrops(1f);
            collector.enabled = true;
            source.enabled = false;
            collector.ProcessDrops(1f);
            source.enabled = true;
            drops.enabled = false;
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(drops.Count, Is.EqualTo(1));
            drops.ResetForNewRun();
            drops.enabled = true;
            collector.ProcessDrops(1f);
            Assert.That(drops.Count, Is.Zero);
        }

        [Test]
        public void CollectedItem_IsPooledAndCanPayFreshAmountOnReuse()
        {
            var original = Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            Set(coin, "amount", 11);
            var reused = Spawn(coin, Vector3.zero);
            Assert.That(reused, Is.SameAs(original));
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(18));
            Assert.That(drops.Count, Is.Zero);
            Assert.That(drops.PooledCount, Is.EqualTo(1));
        }

        [Test]
        public void ResetDuringPayout_ReservesPaidItemUntilFinally_AndSkipsReusedSnapshot()
        {
            var paying = Spawn(coin, Vector3.zero);
            var pending = Spawn(coin, Vector3.zero);
            DropItem fresh = null;
            Action callback = () =>
            {
                drops.ResetForNewRun();
                Assert.That(drops.PooledCount, Is.EqualTo(1));
                fresh = Spawn(coin, Vector3.right);
                Assert.That(fresh, Is.SameAs(pending));
                Assert.That(fresh, Is.Not.SameAs(paying));
            };
            wallet.Changed += callback;
            collector.ProcessDrops(1f);
            wallet.Changed -= callback;
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            Assert.That(fresh.IsInitialized, Is.True);
            Assert.That(fresh.transform.position, Is.EqualTo(Vector3.right));
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(14));
            Assert.That(drops.PooledCount, Is.EqualTo(2));
        }

        [Test]
        public void NestedCollectionAndReuse_DoesNotProcessNewRewardFromOldSnapshot()
        {
            var other = Keep(new GameObject("OtherCollector")).AddComponent<DropCollector>();
            Configure(other);
            Spawn(coin, Vector3.zero);
            var pending = Spawn(coin, Vector3.zero);
            var entered = false;
            DropItem fresh = null;
            wallet.Changed += () =>
            {
                if (entered) return;
                entered = true;
                other.ProcessDrops(1f);
                fresh = Spawn(coin, Vector3.right);
                Assert.That(fresh, Is.SameAs(pending));
            };
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(14));
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(fresh.transform.position, Is.EqualTo(Vector3.right));
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(21));
        }

        [Test]
        public void ListenerException_ReturnsItemOnce_AndReuseRestoresClaim()
        {
            var original = Spawn(coin, Vector3.zero);
            Action fail = () => throw new InvalidOperationException("Expected failure");
            wallet.Changed += fail;
            Assert.Throws<InvalidOperationException>(() => collector.ProcessDrops(1f));
            wallet.Changed -= fail;
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            Assert.That(Spawn(coin, Vector3.zero), Is.SameAs(original));
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(14));
            Assert.That(drops.PooledCount, Is.EqualTo(1));
        }

        private void Configure(DropCollector target)
        {
            Set(target, "drops", drops);
            Set(target, "wallet", wallet);
            Set(target, "source", source);
            Set(target, "magnetRadius", 3f);
            Set(target, "magnetSpeed", 1f);
            Set(target, "pickupRadius", 0.1f);
        }

        private DropItem Spawn(DropDefinition definition, Vector3 position)
        {
            Assert.That(drops.TrySpawn(definition, position, out var item), Is.True);
            return item;
        }

        private DropDefinition Definition(DropKind kind, int amount)
        {
            var definition = Keep(ScriptableObject.CreateInstance<DropDefinition>());
            Set(definition, "kind", (int)kind);
            Set(definition, "amount", amount);
            return definition;
        }

        private T Keep<T>(T value) where T : Object { created.Add(value); return value; }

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
