using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Tests
{
    public sealed partial class DropCollectorTests
    {
        [Test]
        public void CollectionEvent_CoinNotifiesOnceAfterPaymentAndPoolReturn()
        {
            var item = Spawn(coin, new Vector3(0f, 0f, 4f));
            var events = new List<DropCollectionSnapshot>();
            drops.Collected += data =>
            {
                Assert.That(wallet.Balance, Is.EqualTo(7));
                Assert.That(drops.Count, Is.Zero);
                Assert.That(drops.PooledCount, Is.EqualTo(1));
                Assert.That(item.gameObject.activeSelf, Is.False);
                events.Add(data);
            };
            collector.ProcessDrops(1f);
            collector.ProcessDrops(1f);
            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].Kind, Is.EqualTo(DropKind.Coin));
            Assert.That(events[0].Amount, Is.EqualTo(7));
            Assert.That(events[0].Position, Is.EqualTo(new Vector3(0f, 0f, 4f)));
        }

        [Test]
        public void CollectionEvent_PotionReportsAcceptedRequestAmountOnce()
        {
            var receiver = ConfigurePotion();
            Spawn(potion, Vector3.zero);
            var events = new List<DropCollectionSnapshot>();
            drops.Collected += events.Add;
            collector.ProcessDrops(1f);
            collector.ProcessDrops(1f);
            Assert.That(receiver.Recovered, Is.EqualTo(3));
            Assert.That(events.Count, Is.EqualTo(1));
            Assert.That(events[0].Kind, Is.EqualTo(DropKind.Potion));
            Assert.That(events[0].Amount, Is.EqualTo(3));
        }

        [Test]
        public void CollectionEvent_RejectedOverflowCoinStaysWithoutNotification()
        {
            wallet.TryAdd(int.MaxValue);
            Spawn(coin, Vector3.zero);
            var calls = 0;
            drops.Collected += _ => calls++;
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.Zero);
            Assert.That(drops.Count, Is.EqualTo(1));
            wallet.ResetForNewRun();
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void CollectionEvent_PotionMissingDisabledOrRejectedDoesNotNotify()
        {
            Spawn(potion, Vector3.zero);
            var calls = 0;
            drops.Collected += _ => calls++;
            collector.ProcessDrops(1f);
            var receiver = ConfigurePotion();
            receiver.enabled = false;
            collector.ProcessDrops(1f);
            receiver.enabled = true;
            receiver.Accept = false;
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.Zero);
            Assert.That(drops.Count, Is.EqualTo(1));
            receiver.Accept = true;
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void CollectionEvent_SoulPauseAndResetCleanupDoNotNotify()
        {
            Spawn(coin, Vector3.zero);
            var calls = 0;
            drops.Collected += _ => calls++;
            source.Allowed = false;
            collector.ProcessDrops(1f);
            source.Allowed = true;
            Time.timeScale = 0f;
            collector.ProcessDrops(1f);
            Time.timeScale = 1f;
            drops.ResetForNewRun();
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.Zero);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void CollectionEvent_CopiedValuesSurviveDefinitionEditsAndPoolReuse()
        {
            var item = Spawn(coin, new Vector3(0f, 0f, 4f));
            var events = new List<DropCollectionSnapshot>();
            drops.Collected += events.Add;
            Set(coin, "amount", 99);
            wallet.Changed += () => item.transform.position = Vector3.one * 50f;
            collector.ProcessDrops(1f);
            var saved = events[0];
            Assert.That(Spawn(potion, Vector3.zero), Is.SameAs(item));
            ConfigurePotion();
            collector.ProcessDrops(1f);
            Object.DestroyImmediate(coin);
            drops.ResetForNewRun();
            Assert.That(events.Count, Is.EqualTo(2));
            Assert.That(saved.Kind, Is.EqualTo(DropKind.Coin));
            Assert.That(saved.Amount, Is.EqualTo(7));
            Assert.That(saved.Position, Is.EqualTo(new Vector3(0f, 0f, 4f)));
            Assert.That(events[1].Kind, Is.EqualTo(DropKind.Potion));
            Assert.That(events[1].Amount, Is.EqualTo(3));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CollectionEvent_ResetDuringPayoutSuppressesOldRunNotification(bool isPotion)
        {
            var calls = 0;
            drops.Collected += _ => calls++;
            var receiver = ConfigurePotion();
            Action reset = () => drops.ResetForNewRun();
            if (isPotion) receiver.OnRequest = reset;
            else wallet.Changed += reset;
            Spawn(isPotion ? potion : coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.Zero);
            Assert.That(drops.Count, Is.Zero);
            if (isPotion) receiver.OnRequest = null;
            else wallet.Changed -= reset;
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void CollectionEvent_ResetInListenerStopsRemainingOldRunListeners()
        {
            var first = 0;
            var second = 0;
            drops.Collected += _ => { first++; drops.ResetForNewRun(); };
            drops.Collected += _ => second++;
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(first, Is.EqualTo(1));
            Assert.That(second, Is.Zero);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CollectionEvent_ThrowingPayoutRetiresWithoutSuccessNotification(bool isPotion)
        {
            var calls = 0;
            drops.Collected += _ => calls++;
            var receiver = ConfigurePotion();
            Action fail = () => throw new InvalidOperationException("Indeterminate payout");
            if (isPotion) receiver.OnRequest = fail;
            else wallet.Changed += fail;
            Spawn(isPotion ? potion : coin, Vector3.zero);
            Assert.Throws<InvalidOperationException>(() => collector.ProcessDrops(1f));
            Assert.That(calls, Is.Zero);
            Assert.That(drops.Count, Is.Zero);
            Assert.That(drops.PooledCount, Is.EqualTo(1));
        }

        [Test]
        public void CollectionEvent_ThrowingListenerDoesNotBlockOthersOrDuplicateReward()
        {
            var calls = 0;
            drops.Collected += _ => throw new InvalidOperationException("Presentation failure");
            drops.Collected += _ => calls++;
            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: Presentation failure"));
            Spawn(coin, Vector3.zero);
            Assert.DoesNotThrow(() => collector.ProcessDrops(1f));
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.PooledCount, Is.EqualTo(1));
        }

        [Test]
        public void CollectionEvent_ReentryAndPoolReusePreserveFreshReward()
        {
            var other = Keep(new GameObject("OtherCollector")).AddComponent<DropCollector>();
            Configure(other);
            var original = Spawn(coin, Vector3.zero);
            var calls = 0;
            drops.Collected += _ =>
            {
                calls++;
                collector.ProcessDrops(1f);
                other.ProcessDrops(1f);
                Assert.That(Spawn(coin, Vector3.zero), Is.SameAs(original));
            };
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(original.IsInitialized, Is.True);
        }

        [Test]
        public void CollectionEvent_UnsubscribedListenerIsNotCalled()
        {
            var calls = 0;
            Action<DropCollectionSnapshot> listener = _ => calls++;
            drops.Collected += listener;
            drops.Collected -= listener;
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(calls, Is.Zero);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }
    }
}
