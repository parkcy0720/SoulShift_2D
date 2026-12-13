#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    // A's real HP policy is deliberately not implemented by this test-only receiver.
    public sealed class DropIntegrationPotionProbe : PotionReceiver
    {
        public bool Accept;
        public int Calls;
        public int Requested;
        public override bool TryReceivePotion(int amount)
        {
            Calls++;
            Requested += amount;
            return Accept;
        }
    }

    public sealed class ProductionDropCollectionTests
    {
        private const string Data = "Assets/_Project/Data/Drops/";
        private readonly List<GameObject> objects = new List<GameObject>();
        private Component flow, player;
        private DropCollectionSource source;
        private DropCollector collector;
        private DropSystem drops;
        private CoinWallet wallet;
        private DropDefinition coin, potion;
        private DropSettings settings;
        private float previousScale;

        [SetUp]
        public void Setup()
        {
            previousScale = Time.timeScale;
            flow = New("ProductionDropFlow").AddComponent(GameType("SoulShift.Core.GameFlow"));
            var owner = New("ProductionDropPlayer");
            LogAssert.Expect(LogType.Error, "ProductionDropPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            source = (DropCollectionSource)owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerDropCollectionSource"));
            Set(source, "gameFlow", flow);
            player = owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            wallet = owner.AddComponent<CoinWallet>();
            collector = owner.AddComponent<DropCollector>();
            var prefab = Load<GameObject>("Assets/_Project/Prefabs/Drops/DropSystem.prefab");
            var instance = Object.Instantiate(prefab);
            objects.Add(instance);
            drops = instance.GetComponent<DropSystem>();
            Set(collector, "drops", drops);
            Set(collector, "wallet", wallet);
            Set(collector, "source", source);
            // Test fixture values only; these are not approved production balance values.
            Set(collector, "magnetRadius", 3f);
            Set(collector, "magnetSpeed", 1f);
            Set(collector, "pickupRadius", 0.1f);
            coin = Load<DropDefinition>(Data + "Drop_Coin.asset");
            potion = Load<DropDefinition>(Data + "Drop_Potion.asset");
            settings = Load<DropSettings>(Data + "DropSettings_MobShadowA.asset");
            var resetObject = New("ProductionDropReset");
            resetObject.SetActive(false);
            var reset = resetObject.AddComponent(GameType("SoulShift.Core.RunInventoryReset"));
            Set(reset, "gameFlow", flow);
            Set(reset, "wallet", wallet);
            Set(reset, "drops", drops);
            resetObject.SetActive(true);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            Assert.That(collector.IsConfigured, Is.True);
        }

        [TearDown]
        public void Teardown()
        {
            for (var i = objects.Count - 1; i >= 0; i--)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Time.timeScale = previousScale;
        }

        private static readonly string[] ElitePrefabs = { "Mob_ShadowA", "Enemy_Warrior" };

        [UnityTest]
        public IEnumerator EliteDeathDropsOnePouchAtDeathPositionAndExistingCollectorPaysIt(
            [ValueSource(nameof(ElitePrefabs))] string enemyName)
        {
            var prefab = Load<GameObject>($"Assets/_Project/Prefabs/Enemies/{enemyName}.prefab");
            var position = source.Position + Vector3.right;
            var normal = Object.Instantiate(prefab, position, Quaternion.identity);
            var elite = Object.Instantiate(prefab, position, Quaternion.identity);
            objects.Add(normal);
            objects.Add(elite);
            var healthType = Type.GetType("SoulShift.Enemies.EnemyHealth, SoulShift.Enemies", true);
            var normalHealth = (IDamageable)normal.GetComponent(healthType);
            var eliteHealth = (IDamageable)elite.GetComponent(healthType);
            yield return null;

            var eliteType = GameType("SoulShift.Mobs.MobElite");
            Assert.That(eliteType.GetMethod("MakeElite").Invoke(null, new object[] { elite }), Is.True);
            var pouch = Resources.Load<DropDefinition>("Drop_EliteCoinPouch");
            Assert.That(pouch.Sprite, Is.Not.Null);
            Assert.That(pouch.Sprite.name, Does.StartWith("EliteCoinBag_"));
            Assert.That(pouch.VisualAnimator.animationClips[0].name, Is.EqualTo("EliteCoinBag_Sparkle"));

            Assert.That(normalHealth.TryTakeDamage(new DamageInfo(10000f)), Is.True);
            var deathPosition = elite.transform.position;
            Assert.That(eliteHealth.TryTakeDamage(new DamageInfo(10000f)), Is.True);
            Assert.That(eliteHealth.TryTakeDamage(new DamageInfo(10000f)), Is.False);

            var pouchCount = 0;
            foreach (var drop in drops.GetComponentsInChildren<DropItem>())
            {
                if (drop.GetComponent<SpriteRenderer>().sprite != pouch.Sprite) continue;
                pouchCount++;
                Assert.That(drop.Amount, Is.EqualTo(pouch.Amount));
                Assert.That(drop.transform.position, Is.EqualTo(deathPosition));
                Assert.That(drop.GetComponent<Animator>().runtimeAnimatorController, Is.SameAs(pouch.VisualAnimator));
            }
            Assert.That(pouchCount, Is.EqualTo(1));
            collector.ProcessDrops(10f);
            var regularCoins = enemyName == "Mob_ShadowA" ? 2 * coin.Amount : 0;
            Assert.That(wallet.Balance, Is.EqualTo(regularCoins + pouch.Amount));
            var reused = Spawn(coin, position);
            Assert.That(reused.GetComponent<SpriteRenderer>().sprite, Is.SameAs(coin.Sprite));
            if (enemyName == "Enemy_Warrior")
                Assert.That(reused.GetComponent<Animator>().enabled, Is.False, "A reused pouch stops animating as a regular coin.");
        }

        [Test]
        public void SoulCollectsCoinWhileStationaryPotionFadesAndExpires()
        {
            var receiver = source.gameObject.AddComponent<DropIntegrationPotionProbe>();
            receiver.Accept = true;
            Set(collector, "potionReceiver", receiver);
            var item = Spawn(coin, Vector3.right);
            var retained = Spawn(potion, Vector3.right);
            var notifications = 0;
            drops.Collected += _ => notifications++;
            Assert.That(source.CanCollect, Is.True);
            Assert.That(source.CanCollectPotion, Is.False);
            for (var second = 0; second < 9; second++)
            {
                collector.ProcessDrops(1f);
                drops.AdvanceFading(1f);
            }
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(retained.IsInitialized, Is.True);
            Assert.That(retained.transform.position, Is.EqualTo(Vector3.right));
            Assert.That(receiver.Calls, Is.Zero);
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(retained.IsFading, Is.True);
            Assert.That(retained.GetComponent<SpriteRenderer>().color.a, Is.EqualTo(0.1f).Within(1e-4f));
            drops.AdvanceFading(1f);
            Assert.That(retained.IsInitialized, Is.False);
            Assert.That(receiver.Calls, Is.Zero);
            Assert.That(notifications, Is.EqualTo(1));
        }

        [Test]
        public void BodyMovesCoinToWalletAndKeepsUnwiredPotion()
        {
            EnterBody();
            var item = Spawn(coin, new Vector3(2, 0, 4));
            var retained = Spawn(potion, Vector3.right);
            var notifications = new List<DropCollectionSnapshot>();
            drops.Collected += notifications.Add;
            collector.ProcessDrops(0.5f);
            Assert.That(item.transform.position, Is.EqualTo(new Vector3(1.5f, 0, 4)));
            collector.ProcessDrops(2f);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(item.gameObject.activeSelf, Is.False);
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            Assert.That(retained.IsInitialized, Is.True);
            Assert.That(retained.transform.position, Is.EqualTo(Vector3.right));
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(notifications.Count, Is.EqualTo(1));
            collector.ProcessDrops(10f);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
            Assert.That(notifications.Count, Is.EqualTo(1));
        }

        [Test]
        public void BodyToSoulContinuesInFlightCoinCollection()
        {
            EnterBody();
            var item = Spawn(coin, Vector3.right * 2);
            collector.ProcessDrops(0.5f);
            Assert.That(item.transform.position.x, Is.EqualTo(1.5f));
            Assert.That((bool)Call(player, "LeaveBody", EnumValue("SoulShift.Player.BodyLeaveReason", "Voluntary")), Is.True);
            collector.ProcessDrops(900f);
            Assert.That(source.CanCollect, Is.True);
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
            Assert.That(drops.Count, Is.Zero);
        }

        [Test]
        public void SelectionAndMenuPauseBothMustEndBeforePickupResumes()
        {
            var item = Spawn(coin, Vector3.zero);
            var selection = EnumValue("SoulShift.Core.PauseReason", "Selection");
            var menu = EnumValue("SoulShift.Core.PauseReason", "Menu");
            Assert.That((bool)Call(flow, "Pause", selection), Is.True);
            Assert.That((bool)Call(flow, "Pause", menu), Is.True);
            collector.ProcessDrops(10f);
            Assert.That(source.CanCollect, Is.False);
            Assert.That(item.IsInitialized, Is.True);
            Assert.That((bool)Call(flow, "Resume", selection), Is.True);
            collector.ProcessDrops(10f);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(source.CanCollect, Is.False);
            Assert.That((bool)Call(flow, "Resume", menu), Is.True);
            collector.ProcessDrops(0.1f);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
        }

        [TestCase("GameOver")]
        [TestCase("Clear")]
        public void EndedRunDoesNotCollectOverlappingRewards(string endCommand)
        {
            var item = Spawn(coin, Vector3.zero);
            Assert.That((bool)Call(flow, endCommand), Is.True);
            collector.ProcessDrops(900f);
            Assert.That(source.CanCollect, Is.False);
            Assert.That(item.IsInitialized, Is.True);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void HpZeroReturnsToSoulAndCoinCollectionContinues()
        {
            EnterBody();
            var item = Spawn(coin, Vector3.zero);
            var observed = false;
            Action onDeath = () =>
            {
                observed = true;
                // #620: HP 0이면 게임 오버가 아니라 영혼으로 돌아가므로 게임은 계속 진행 중이다.
                Assert.That((bool)flow.GetType().GetProperty("IsPlaying").GetValue(flow), Is.True);
            };
            var death = player.GetType().GetEvent("BodyDied");
            death.AddEventHandler(player, onDeath);
            try { Assert.That((bool)Call(player, "TakeDamage", 100000f), Is.True); }
            finally { death.RemoveEventHandler(player, onDeath); }
            Assert.That(observed, Is.True);
            Assert.That(player.GetType().GetProperty("Form").GetValue(player).ToString(), Is.EqualTo("Soul"));
            // 영혼은 코인을 계속 모을 수 있다(영혼도 시전·수집, 2026-11-02 확정).
            Assert.That(source.CanCollect, Is.True);
            collector.ProcessDrops(1f);
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
        }

        [Test]
        public void CameraSleepPreservesOffscreenRewardAndCameraReturnWakesIt()
        {
            EnterBody();
            source.transform.position = Vector3.right * 50;
            Set(collector, "magnetRadius", 100f);
            var camera = New("ProductionDropCamera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.aspect = 1f;
            Set(collector, "sleepCamera", camera);
            var item = Spawn(coin, Vector3.right * 50);
            for (var second = 0; second < 9; second++) collector.ProcessDrops(1f);
            Assert.That(item.IsInitialized, Is.True);
            Assert.That(item.transform.position, Is.EqualTo(Vector3.right * 50));
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(wallet.Balance, Is.Zero);
            camera.transform.position = new Vector3(50, 0, -10);
            collector.ProcessDrops(0.1f);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
            Assert.That(drops.Count, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NewRunRetiresDropsAndWalletEvenWhenDisabledThenReusesPool(bool disable)
        {
            EnterBody();
            var coinItem = Spawn(coin, Vector3.right);
            var potionItem = Spawn(potion, Vector3.right);
            Assert.That(wallet.TryAdd(7), Is.True);
            drops.enabled = !disable;
            collector.enabled = !disable;
            Assert.That((bool)Call(flow, "GameOver"), Is.True);
            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            Assert.That(drops.Count, Is.Zero);
            Assert.That(drops.PooledCount, Is.EqualTo(2));
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(coinItem.IsInitialized || potionItem.IsInitialized, Is.False);
            drops.enabled = true;
            collector.enabled = true;
            var reused = Spawn(coin, Vector3.zero);
            Assert.That(reused == coinItem || reused == potionItem, Is.True);
            Assert.That(reused.Kind, Is.EqualTo(DropKind.Coin));
            Assert.That(reused.Amount, Is.EqualTo(coin.Amount));
            Assert.That(reused.GetComponent<SpriteRenderer>().sprite, Is.SameAs(coin.Sprite));
            EnterBody();
            collector.ProcessDrops(0.1f);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
            Assert.That(drops.Count, Is.Zero);
        }

        [Test]
        public void RepeatedBatchesReuseConcurrentPeakWithoutAccumulatingItems()
        {
            EnterBody();
            const int batchSize = 16;
            const int batches = 60;
            var identities = new HashSet<int>();
            var notifications = 0;
            drops.Collected += _ => notifications++;
            for (var batch = 0; batch < batches; batch++)
            {
                for (var i = 0; i < batchSize; i++)
                {
                    var item = Spawn(coin, Vector3.zero);
                    if (batch == 0) identities.Add(item.GetInstanceID());
                    else Assert.That(identities.Contains(item.GetInstanceID()), Is.True);
                }
                Assert.That(drops.Count, Is.EqualTo(batchSize));
                collector.ProcessDrops(1f);
                Assert.That(drops.Count, Is.Zero);
                Assert.That(drops.PooledCount, Is.EqualTo(batchSize));
            }
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount * batchSize * batches));
            Assert.That(notifications, Is.EqualTo(batchSize * batches));
            Assert.That(drops.GetComponentsInChildren<DropItem>(true).Length, Is.EqualTo(batchSize));
        }

        [Test]
        public void WalletCallbackSoulReturnContinuesCoinsButSkipsPotion()
        {
            EnterBody();
            Spawn(coin, Vector3.zero);
            var remaining = Spawn(coin, Vector3.zero);
            var receiver = source.gameObject.AddComponent<DropIntegrationPotionProbe>();
            receiver.Accept = true;
            Set(collector, "potionReceiver", receiver);
            var retained = Spawn(potion, Vector3.right);
            wallet.Changed += () => Call(player, "LeaveBody", EnumValue("SoulShift.Player.BodyLeaveReason", "Voluntary"));
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount * 2));
            Assert.That(drops.Count, Is.EqualTo(1));
            Assert.That(remaining.IsInitialized, Is.False);
            Assert.That(source.CanCollect, Is.True);
            Assert.That(receiver.Calls, Is.Zero);
            Assert.That(retained.transform.position, Is.EqualTo(Vector3.right));
        }

        [Test]
        public void WalletCallbackNewRunSuppressesOldNotificationsAndRemainingBatch()
        {
            EnterBody();
            Spawn(coin, Vector3.zero);
            Spawn(coin, Vector3.zero);
            var notifications = 0;
            var reset = false;
            drops.Collected += _ => notifications++;
            wallet.Changed += () =>
            {
                if (reset) return;
                reset = true;
                Assert.That((bool)Call(flow, "GameOver"), Is.True);
                Assert.That((bool)Call(flow, "StartGame"), Is.True);
            };
            collector.ProcessDrops(1f);
            Assert.That(reset, Is.True);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(drops.Count, Is.Zero);
            Assert.That(drops.PooledCount, Is.EqualTo(2));
            Assert.That(notifications, Is.Zero);
        }

        [Test]
        public void PotionRequiresBodyAndExplicitReceiverAcceptance()
        {
            var receiver = source.gameObject.AddComponent<DropIntegrationPotionProbe>();
            Set(collector, "potionReceiver", receiver);
            var item = Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(receiver.Calls, Is.Zero, "Soul must never request recovery.");
            EnterBody();
            Assert.That((bool)Call(player, "TakeDamage", 1f), Is.True);
            collector.ProcessDrops(1f);
            Assert.That(receiver.Calls, Is.EqualTo(1));
            Assert.That(receiver.Requested, Is.EqualTo(potion.Amount));
            Assert.That(item.IsInitialized, Is.True, "Explicit rejection preserves the reward.");
            receiver.Accept = true;
            collector.ProcessDrops(1f);
            Assert.That(receiver.Calls, Is.EqualTo(2));
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(drops.Count, Is.Zero);
            Assert.That(wallet.Balance, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RealFramesAdvanceAndSoulPicksUpCoin()
        {
            var item = Spawn(coin, Vector3.zero);
            var frame = Time.frameCount;
            var time = Time.time;
            for (var i = 0; i < 5; i++) yield return null;
            Assert.That(Time.frameCount, Is.GreaterThan(frame));
            Assert.That(Time.time, Is.GreaterThan(time));
            // Exercise the actual Update in soul form, without entering a body.
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(drops.Count, Is.Zero);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
        }

        [TestCase(0f)]
        [TestCase(2f)]
        public void FullHpKeepsPotionStationaryAndStillCollectsCoin(float distance)
        {
            EnterBody();
            var receiver = source.gameObject.AddComponent<DropIntegrationPotionProbe>();
            receiver.Accept = true;
            Set(collector, "potionReceiver", receiver);
            var position = Vector3.right * distance;
            var retained = Spawn(potion, position);
            Spawn(coin, Vector3.right);
            Assert.That(source.CanCollectPotion, Is.False);
            for (var second = 0; second < 20; second++) collector.ProcessDrops(1f);
            Assert.That(retained.transform.position, Is.EqualTo(position));
            Assert.That(retained.IsInitialized, Is.True);
            Assert.That(receiver.Calls, Is.Zero);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
            drops.AdvanceFading(5f);
            Assert.That(retained.GetComponent<SpriteRenderer>().color.a, Is.EqualTo(0.5f).Within(1e-4f));
            drops.AdvanceFading(5f);
            Assert.That(retained.IsInitialized, Is.False);
            Assert.That(receiver.Calls, Is.Zero);
        }

        [Test]
        public void DamagedBodyCollectsPotionThroughRealReceiver()
        {
            EnterBody();
            var receiver = (PotionReceiver)source.gameObject.AddComponent(GameType("SoulShift.Player.PlayerPotionReceiver"));
            Set(collector, "potionReceiver", receiver);
            var retained = Spawn(potion, Vector3.right * 2f);
            collector.ProcessDrops(1f);
            Assert.That(retained.transform.position, Is.EqualTo(Vector3.right * 2f));
            Assert.That((bool)Call(player, "TakeDamage", 1f), Is.True);
            Assert.That(source.CanCollectPotion, Is.True);
            collector.ProcessDrops(0.5f);
            Assert.That(retained.transform.position, Is.EqualTo(Vector3.right * 1.5f));
            collector.ProcessDrops(2f);
            Assert.That(retained.IsInitialized, Is.False);
            Assert.That(source.CanCollectPotion, Is.False);
        }

        [Test]
        public void HealingToFullStopsInFlightPotionAndPreservesOtherPotions()
        {
            EnterBody();
            var receiver = (PotionReceiver)source.gameObject.AddComponent(GameType("SoulShift.Player.PlayerPotionReceiver"));
            Set(collector, "potionReceiver", receiver);
            Assert.That((bool)Call(player, "TakeDamage", 1f), Is.True);
            var retained = Spawn(potion, Vector3.right * 2f);
            collector.ProcessDrops(0.5f);
            var stoppedAt = retained.transform.position;
            Assert.That((bool)Call(player, "Heal", 1f), Is.True);
            collector.ProcessDrops(2f);
            Assert.That(retained.transform.position, Is.EqualTo(stoppedAt));
            Assert.That(retained.IsInitialized, Is.True);
            Assert.That((bool)Call(player, "TakeDamage", 1f), Is.True);
            var second = Spawn(potion, Vector3.left);
            collector.ProcessDrops(2f);
            Assert.That(retained.IsInitialized, Is.False);
            Assert.That(second.IsInitialized, Is.True);
            Assert.That(second.transform.position, Is.EqualTo(Vector3.left));
        }

        [UnityTest]
        public IEnumerator FullHpPotionPausesFadeThenExpiresOnRealFrames()
        {
            EnterBody();
            var receiver = source.gameObject.AddComponent<DropIntegrationPotionProbe>();
            receiver.Accept = true;
            Set(collector, "potionReceiver", receiver);
            Set(drops, "potionFadeSeconds", 0.2f);
            var retained = Spawn(potion, Vector3.right * 2f);
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(retained.IsInitialized, Is.True);
            Assert.That(retained.GetComponent<SpriteRenderer>().color.a, Is.EqualTo(1f));
            Assert.That(retained.transform.position, Is.EqualTo(Vector3.right * 2f));
            Time.timeScale = 1f;
            var frame = Time.frameCount;
            var deadline = Time.realtimeSinceStartup + 3f;
            while (retained.IsInitialized && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Time.frameCount, Is.GreaterThan(frame));
            Assert.That(retained.IsInitialized, Is.False);
            Assert.That(receiver.Calls, Is.Zero);
        }

        private void EnterBody(string body = "Warrior")
        {
            Assert.That((bool)Call(player, "EnterBody", Load<Object>("Assets/_Project/Data/Enemies/Body_" + body + ".asset")), Is.True);
            Assert.That(source.CanCollect, Is.True);
        }
        private DropItem Spawn(DropDefinition definition, Vector3 position)
        {
            Assert.That(drops.TrySpawn(definition, position, out var item), Is.True);
            return item;
        }
        private GameObject New(string name) { var go = new GameObject(name); objects.Add(go); return go; }
        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }
        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object EnumValue(string type, string value) => Enum.Parse(GameType(type), value);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static object Call(object target, string method, params object[] args)
        {
            foreach (var candidate in target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public))
                if (candidate.Name == method && candidate.GetParameters().Length == args.Length) return candidate.Invoke(target, args);
            throw new MissingMethodException(target.GetType().Name, method);
        }
    }
}
#endif
