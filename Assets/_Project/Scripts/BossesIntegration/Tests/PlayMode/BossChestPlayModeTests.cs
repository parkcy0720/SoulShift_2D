#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    public sealed class SpyChestRewardSpawner : IBossChestRewardSpawner
    {
        public readonly List<BossChestOpenInfo> Requests = new List<BossChestOpenInfo>();
        public bool SpawnRewards(BossChestOpenInfo info) { Requests.Add(info); return true; }
    }

    /// <summary>실제 Boss_Mid1·Mid2·Final 정의와 실제 BossDirector로 상자 생성·개봉·리셋을 확인한다(#421, Core 타입은 리플렉션).</summary>
    public sealed class BossChestPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const float TimeScale = 600f; // 보스 시각 180/480/780초(3·8·13분) → 0.3/0.8/1.3초

        private readonly List<Object> created = new List<Object>();
        private readonly Dictionary<int, GameObject> bosses = new Dictionary<int, GameObject>();
        private Component flow;
        private Component directorComponent;
        private Component spawner;
        private CoinWallet wallet;
        private SpyChestRewardSpawner spy;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            bosses.Clear();
            spy = new SpyChestRewardSpawner();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            foreach (var e in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.DestroyImmediate(e.gameObject);
            foreach (var g in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (g != null && (g.GetType().Name == "BossChestSpawner" || g.GetType().Name == "BossChest")) Object.DestroyImmediate(g.gameObject);
            }

            Time.timeScale = 1f;
        }

        private GameObject Make(string name, bool inactive = true)
        {
            var go = new GameObject(name + " (test)");
            if (inactive) go.SetActive(false);
            created.Add(go);
            return go;
        }

        private void Build(bool withSpawner = true)
        {
            var flowObject = Make("GameFlow");
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            SetField(flow, "logTransitions", false);
            flowObject.SetActive(true);

            var clockObject = Make("RunClock");
            var clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            SetField(clock, "gameFlow", flow);
            SetField(clock, "debugTimeScale", TimeScale);
            clockObject.SetActive(true);

            var defs = new List<BossDefinition>();
            foreach (var n in new[] { "Boss_Mid1", "Boss_Mid2", "Boss_Final" })
            {
                var def = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + n + ".asset");
                Assert.IsNotNull(def, n);
                defs.Add(def);
            }

            var directorObject = Make("BossDirector");
            directorComponent = directorObject.AddComponent(CoreType("SoulShift.Bosses.BossDirector"));
            SetField(directorComponent, "gameFlow", flow);
            SetField(directorComponent, "runClock", clock);
            SetField(directorComponent, "bosses", defs.ToArray());
            directorObject.SetActive(true);
            ((IBossDirector)directorComponent).BossSpawned += (i, go) => bosses[i] = go;

            wallet = Make("Wallet", false).AddComponent<CoinWallet>();

            if (withSpawner)
            {
                var spawnerObject = Make("Spawner");
                spawner = spawnerObject.AddComponent(CoreType("SoulShift.Bosses.BossChestSpawner"));
                spawner.GetType().GetMethod("Configure").Invoke(spawner, new object[] { directorComponent, null, spy });
                spawnerObject.SetActive(true);
            }

            Assert.IsTrue((bool)flow.GetType().GetMethod("StartGame").Invoke(flow, null));
        }

        private IEnumerator WaitSpawn(int index)
        {
            float end = Time.realtimeSinceStartup + 6f;
            while (!bosses.ContainsKey(index))
            {
                Assert.Less(Time.realtimeSinceStartup, end, "보스 " + index + " 생성 대기 시간 초과");
                yield return null;
            }
        }

        // 보스는 생성 직후 등장 연출 동안 무적이므로 연출을 건너뛰고 처치한다.
        private void Kill(int index)
        {
            var entrance = bosses[index].GetComponent("BossEntrance");
            entrance?.GetType().GetMethod("Skip").Invoke(entrance, null);
            bosses[index].GetComponent<EnemyLifecycle2D>().ApplyDamage(1000000f);
        }

        private List<Component> Chests() =>
            Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.GetType().Name == "BossChest").Cast<Component>().ToList();

        private sealed class Counter
        {
            public int Count;
            public void On1<A>(A a) => Count++;
            public void On2<A, B>(A a, B b) => Count++;
        }

        private static Counter Count(object target, string eventName)
        {
            var counter = new Counter();
            var ev = target.GetType().GetEvent(eventName);
            var args = ev.EventHandlerType.GetGenericArguments();
            var method = typeof(Counter).GetMethod(args.Length == 1 ? "On1" : "On2").MakeGenericMethod(args);
            ev.AddEventHandler(target, Delegate.CreateDelegate(ev.EventHandlerType, counter, method));
            return counter;
        }

        private static bool Open(Component chest) => (bool)chest.GetType().GetMethod("TryOpen").Invoke(chest, null);
        private static object SpawnerDirector(object spawnerObject) => spawnerObject.GetType().GetField("director", Any).GetValue(spawnerObject);
        private static object Prop(object target, string name) => target.GetType().GetProperty(name).GetValue(target);

        [UnityTest]
        public IEnumerator Mid1_Kill_CreatesOneChestAtDeathPosition_AndNoImmediateReward()
        {
            Build();
            yield return WaitSpawn(0);
            var position = (Vector2)bosses[0].transform.position;
            Kill(0);
            yield return null;

            var chests = Chests();
            Assert.AreEqual(1, chests.Count);
            Assert.Less(Vector2.Distance(position, chests[0].transform.position), 0.5f, "처치 위치");
            Assert.AreEqual(0, wallet.Balance, "처치 즉시 코인 지급 없음");
            Assert.IsEmpty(spy.Requests, "열기 전에는 드롭 요청 없음");
            Assert.IsTrue(chests[0].GetComponent<Collider2D>().isTrigger);
            Assert.IsTrue(CoreType("SoulShift.Player.IOpenableChest").IsAssignableFrom(chests[0].GetType()), "#437 E 판정 접점");
            Assert.IsFalse(Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(m => m.GetType().Name == "BossRewardGranter"));
        }

        [UnityTest]
        public IEnumerator Open_RequestsDropsOnce_RaisesSelectionOnce_ReopenIgnored()
        {
            Build();
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;
            var chest = Chests().Single();

            var type = chest.GetType();
            var selection = Count(chest, "SelectionRequested");
            var opened = Count(chest, "Opened");

            Assert.IsTrue((bool)Prop(chest, "CanOpen"));
            Assert.IsTrue(Open(chest));
            Assert.AreEqual(1, spy.Requests.Count);
            Assert.AreEqual(100, spy.Requests[0].Tier.TotalCoins);
            Assert.AreEqual(30, spy.Requests[0].Tier.potionHeal);
            Assert.AreEqual(0, spy.Requests[0].SpawnIndex);
            Assert.AreEqual(1, selection.Count);
            Assert.AreEqual(1, opened.Count);

            Assert.IsFalse((bool)Prop(chest, "CanOpen"), "선택창이 열려 있는 동안 다시 열 수 없다");
            Assert.IsFalse(Open(chest));
            Assert.AreEqual(1, spy.Requests.Count);
            Assert.AreEqual(1, selection.Count);
        }

        [UnityTest]
        public IEnumerator DeferredSelection_ReopensWithoutNewDrops_ThenConsumed()
        {
            Build();
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;
            var chest = Chests().Single();
            var selection = Count(chest, "SelectionRequested");

            Assert.IsTrue(Open(chest));
            chest.GetType().GetMethod("DeferSelection").Invoke(chest, null);
            Assert.IsTrue((bool)Prop(chest, "CanOpen"), "선택을 미룬 상자는 다시 열 수 있다");
            Assert.IsTrue(Open(chest));
            Assert.AreEqual(1, spy.Requests.Count, "드롭은 최초 개봉 한 번만");
            Assert.AreEqual(2, selection.Count);

            chest.GetType().GetMethod("CompleteSelection").Invoke(chest, null);
            Assert.IsFalse((bool)Prop(chest, "CanOpen"));
            Assert.IsFalse(Open(chest));
        }

        [UnityTest]
        public IEnumerator ConsumedChest_FadesOutAndIsRemoved_NoAfterimage()
        {
            Build();
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;
            var chest = Chests().Single();

            Assert.IsTrue(Open(chest));
            chest.GetType().GetMethod("CompleteSelection").Invoke(chest, null);
            Assert.IsTrue(chest != null, "소비 직후에는 서서히 사라지는 중이라 아직 있다");

            // 소비된 상자는 페이드 시간(0.6초) 뒤 오브젝트째 사라져야 한다(열린 상자 그림이 남는 잔상 방지).
            var until = Time.realtimeSinceStartup + 3f;
            while (chest != null && Time.realtimeSinceStartup < until) yield return null;
            Assert.IsTrue(chest == null, "선택이 끝난 상자는 지워진다");
        }

        [UnityTest]
        public IEnumerator Chest_StaysAfterNextBoss_Mid2Gets500And50()
        {
            Build();
            yield return WaitSpawn(0);
            Kill(0);
            yield return WaitSpawn(1);
            Kill(1);
            yield return null;

            var chests = Chests().OrderBy(c => (int)Prop(c, "SpawnIndex")).ToList();
            Assert.AreEqual(2, chests.Count, "1차 상자는 열기 전까지 다음 보스 뒤에도 남는다");
            Assert.IsTrue(Open(chests[1]));
            Assert.AreEqual(500, spy.Requests.Last().Tier.TotalCoins);
            Assert.AreEqual(50, spy.Requests.Last().Tier.potionHeal);
        }

        [UnityTest]
        public IEnumerator FinalBoss_NoChest_AndClears()
        {
            Build();
            yield return WaitSpawn(2);
            Kill(2);
            yield return null;

            Assert.IsEmpty(Chests());
            Assert.AreEqual(0, wallet.Balance);
            float end = Time.realtimeSinceStartup + 4f;
            while (flow.GetType().GetProperty("State").GetValue(flow).ToString() != "Clear" && Time.realtimeSinceStartup < end) yield return null;
            Assert.AreEqual("Clear", flow.GetType().GetProperty("State").GetValue(flow).ToString());
            Assert.IsEmpty(Chests());
        }

        [UnityTest]
        public IEnumerator RunReset_RemovesChests_AndNewRunCanCreateAgain()
        {
            Build();
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;
            Assert.AreEqual(1, Chests().Count);

            flow.GetType().GetMethod("GameOver").Invoke(flow, null);
            bosses.Clear();
            Assert.IsTrue((bool)flow.GetType().GetMethod("StartGame").Invoke(flow, null));
            yield return null;
            Assert.IsEmpty(Chests(), "새 판에서 상자가 남지 않는다");

            yield return WaitSpawn(0);
            Kill(0);
            yield return null;
            Assert.AreEqual(1, Chests().Count, "새 판에서 다시 생성된다");
        }

        [UnityTest]
        public IEnumerator DuplicateKillEvent_CreatesOneChest()
        {
            Build();
            yield return WaitSpawn(0);
            Kill(0);
            yield return null;
            var field = directorComponent.GetType().GetField("BossKilled", Any);
            var handler = (Delegate)field.GetValue(directorComponent);
            handler.DynamicInvoke(0, Vector2.zero, false);
            Assert.AreEqual(1, Chests().Count);
        }

        [UnityTest]
        public IEnumerator Bootstrap_CreatesOneSpawnerPerDirector_NoDuplicates()
        {
            Build(false);
            var ensure = CoreType("SoulShift.Bosses.BossChestSpawner").GetMethod("EnsureForScene");
            ensure.Invoke(null, null);
            ensure.Invoke(null, null);
            yield return null;

            var count = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(m => m.GetType().Name == "BossChestSpawner" && SpawnerDirector(m) == directorComponent);
            Assert.AreEqual(1, count);
        }

        [Test]
        public void SettingsAsset_Has100And500_30And50_AndMatchingDropDefinitions()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Bosses/Resources/BossChestSettings.asset");
            Assert.IsNotNull(settings);
            var tiers = (BossChestTier[])settings.GetType().GetProperty("Tiers").GetValue(settings);
            var drops = (DropDefinition[])settings.GetType().GetProperty("DropDefinitions").GetValue(settings);
            Assert.AreEqual(100, tiers.Single(t => t.spawnIndex == 0).TotalCoins);
            Assert.AreEqual(500, tiers.Single(t => t.spawnIndex == 1).TotalCoins);
            foreach (var tier in tiers)
            {
                Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Coin && d.Amount == tier.coinValue), "코인 정의 " + tier.coinValue);
                Assert.IsTrue(drops.Any(d => d.Kind == DropKind.Potion && d.Amount == tier.potionHeal), "물약 정의 " + tier.potionHeal);
            }
        }

        private static Type CoreType(string name)
        {
            var type = Type.GetType(name + ", Assembly-CSharp");
            Assert.IsNotNull(type, name);
            return type;
        }

        private static void SetField(object target, string field, object value)
        {
            var type = target.GetType();
            while (type != null)
            {
                var info = type.GetField(field, Any | BindingFlags.DeclaredOnly);
                if (info != null) { info.SetValue(target, value); return; }
                type = type.BaseType;
            }

            Assert.Fail(target.GetType().Name + "." + field + " 필드가 없다.");
        }
    }
}
#endif
