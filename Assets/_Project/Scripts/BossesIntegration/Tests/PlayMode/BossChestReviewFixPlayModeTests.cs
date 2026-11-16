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
    /// #448 리뷰 반영(#421): 선택창 구독자가 없을 때 재개봉, 실제 Player의 E 경로, 상자 물약 소멸 제외(Core 타입은 리플렉션).
    /// </summary>
    public sealed class BossChestReviewFixPlayModeTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string DropSystemPrefab = "Assets/_Project/Prefabs/Drops/DropSystem.prefab";
        private const string SettingsPath = "Assets/_Project/Data/Bosses/Resources/BossChestSettings.asset";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<Object> created = new List<Object>();
        private SpyChestRewardSpawner spy;
        private float priorScale;

        [SetUp]
        public void SetUp()
        {
            priorScale = Time.timeScale;
            Time.timeScale = 1f;
            spy = new SpyChestRewardSpawner();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
            Time.timeScale = priorScale;
        }

        private static Type CoreType(string name)
        {
            var type = Type.GetType(name + ", Assembly-CSharp");
            Assert.IsNotNull(type, name);
            return type;
        }

        private static readonly BossChestTier Tier1 = new BossChestTier(0, 10, 10, 30);

        private Component MakeChest(Vector3 position, IBossChestRewardSpawner rewards)
        {
            var go = new GameObject("TestBossChest");
            created.Add(go);
            go.transform.position = position;
            go.AddComponent<BoxCollider2D>().isTrigger = true;
            var chest = go.AddComponent(CoreType("SoulShift.Bosses.BossChest"));
            chest.GetType().GetMethod("Initialize").Invoke(chest, new object[] { 0, Tier1, rewards });
            return chest;
        }

        private static bool CanOpen(Component chest) => (bool)chest.GetType().GetProperty("CanOpen").GetValue(chest);
        private static bool Open(Component chest) => (bool)chest.GetType().GetMethod("TryOpen").Invoke(chest, null);

        private sealed class Counter
        {
            public int Count;
            public void On<A>(A a) => Count++;
        }

        private static Counter Subscribe(Component chest, string eventName)
        {
            var counter = new Counter();
            var ev = chest.GetType().GetEvent(eventName);
            var args = ev.EventHandlerType.GetGenericArguments();
            var method = typeof(Counter).GetMethod("On").MakeGenericMethod(args);
            ev.AddEventHandler(chest, Delegate.CreateDelegate(ev.EventHandlerType, counter, method));
            return counter;
        }

        [Test]
        public void NoSelectionListener_FirstOpenKeepsChestReopenable_DropsOnlyOnce()
        {
            var chest = MakeChest(Vector3.zero, spy);

            Assert.IsTrue(Open(chest), "구독자가 없어도 첫 개봉은 성공한다");
            Assert.AreEqual(1, spy.Requests.Count, "최초 드롭 1회");
            Assert.IsTrue(CanOpen(chest), "구독자가 없으면 선택을 고정하지 않고 보류한다");
            Assert.IsTrue(Open(chest), "재개봉 가능");
            Assert.IsTrue(Open(chest));
            Assert.AreEqual(1, spy.Requests.Count, "재개봉에서는 추가 드롭이 없다");
        }

        [Test]
        public void ListenerAttachedLater_LocksOnNextOpen_ThenFollowsNormalFlow()
        {
            var chest = MakeChest(Vector3.zero, spy);
            Assert.IsTrue(Open(chest));
            var selection = Subscribe(chest, "SelectionRequested");

            Assert.IsTrue(Open(chest));
            Assert.AreEqual(1, selection.Count);
            Assert.IsFalse(CanOpen(chest), "구독자가 있으면 선택창이 열린 동안 다시 열 수 없다");
            Assert.AreEqual(1, spy.Requests.Count);

            chest.GetType().GetMethod("DeferSelection").Invoke(chest, null);
            Assert.IsTrue(CanOpen(chest));
            chest.GetType().GetMethod("CompleteSelection").Invoke(chest, null);
            Assert.IsFalse(CanOpen(chest));
        }

        [UnityTest]
        public IEnumerator RealPlayer_E_OpensChest_DropOnceThenReopens()
        {
            var flow = new GameObject("ChestFix Flow");
            created.Add(flow);
            var flowComponent = flow.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            flowComponent.GetType().GetMethod("StartGame").Invoke(flowComponent, null);

            var setup = new GameObject("ChestFix Setup");
            setup.SetActive(false);
            var player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), setup.transform);
            player.transform.position = new Vector3(80f, 80f);
            player.transform.SetParent(null);
            Object.DestroyImmediate(setup);
            created.Add(player);

            var chest = MakeChest(player.transform.position + Vector3.right * 1f, spy);
            yield return new WaitForFixedUpdate();
            yield return null;

            var possession = player.GetComponents<Component>().First(c => c.GetType().Name == "PossessionSystem");
            var handle = possession.GetType().GetMethod("HandleInteract");

            Assert.IsTrue((bool)handle.Invoke(possession, null), "첫 E: 상자 개봉");
            Assert.AreEqual(1, spy.Requests.Count, "최초 드롭 1회");
            Assert.IsTrue(CanOpen(chest), "선택창 구독자가 없으니 재개봉 가능");

            Assert.IsTrue((bool)handle.Invoke(possession, null), "두 번째 E: 다시 열림");
            Assert.AreEqual(1, spy.Requests.Count, "재개봉에서 추가 드롭 없음");
        }

        // C의 재현: 실제 BossChestSettings·DropItem.prefab·어댑터로 1차 보상 11개(코인 10 + 물약 1) 생성 후 AdvanceFading(11).
        [Test]
        public void ChestRewards_PotionSurvivesFading_AllElevenRemain()
        {
            var drops = NewDropSystem();
            var settings = LoadSettings();
            var adapterType = CoreType("SoulShift.Bosses.DropSystemBossChestRewardSpawner");
            var adapter = (IBossChestRewardSpawner)adapterType.GetConstructors().Single().Invoke(new object[] { settings });

            Assert.IsTrue(adapter.SpawnRewards(new BossChestOpenInfo(0, Vector2.zero, Tiers(settings).Single(t => t.spawnIndex == 0))));
            Assert.AreEqual(11, drops.Count, "코인 10 + 물약 1");

            drops.AdvanceFading(11f);

            Assert.AreEqual(11, drops.Count, "상자 물약은 사라지지 않는다");
            var potions = Object.FindObjectsByType<DropItem>(FindObjectsSortMode.None).Where(i => i.IsInitialized && i.Kind == DropKind.Potion).ToList();
            Assert.AreEqual(1, potions.Count);
            Assert.IsFalse(potions[0].IsFading);
            Assert.AreEqual(1f, potions[0].GetComponent<SpriteRenderer>().color.a, 1e-4f);
        }

        [Test]
        public void MobPotion_StillFadesAndDisappearsAfterSameAdvance()
        {
            var drops = NewDropSystem();
            var settings = LoadSettings();
            var potion = Definitions(settings).First(d => d.Kind == DropKind.Potion);

            Assert.IsTrue(drops.TrySpawn(potion, Vector3.zero, out var normal), "기본 오버로드는 기존 동작");
            Assert.IsTrue(drops.TrySpawn(potion, Vector3.right, out var chestPotion, true));
            Assert.IsTrue(normal.IsFading);
            Assert.IsFalse(chestPotion.IsFading);

            drops.AdvanceFading(11f);

            Assert.IsFalse(normal.IsInitialized, "일반 물약은 10초 뒤 소멸");
            Assert.IsTrue(chestPotion.IsInitialized);
            Assert.AreEqual(1, drops.Count);
        }

        private static ScriptableObject LoadSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(SettingsPath);
            Assert.IsNotNull(settings, SettingsPath);
            return settings;
        }

        private static BossChestTier[] Tiers(ScriptableObject settings) => (BossChestTier[])settings.GetType().GetProperty("Tiers").GetValue(settings);
        private static DropDefinition[] Definitions(ScriptableObject settings) => (DropDefinition[])settings.GetType().GetProperty("DropDefinitions").GetValue(settings);

        private DropSystem NewDropSystem()
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(DropSystemPrefab));
            created.Add(instance);
            return instance.GetComponent<DropSystem>();
        }
    }
}
#endif
