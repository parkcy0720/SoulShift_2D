#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// #627 보스 상자 보상: 열면 코인·HP가 플레이어에게 바로 들어가고 바닥에는 아무것도 생기지 않는다.
    /// 환경 공격 선택 흐름(SelectionRequested·보류·완료)과 한 번만 지급은 그대로다. Core 타입은 리플렉션으로 쓴다.
    /// </summary>
    public sealed class BossChestImmediateRewardPlayModeTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string DropSystemPrefab = "Assets/_Project/Prefabs/Drops/DropSystem.prefab";
        private const float Epsilon = 1e-3f;

        // 설정 에셋의 1차 사양과 같다: 코인 10×10=100, 회복 30.
        private static readonly BossChestTier Tier1 = new BossChestTier(0, 10, 10, 30);

        private readonly List<Object> created = new List<Object>();
        private float priorScale;
        private Component flow;
        private Component player;
        private CoinWallet wallet;
        private DropSystem drops;

        [SetUp]
        public void SetUp()
        {
            priorScale = Time.timeScale;
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            player = null; wallet = null; drops = null; flow = null;
            Time.timeScale = priorScale;
        }

        private static Type CoreType(string name)
        {
            var type = Type.GetType(name + ", Assembly-CSharp");
            Assert.IsNotNull(type, name);
            return type;
        }

        private static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);

        private float Hp => (float)player.GetType().GetProperty("CurrentHp").GetValue(player);
        private float MaxHp => (float)player.GetType().GetProperty("MaxHp").GetValue(player);

        /// <summary>실제 Player를 육체 상태로 세우고 HP를 damage만큼 깎는다. 지갑·DropSystem도 하나씩 둔다.</summary>
        private IEnumerator BuildWorld(float damage, bool withWallet = true)
        {
            var flowObject = new GameObject("Immediate Flow");
            created.Add(flowObject);
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            Call(flow, "StartGame");

            var setup = new GameObject("Immediate Setup");
            setup.SetActive(false);
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), setup.transform);
            instance.transform.position = new Vector3(80f, 80f);
            instance.transform.SetParent(null);
            Object.DestroyImmediate(setup);
            created.Add(instance);
            player = instance.GetComponent(CoreType("SoulShift.Player.PlayerStateController"));
            yield return null;

            var knight = AssetDatabase.FindAssets("t:BodyDefinition").Select(g => AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(g)))
                .First(b => (string)b.GetType().GetProperty("Id").GetValue(b) == "knight");
            Assert.IsTrue((bool)Call(player, "EnterBody", knight));
            yield return null;
            if (damage > 0f) Assert.IsTrue((bool)Call(player, "TakeDamage", damage), "시험 준비: HP를 깎는다");

            if (withWallet)
            {
                var walletObject = new GameObject("Immediate Wallet");
                created.Add(walletObject);
                wallet = walletObject.AddComponent<CoinWallet>();
            }

            var dropObject = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DropSystemPrefab));
            created.Add(dropObject);
            drops = dropObject.GetComponent<DropSystem>();
        }

        private IBossChestRewardSpawner NewAdapter()
        {
            var type = CoreType("SoulShift.Bosses.ImmediateBossChestRewardSpawner");
            return (IBossChestRewardSpawner)type.GetConstructors().Single().Invoke(new object[] { null, null });
        }

        private Component MakeChest(IBossChestRewardSpawner rewards)
        {
            var go = new GameObject("TestBossChest");
            created.Add(go);
            go.transform.position = new Vector3(80f, 81f);
            go.AddComponent<BoxCollider2D>().isTrigger = true;
            var chest = go.AddComponent(CoreType("SoulShift.Bosses.BossChest"));
            chest.GetType().GetMethod("Initialize").Invoke(chest, new object[] { 0, Tier1, rewards });
            return chest;
        }

        private static bool Open(Component chest) => (bool)chest.GetType().GetMethod("TryOpen").Invoke(chest, null);
        private static bool CanOpen(Component chest) => (bool)chest.GetType().GetProperty("CanOpen").GetValue(chest);
        private static bool IsOpened(Component chest) => (bool)chest.GetType().GetProperty("IsOpened").GetValue(chest);

        private sealed class Counter
        {
            public int Count;
            public void On<A>(A a) => Count++;
            public void On<A, B>(A a, B b) => Count++;
        }

        private static Counter Subscribe(Component chest, string eventName)
        {
            var counter = new Counter();
            var ev = chest.GetType().GetEvent(eventName);
            var args = ev.EventHandlerType.GetGenericArguments();
            var method = typeof(Counter).GetMethods().First(m => m.Name == "On" && m.GetGenericArguments().Length == args.Length).MakeGenericMethod(args);
            ev.AddEventHandler(chest, Delegate.CreateDelegate(ev.EventHandlerType, counter, method));
            return counter;
        }

        private static int WorldPickups() => Object.FindObjectsByType<DropItem>(FindObjectsSortMode.None).Count(i => i.IsInitialized);

        [UnityTest]
        public IEnumerator ChestReward_HealsWhileSelectionIsPaused_OnlyOnce()
        {
            yield return BuildWorld(50f);
            var before = Hp;
            var selection = Enum.Parse(CoreType("SoulShift.Core.PauseReason"), "Selection");
            Assert.IsTrue((bool)Call(flow, "Pause", selection));

            var rewards = NewAdapter();
            var offer = new BossChestOpenInfo(0, Vector2.zero, Tier1, new BossChestRewardProgress());
            Assert.IsTrue(rewards.SpawnRewards(offer));
            Assert.IsTrue(rewards.SpawnRewards(offer));
            Assert.That(wallet.Balance, Is.EqualTo(Tier1.TotalCoins));
            Assert.That(Hp, Is.EqualTo(before + Tier1.potionHeal).Within(Epsilon));
            Assert.That(Time.timeScale, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Open_GrantsCoinsAndHealsImmediately()
        {
            yield return BuildWorld(50f);
            var before = Hp;
            Assert.AreEqual(0, wallet.Balance);
            var chest = MakeChest(NewAdapter());

            Assert.IsTrue(Open(chest));

            Assert.AreEqual(Tier1.TotalCoins, wallet.Balance, "코인이 열자마자 지갑에 들어간다");
            Assert.AreEqual(100, wallet.Balance);
            Assert.AreEqual(before + Tier1.potionHeal, Hp, Epsilon, "HP가 열자마자 회복된다");
            Assert.IsTrue(IsOpened(chest));
        }

        [UnityTest]
        public IEnumerator Open_CreatesNoWorldPickups()
        {
            yield return BuildWorld(50f);
            var chest = MakeChest(NewAdapter());

            Assert.IsTrue(Open(chest));
            yield return null;

            Assert.AreEqual(0, drops.Count, "DropSystem에 드롭이 생기지 않는다");
            Assert.AreEqual(0, WorldPickups(), "바닥에 코인·물약 픽업 오브젝트가 없다");
        }

        [UnityTest]
        public IEnumerator Open_FullHp_StillGrantsCoins_HpStaysMax()
        {
            yield return BuildWorld(0f);
            var max = MaxHp;
            Assert.AreEqual(max, Hp, Epsilon);
            var chest = MakeChest(NewAdapter());

            Assert.IsTrue(Open(chest), "회복할 HP가 없어도(Heal false) 개봉은 성공한다");

            Assert.AreEqual(100, wallet.Balance);
            Assert.AreEqual(max, Hp, Epsilon, "최대 HP를 넘지 않는다");
        }

        [UnityTest]
        public IEnumerator Chest_OpensOnlyOnce_NoSecondGrant_EvenAfterDeferredReopen()
        {
            yield return BuildWorld(50f);
            var chest = MakeChest(NewAdapter());
            var selection = Subscribe(chest, "SelectionRequested");
            var opened = Subscribe(chest, "Opened");

            Assert.IsTrue(Open(chest));
            var hpAfter = Hp;
            Assert.AreEqual(100, wallet.Balance);

            Assert.IsFalse(Open(chest), "선택창이 열려 있는 동안은 다시 열 수 없다");
            Assert.AreEqual(100, wallet.Balance);

            chest.GetType().GetMethod("DeferSelection").Invoke(chest, null);
            Assert.IsTrue(Open(chest), "보류한 상자는 다시 열려 선택창만 다시 뜬다");
            Assert.AreEqual(100, wallet.Balance, "재개봉에서 코인이 또 들어가지 않는다");
            Assert.AreEqual(hpAfter, Hp, Epsilon, "재개봉에서 HP가 또 회복되지 않는다");
            Assert.AreEqual(1, opened.Count, "Opened는 한 번");
            Assert.AreEqual(2, selection.Count);

            chest.GetType().GetMethod("CompleteSelection").Invoke(chest, null);
            Assert.IsFalse(Open(chest), "선택이 끝나면 더는 열리지 않는다");
            Assert.AreEqual(100, wallet.Balance);
        }

        [UnityTest]
        public IEnumerator EnvironmentAttackSelectionFlow_IsUnchanged()
        {
            yield return BuildWorld(50f);
            var chest = MakeChest(NewAdapter());
            var selection = Subscribe(chest, "SelectionRequested");

            Assert.IsTrue(CanOpen(chest));
            Assert.IsTrue(Open(chest));
            Assert.AreEqual(1, selection.Count, "개봉 한 번에 선택창 요청 한 번");
            Assert.IsTrue((bool)chest.GetType().GetProperty("IsSelectionActive").GetValue(chest), "선택창이 열린 동안 잠긴다");
            Assert.IsFalse(CanOpen(chest));

            chest.GetType().GetMethod("DeferSelection").Invoke(chest, null);
            Assert.IsTrue(CanOpen(chest), "미룬 선택은 다시 열 수 있다(§18.2)");

            chest.GetType().GetMethod("CompleteSelection").Invoke(chest, null);
            Assert.IsFalse(CanOpen(chest));
            Assert.IsTrue((bool)chest.GetType().GetProperty("IsConsumed").GetValue(chest));
        }

        [UnityTest]
        public IEnumerator NoWallet_OpenFails_ThenRetryGrantsCoinsOnce_HealNotDuplicated()
        {
            yield return BuildWorld(50f, withWallet: false);
            var before = Hp;
            var chest = MakeChest(NewAdapter());

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("CoinWallet이 없어"));
            Assert.IsFalse(Open(chest), "지갑이 없으면 지급 완료로 기록하지 않는다");
            Assert.IsFalse(IsOpened(chest));
            Assert.IsTrue(CanOpen(chest));
            Assert.AreEqual(before + Tier1.potionHeal, Hp, Epsilon, "HP는 이미 회복됐다");

            var walletObject = new GameObject("Late Wallet");
            created.Add(walletObject);
            wallet = walletObject.AddComponent<CoinWallet>();

            Assert.IsTrue(Open(chest), "준비된 뒤 다시 열면 이어서 지급한다");
            Assert.AreEqual(100, wallet.Balance);
            Assert.AreEqual(before + Tier1.potionHeal, Hp, Epsilon, "재시도에서 HP가 중복 회복되지 않는다");
        }

        [UnityTest]
        public IEnumerator AdapterWithProgressAlreadyDone_AddsNothing()
        {
            yield return BuildWorld(50f);
            var before = Hp;
            var adapter = NewAdapter();
            var progress = new BossChestRewardProgress { CoinsSpawned = Tier1.coinCount, PotionSpawned = true };

            Assert.IsTrue(adapter.SpawnRewards(new BossChestOpenInfo(0, Vector2.zero, Tier1, progress)));

            Assert.AreEqual(0, wallet.Balance);
            Assert.AreEqual(before, Hp, Epsilon);
        }

        private sealed class SessionCatcher
        {
            public BossChestRewardSession Session;
            public void On(object chest, BossChestRewardSession session) => Session = session;
        }

        private static SessionCatcher Catch(Component chest)
        {
            var catcher = new SessionCatcher();
            var ev = chest.GetType().GetEvent("RewardOffered");
            ev.AddEventHandler(chest, Delegate.CreateDelegate(ev.EventHandlerType, catcher, typeof(SessionCatcher).GetMethod("On")));
            return catcher;
        }

        private object SelectionReason() => Enum.Parse(CoreType("SoulShift.Core.PauseReason"), "Selection");

        [UnityTest]
        public IEnumerator ConfirmDuringSelectionPause_GrantsHpAndCoinsOnFirstConfirm()
        {
            yield return BuildWorld(50f);
            var before = Hp;
            var chest = MakeChest(NewAdapter());
            var catcher = Catch(chest);
            Assert.IsTrue(Open(chest));
            Assert.IsNotNull(catcher.Session);

            Assert.IsTrue((bool)Call(flow, "Pause", SelectionReason()));
            Assert.AreEqual(BossChestConfirmResult.Claimed, catcher.Session.Confirm());
            Assert.AreEqual(before + Tier1.potionHeal, Hp, Epsilon);
            Assert.AreEqual(100, wallet.Balance);
            Assert.AreEqual(BossChestConfirmResult.AlreadyClaimed, catcher.Session.Confirm());
            Assert.AreEqual(before + Tier1.potionHeal, Hp, Epsilon);
            Assert.AreEqual(100, wallet.Balance);
        }

        [UnityTest]
        public IEnumerator ConfirmWhilePlaying_HealApplied_AndMatchesRecord()
        {
            yield return BuildWorld(50f);
            var before = Hp;
            var chest = MakeChest(NewAdapter());
            var catcher = Catch(chest);
            Assert.IsTrue(Open(chest));

            Assert.AreEqual(BossChestConfirmResult.Claimed, catcher.Session.Confirm());
            Assert.AreEqual(before + Tier1.potionHeal, Hp, Epsilon);
        }

        [UnityTest]
        public IEnumerator AdapterAtFullHp_RecordsPotionDone_NotRetried()
        {
            yield return BuildWorld(0f);
            var adapter = NewAdapter();
            var progress = new BossChestRewardProgress();

            Assert.IsTrue(adapter.SpawnRewards(new BossChestOpenInfo(0, Vector2.zero, Tier1, progress)), "최대 HP라 회복할 게 없어도 완료");
            Assert.IsTrue(progress.PotionSpawned);
        }
    }
}
#endif
