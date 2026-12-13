using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Skills.Tests
{
    public sealed class CoinWalletTests
    {
        private GameObject owner;
        private CoinWallet wallet;

        [SetUp]
        public void SetUp()
        {
            owner = new GameObject("CoinWalletTests");
            wallet = owner.AddComponent<CoinWallet>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(owner);
        }

        [Test]
        public void Spend_DeductsAndNotifiesOnlyWhenBalanceIsEnough()
        {
            wallet.TryAdd(100);
            var changes = 0;
            wallet.Changed += () => changes++;

            Assert.That(wallet.TrySpend(30), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(70));
            Assert.That(wallet.TrySpend(71), Is.False);
            Assert.That(wallet.TrySpend(-1), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(70));
            Assert.That(wallet.TrySpend(70), Is.True);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void Spend_ZeroSucceedsWithoutNotifying()
        {
            var changes = 0;
            wallet.Changed += () => changes++;

            Assert.That(wallet.TrySpend(0), Is.True);
            Assert.That(changes, Is.Zero);
        }

        [Test]
        public void NewWallet_StartsAtZero()
        {
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void Add_AccumulatesAndNotifiesAfterEachChange()
        {
            var observed = new System.Collections.Generic.List<int>();
            wallet.Changed += () => observed.Add(wallet.Balance);

            Assert.That(wallet.TryAdd(2), Is.True);
            Assert.That(wallet.TryAdd(3), Is.True);

            Assert.That(wallet.Balance, Is.EqualTo(5));
            Assert.That(observed, Is.EqualTo(new[] { 2, 5 }));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        public void NonPositiveAmount_RejectsWithoutChangeOrNotification(int amount)
        {
            wallet.TryAdd(7);
            var notifications = 0;
            wallet.Changed += () => notifications++;

            Assert.That(wallet.TryAdd(amount), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(notifications, Is.Zero);
        }

        [Test]
        public void StorageBoundary_AcceptsExactLimitAndRejectsOverflowAtomically()
        {
            wallet.TryAdd(1);
            var notifications = 0;
            wallet.Changed += () => notifications++;

            Assert.That(wallet.TryAdd(int.MaxValue), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(1));
            Assert.That(notifications, Is.Zero);
            Assert.That(wallet.TryAdd(int.MaxValue - 1), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(int.MaxValue));
            Assert.That(wallet.TryAdd(1), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(int.MaxValue));
            Assert.That(notifications, Is.EqualTo(1));
        }

        [Test]
        public void NewRun_ClearsBeforeNotificationAndRepeatedResetIsSilent()
        {
            wallet.TryAdd(9);
            var observed = new System.Collections.Generic.List<int>();
            wallet.Changed += () => observed.Add(wallet.Balance);

            wallet.ResetForNewRun();
            wallet.ResetForNewRun();

            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(observed, Is.EqualTo(new[] { 0 }));
            Assert.That(wallet.TryAdd(2), Is.True);
            Assert.That(observed, Is.EqualTo(new[] { 0, 2 }));
        }

        [Test]
        public void DisableAndReactivate_PreservesBalanceWithoutNotification()
        {
            wallet.TryAdd(4);
            var notifications = 0;
            wallet.Changed += () => notifications++;

            wallet.enabled = false;
            wallet.enabled = true;
            owner.SetActive(false);
            owner.SetActive(true);

            Assert.That(wallet.Balance, Is.EqualTo(4));
            Assert.That(notifications, Is.Zero);
        }

        [Test]
        public void NewRunWhileInactive_DoesNotRestoreOldBalanceOnEnable()
        {
            wallet.TryAdd(4);
            owner.SetActive(false);
            var notifications = 0;
            wallet.Changed += () => notifications++;

            wallet.ResetForNewRun();
            owner.SetActive(true);

            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(notifications, Is.EqualTo(1));
        }

        [Test]
        public void SeparateWallets_DoNotShareBalanceOrReset()
        {
            var otherOwner = new GameObject("OtherWallet");
            try
            {
                var other = otherOwner.AddComponent<CoinWallet>();
                wallet.TryAdd(4);
                other.TryAdd(6);
                wallet.ResetForNewRun();

                Assert.That(wallet.Balance, Is.Zero);
                Assert.That(other.Balance, Is.EqualTo(6));
            }
            finally
            {
                Object.DestroyImmediate(otherOwner);
            }
        }
    }
}
