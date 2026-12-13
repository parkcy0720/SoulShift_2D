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

    public sealed class TestPotionReceiver : PotionReceiver
    {
        public bool Accept = true;
        public int Calls;
        public int Recovered;
        public Action OnRequest;
        public override bool TryReceivePotion(int amount)
        {
            Calls++;
            if (Accept) Recovered += amount;
            OnRequest?.Invoke();
            return Accept;
        }
    }

    public sealed partial class DropCollectorTests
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

        [Test]
        public void ScreenSleep_PreservesOffscreenCoin_ThenCameraMovementWakesIt()
        {
            var camera = ConfigureSleep();
            source.transform.position = new Vector3(20f, 0f, 0f);
            var item = Spawn(coin, source.Position + Vector3.right);
            collector.ProcessDrops(10f);
            Assert.That(item.transform.position.x, Is.EqualTo(21f));
            Assert.That(item.gameObject.activeSelf, Is.True);
            Assert.That(item.IsInitialized, Is.True);
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(drops.PooledCount, Is.Zero);
            Assert.That(wallet.Balance, Is.Zero);
            camera.transform.position = new Vector3(20f, 0f, -10f);
            collector.ProcessDrops(10f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.PooledCount, Is.EqualTo(1));
        }

        [Test]
        public void ScreenSleep_InsideViewMoves_ButOutsideViewSkipsEvenInsideMagnet()
        {
            ConfigureSleep();
            source.transform.position = new Vector3(5f, 0f, 0f);
            var inside = Spawn(coin, new Vector3(4f, 0f, 0f));
            var outside = Spawn(coin, new Vector3(6f, 0f, 0f));
            collector.ProcessDrops(0.25f);
            Assert.That(inside.transform.position.x, Is.EqualTo(4.25f));
            Assert.That(outside.transform.position.x, Is.EqualTo(6f));
        }

        [Test]
        public void ScreenSleep_MarginIncludesNearbyOffscreenOrigin()
        {
            ConfigureSleep();
            Set(collector, "sleepMargin", 1f);
            source.transform.position = new Vector3(6f, 0f, 0f);
            var awake = Spawn(coin, new Vector3(5.5f, 0f, 0f));
            var asleep = Spawn(coin, new Vector3(6.5f, 0f, 0f));
            collector.ProcessDrops(0.25f);
            Assert.That(awake.transform.position.x, Is.EqualTo(5.75f));
            Assert.That(asleep.transform.position.x, Is.EqualTo(6.5f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ScreenSleep_MissingOrDisabledCameraFallsBackToCollection(bool disabled)
        {
            var camera = ConfigureSleep();
            if (disabled) camera.enabled = false;
            else Set(collector, "sleepCamera", null);
            source.transform.position = new Vector3(20f, 0f, 0f);
            Spawn(coin, source.Position);
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void ScreenSleep_InvalidMarginFallsBackWithoutLosingReward(float margin)
        {
            ConfigureSleep();
            Set(collector, "sleepMargin", margin);
            source.transform.position = new Vector3(20f, 0f, 0f);
            Spawn(coin, source.Position);
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [Test]
        public void ScreenSleep_ResetAndPoolReuseDoNotRetainSleepingState()
        {
            ConfigureSleep();
            var old = Spawn(coin, new Vector3(20f, 0f, 0f));
            collector.ProcessDrops(1f);
            drops.enabled = false;
            drops.ResetForNewRun();
            Assert.That(drops.Count, Is.Zero);
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            drops.enabled = true;
            Assert.That(Spawn(coin, Vector3.zero), Is.SameAs(old));
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [Test]
        public void ScreenSleep_WakeStillHonorsSoulPauseAndPotionRules()
        {
            var camera = ConfigureSleep();
            source.transform.position = new Vector3(20f, 0f, 0f);
            Spawn(coin, source.Position);
            var healing = Spawn(potion, source.Position + Vector3.right);
            collector.ProcessDrops(1f);
            camera.transform.position = new Vector3(20f, 0f, -10f);
            source.Allowed = false;
            collector.ProcessDrops(1f);
            source.Allowed = true;
            Time.timeScale = 0f;
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(drops.Count, Is.EqualTo(2));
            Time.timeScale = 1f;
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(healing.transform.position, Is.EqualTo(new Vector3(21f, 0f, 0f)));
            Assert.That(drops.Count, Is.EqualTo(1));
        }

        [Test]
        public void ScreenSleep_PerspectiveCameraAlsoWakesAfterMoving()
        {
            var camera = ConfigureSleep();
            camera.orthographic = false;
            camera.fieldOfView = 60f;
            source.transform.position = new Vector3(20f, 0f, 0f);
            Spawn(coin, source.Position);
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.Zero);
            camera.transform.position = new Vector3(20f, 0f, -10f);
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [Test]
        public void ScreenSleep_OtherCameraDoesNotWake_AndZoomedViewDoes()
        {
            var camera = ConfigureSleep();
            var other = Keep(new GameObject("UnrelatedCamera")).AddComponent<Camera>();
            other.transform.position = new Vector3(20f, 0f, -10f);
            source.transform.position = new Vector3(20f, 0f, 0f);
            Spawn(coin, source.Position);
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.Zero);
            camera.orthographicSize = 25f;
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [Test]
        public void ScreenSleep_CameraLeavesMidFlightThenReturnsWithoutLosingReward()
        {
            var camera = ConfigureSleep();
            var item = Spawn(coin, Vector3.right);
            collector.ProcessDrops(0.25f);
            camera.transform.position = new Vector3(20f, 0f, -10f);
            collector.ProcessDrops(10f);
            Assert.That(item.transform.position.x, Is.EqualTo(0.75f));
            Assert.That(wallet.Balance, Is.Zero);
            camera.transform.position = new Vector3(0f, 0f, -10f);
            collector.ProcessDrops(10f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        private TestPotionReceiver ConfigurePotion(DropCollector target = null)
        {
            var receiver = Keep(new GameObject("PotionReceiver")).AddComponent<TestPotionReceiver>();
            Set(target == null ? collector : target, "potionReceiver", receiver);
            return receiver;
        }

        [Test]
        public void Potion_AcceptedRequestUsesSnapshotAndReturnsToPoolOnce()
        {
            var receiver = ConfigurePotion();
            var item = Spawn(potion, new Vector3(1f, 0f, 4f));
            Set(potion, "amount", 99);
            collector.ProcessDrops(0.5f);
            Assert.That(item.transform.position, Is.EqualTo(new Vector3(0.5f, 0f, 4f)));
            Assert.That(receiver.Calls, Is.Zero);
            collector.ProcessDrops(1f);
            collector.ProcessDrops(1f);
            Assert.That(receiver.Recovered, Is.EqualTo(3));
            Assert.That(receiver.Calls, Is.EqualTo(1));
            Assert.That(drops.Count, Is.Zero);
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            Assert.That(item.gameObject.activeSelf, Is.False);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void Potion_RejectionPreservesRewardUntilReceiverAccepts()
        {
            var receiver = ConfigurePotion();
            receiver.Accept = false;
            var item = Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(receiver.Recovered, Is.Zero);
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(item.IsInitialized, Is.True);
            receiver.Accept = true;
            collector.ProcessDrops(1f);
            Assert.That(receiver.Recovered, Is.EqualTo(3));
            Assert.That(drops.Count, Is.Zero);
        }

        [Test]
        public void Potion_DisabledReceiverDoesNotMoveOrRequest()
        {
            var receiver = ConfigurePotion();
            var item = Spawn(potion, Vector3.right);
            receiver.enabled = false;
            collector.ProcessDrops(10f);
            Assert.That(item.transform.position, Is.EqualTo(Vector3.right));
            Assert.That(receiver.Calls, Is.Zero);
            receiver.enabled = true;
            receiver.gameObject.SetActive(false);
            collector.ProcessDrops(10f);
            Assert.That(receiver.Calls, Is.Zero);
        }

        [Test]
        public void Potion_SoulAndPausePreserveUntilBodyPlayReturns()
        {
            var receiver = ConfigurePotion();
            Spawn(potion, Vector3.zero);
            source.Allowed = false;
            collector.ProcessDrops(1f);
            source.Allowed = true;
            Time.timeScale = 0f;
            collector.ProcessDrops(1f);
            Assert.That(receiver.Calls, Is.Zero);
            Time.timeScale = 1f;
            collector.ProcessDrops(1f);
            Assert.That(receiver.Recovered, Is.EqualTo(3));
        }

        [Test]
        public void Potion_ReentryCannotRecoverSameRewardTwice()
        {
            var receiver = ConfigurePotion();
            var other = Keep(new GameObject("OtherCollector")).AddComponent<DropCollector>();
            Configure(other);
            Set(other, "potionReceiver", receiver);
            Spawn(potion, Vector3.zero);
            receiver.OnRequest = () => { collector.ProcessDrops(1f); other.ProcessDrops(1f); };
            collector.ProcessDrops(1f);
            Assert.That(receiver.Recovered, Is.EqualTo(3));
            Assert.That(receiver.Calls, Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Potion_ResetDuringRequestDoesNotRetireNewReward(bool accepted)
        {
            var receiver = ConfigurePotion();
            receiver.Accept = accepted;
            var first = Spawn(potion, Vector3.zero);
            DropItem next = null;
            receiver.OnRequest = () =>
            {
                drops.ResetForNewRun();
                next = Spawn(potion, Vector3.zero);
            };
            collector.ProcessDrops(1f);
            Assert.That(next, Is.Not.SameAs(first));
            Assert.That(next.IsInitialized, Is.True);
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            Assert.That(receiver.Calls, Is.EqualTo(1));
            receiver.OnRequest = null;
            receiver.Accept = true;
            collector.ProcessDrops(1f);
            Assert.That(receiver.Calls, Is.EqualTo(2));
        }

        [Test]
        public void Potion_ThrowingRequestRetiresIndeterminateRewardAndClearsProcessing()
        {
            var receiver = ConfigurePotion();
            Spawn(potion, Vector3.zero);
            receiver.OnRequest = () => throw new InvalidOperationException("Recovery listener failed");
            Assert.Throws<InvalidOperationException>(() => collector.ProcessDrops(1f));
            Assert.That(drops.Count, Is.Zero);
            receiver.OnRequest = null;
            Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(receiver.Calls, Is.EqualTo(2));
        }

        [Test]
        public void Potion_RecoveryStateChangeStopsRemainingRewards()
        {
            var receiver = ConfigurePotion();
            Spawn(potion, Vector3.zero);
            Spawn(coin, Vector3.zero);
            receiver.OnRequest = () => source.Allowed = false;
            collector.ProcessDrops(1f);
            Assert.That(receiver.Calls, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(drops.Count, Is.EqualTo(1));
        }

        [Test]
        public void Potion_ScreenSleepPreservesAndCameraReturnResumesRequest()
        {
            var receiver = ConfigurePotion();
            var camera = ConfigureSleep();
            source.transform.position = new Vector3(20f, 0f, 0f);
            var item = Spawn(potion, source.Position);
            collector.ProcessDrops(1f);
            Assert.That(receiver.Calls, Is.Zero);
            Assert.That(item.IsInitialized, Is.True);
            camera.transform.position = new Vector3(20f, 0f, -10f);
            collector.ProcessDrops(1f);
            Assert.That(receiver.Recovered, Is.EqualTo(3));
        }

        private static float Alpha(DropItem item) => item.GetComponent<SpriteRenderer>().color.a;

        [Test]
        public void Potion_SpawnStartsFadeAndDisappearsAfterTenSeconds()
        {
            // No receiver or collection attempt: expiry belongs to the spawn, not rejection.
            var item = Spawn(potion, Vector3.right * 100f);
            var retainedCoin = Spawn(coin, Vector3.right * 100f);
            Assert.That(item.IsFading, Is.True);
            Assert.That(retainedCoin.IsFading, Is.False);
            Assert.That(Alpha(item), Is.EqualTo(1f).Within(1e-4f));
            drops.AdvanceFading(2.5f);
            Assert.That(Alpha(item), Is.EqualTo(0.75f).Within(1e-4f));
            drops.AdvanceFading(2.5f);
            Assert.That(Alpha(item), Is.EqualTo(0.5f).Within(1e-4f));
            drops.AdvanceFading(4.9f);
            Assert.That(Alpha(item), Is.EqualTo(0.01f).Within(1e-3f));
            Assert.That(drops.Count, Is.EqualTo(2));
            drops.AdvanceFading(0.1f);
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            Assert.That(item.gameObject.activeSelf, Is.False);
            Assert.That(retainedCoin.IsInitialized, Is.True);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void Potion_FadeStartsOnceAndRepeatedRefusalDoesNotRestartIt()
        {
            var receiver = ConfigurePotion();
            receiver.Accept = false;
            var item = Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            drops.AdvanceFading(5f);
            collector.ProcessDrops(1f);
            collector.ProcessDrops(1f);
            Assert.That(receiver.Calls, Is.EqualTo(3));
            Assert.That(Alpha(item), Is.EqualTo(0.5f).Within(1e-4f));
            drops.AdvanceFading(5f);
            Assert.That(drops.Count, Is.Zero);
        }

        [Test]
        public void Potion_FadingPotionIsStillCollectedWhenReceiverAcceptsLater()
        {
            var receiver = ConfigurePotion();
            receiver.Accept = false;
            var item = Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            drops.AdvanceFading(4f);
            receiver.Accept = true;
            collector.ProcessDrops(1f);
            Assert.That(receiver.Recovered, Is.EqualTo(3));
            Assert.That(drops.Count, Is.Zero);
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            drops.AdvanceFading(20f);
            var reused = Spawn(potion, Vector3.zero);
            Assert.That(reused, Is.SameAs(item));
            Assert.That(reused.IsFading, Is.True);
            Assert.That(Alpha(reused), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Potion_ResetClearsFadeAndPooledReuseIsOpaque()
        {
            var receiver = ConfigurePotion();
            receiver.Accept = false;
            var item = Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            drops.AdvanceFading(7f);
            drops.ResetForNewRun();
            Assert.That(drops.Count, Is.Zero);
            var reused = Spawn(potion, Vector3.zero);
            Assert.That(reused, Is.SameAs(item));
            Assert.That(reused.IsFading, Is.True);
            Assert.That(Alpha(reused), Is.EqualTo(1f).Within(1e-4f));
            drops.AdvanceFading(3f);
            Assert.That(Alpha(reused), Is.EqualTo(0.7f).Within(1e-4f));
            Assert.That(drops.Count, Is.EqualTo(1));
            drops.AdvanceFading(7f);
            Assert.That(drops.Count, Is.Zero);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Potion_InvalidFadeTimeChangesNothing(float delta)
        {
            var receiver = ConfigurePotion();
            receiver.Accept = false;
            var item = Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            drops.AdvanceFading(delta);
            Assert.That(Alpha(item), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(drops.Count, Is.EqualTo(1));
        }

        private Camera ConfigureSleep()
        {
            var camera = Keep(new GameObject("SleepCamera")).AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.aspect = 1f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            Set(collector, "sleepCamera", camera);
            return camera;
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
