#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.EnvironmentAttacks;
using SoulShift.ShopSlotWiring;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.ChestWiring.Tests
{
    /// <summary>
    /// 보스 상자 개봉 → 선택창 → 환경 공격 지급 연결(#421 #423 #461). 실제 BossChest·ChestSelectionController 프리팹·GameFlow·ShopInventory를 쓴다.
    /// 상자 개봉은 PossessionSystem의 E 경로가 부르는 IOpenableChest.TryOpen을 직접 부른다(E 입력 자체는 확인하지 않음).
    /// Assembly-CSharp 타입은 리플렉션으로 부른다(기존 D·B 시험과 같은 방식).
    /// </summary>
    public sealed class ChestSelectionWiringPlayModeTests
    {
        private const string Prefab = "Assets/_Project/Prefabs/UI/ChestSelectionPanel.prefab";
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Type WiringType => Find("ChestWiring.ChestSelectionWiring");

        private static object Call(object obj, string name, params object[] args)
        {
            foreach (var method in obj.GetType().GetMethods(Flags))
            {
                if (method.Name == name && method.GetParameters().Length == args.Length) return method.Invoke(obj, args);
            }

            throw new MissingMethodException(obj.GetType().Name, name);
        }

        private readonly List<Object> cleanup = new List<Object>();
        private Component flow, controller, wiring;
        private ShopInventory shop;

        [UnitySetUp]
        public IEnumerator Setup()
        {
            Time.timeScale = 1f;
            var flowObject = new GameObject("WireFlow");
            cleanup.Add(flowObject);
            flow = flowObject.AddComponent(Find("Core.GameFlow"));
            flow.GetType().GetField("logTransitions", Flags)?.SetValue(flow, false);

            var canvas = new GameObject("WireCanvas", typeof(Canvas));
            cleanup.Add(canvas);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var panel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Prefab), canvas.transform);
            panel.SetActive(false);
            controller = panel.GetComponent(Find("UI.ChestSelectionController"));
            controller.GetType().GetField("gameFlow", Flags).SetValue(controller, flow);
            panel.SetActive(true);
            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));

            var shopObject = new GameObject("WireShop");
            cleanup.Add(shopObject);
            var wallet = shopObject.AddComponent<CoinWallet>();
            shop = shopObject.AddComponent<ShopInventory>();
            shop.Bind(wallet);

            wiring = NewWiring();
            yield return null;
        }

        [TearDown]
        public void Teardown()
        {
            foreach (var item in cleanup) if (item != null) Object.DestroyImmediate(item);
            cleanup.Clear();
            foreach (var leftover in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (leftover != null && leftover.GetType() == WiringType) Object.DestroyImmediate(leftover.gameObject);
            }

            Time.timeScale = 1f;
        }

        private Component NewWiring()
        {
            var go = new GameObject("WireUnderTest");
            cleanup.Add(go);
            var component = go.AddComponent(WiringType);
            Call(component, "Bind", controller, shop);
            return component;
        }

        /// <summary>BossChest(Assembly-CSharp)를 리플렉션으로 감싼다.</summary>
        private sealed class Chest
        {
            public readonly GameObject Object;
            private readonly Component component;
            public Chest(Component chest) { component = chest; Object = chest.gameObject; }
            private bool Flag(string name) => (bool)component.GetType().GetProperty(name).GetValue(component);
            public bool TryOpen() => (bool)Call(component, "TryOpen");
            public bool CanOpen => Flag("CanOpen");
            public bool IsConsumed => Flag("IsConsumed");
            public bool IsSelectionActive => Flag("IsSelectionActive");
        }

        private Chest NewChest(Vector2 position = default)
        {
            var go = new GameObject("WireChest");
            cleanup.Add(go);
            go.transform.position = position;
            go.AddComponent<BoxCollider2D>().isTrigger = true;
            var component = go.AddComponent(Find("Bosses.BossChest"));
            var tier = new SoulShift.Bosses.BossChestTier(0, 1, 1, 1);
            Call(component, "Initialize", 0, tier, null);
            Call(wiring, "Discover");
            return new Chest(component);
        }

        private bool SelectionOpen => (bool)controller.GetType().GetProperty("IsOpen").GetValue(controller);
        private int Subscribed => (int)wiring.GetType().GetProperty("SubscribedCount").GetValue(wiring);
        private void Pick(int index) { Call(controller, "Choose", index); Call(controller, "Confirm"); }
        private int Count(EnvironmentAttackKind kind) => shop.CountOf(ShopSlotWiringRules.EnvironmentItemId(kind));

        [UnityTest]
        public IEnumerator OpeningChestOpensSelectionWindow()
        {
            var chest = NewChest();
            Assert.That(chest.TryOpen(), Is.True);
            Assert.That(SelectionOpen, Is.True, "SelectionRequested → ChestSelectionController.Open");
            Assert.That(chest.IsSelectionActive, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ChoosingGrantsOnceCompletesChestAndNeverRegrants()
        {
            var chest = NewChest();
            chest.TryOpen();
            Pick((int)EnvironmentAttackKind.WatcherBeam);

            Assert.That(Count(EnvironmentAttackKind.WatcherBeam), Is.EqualTo(1), "슬롯에 환경 공격 +1");
            Assert.That(chest.IsConsumed, Is.True);
            Assert.That(SelectionOpen, Is.False);
            Assert.That(chest.TryOpen(), Is.False, "소비된 상자는 다시 열리지 않는다.");
            Assert.That(chest.CanOpen, Is.False);
            Assert.That(Count(EnvironmentAttackKind.WatcherBeam), Is.EqualTo(1), "재지급 없음");
            yield return null;
        }

        [UnityTest]
        public IEnumerator KindFullKeepsChestAndAllowsReopen()
        {
            var kind = EnvironmentAttackKind.BrazierFlame;
            for (var i = 0; i < EnvironmentAttackRules.MaxHoldPerKind; i++)
                Assert.That(ShopSlotWiring.ShopSlotWiring.TryGrantEnvironmentAttack(shop, kind), Is.EqualTo(EnvironmentGrantResult.Granted));

            var chest = NewChest();
            chest.TryOpen();
            Pick((int)kind);

            Assert.That(Count(kind), Is.EqualTo(EnvironmentAttackRules.MaxHoldPerKind), "지급되지 않는다.");
            Assert.That(chest.IsConsumed, Is.False);
            Assert.That(SelectionOpen, Is.True, "D 정책: 창은 열려 있고 안내만 바뀐다.");
            Call(controller, "CloseAndDefer");
            Assert.That(chest.CanOpen, Is.True, "닫으면 상자는 남아 E로 다시 열 수 있다.");
            Assert.That(chest.TryOpen(), Is.True);
            Assert.That(SelectionOpen, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SlotsFullKeepsChestAndAllowsReopen()
        {
            for (var i = 0; i < ShopInventory.SlotCount; i++) Assert.That(shop.TryGrant("filler." + i, 1), Is.True);

            var chest = NewChest();
            chest.TryOpen();
            Pick((int)EnvironmentAttackKind.SoulRift);

            Assert.That(Count(EnvironmentAttackKind.SoulRift), Is.Zero);
            Assert.That(chest.IsConsumed, Is.False);
            Assert.That(SelectionOpen, Is.True);
            Call(controller, "CloseAndDefer");
            Assert.That(chest.CanOpen, Is.True);
            Assert.That(chest.TryOpen(), Is.True, "재개봉 가능");
            yield return null;
        }

        [UnityTest]
        public IEnumerator WhenSelectionCannotOpenChestIsDeferredAndReopenable()
        {
            var first = NewChest();
            var second = NewChest(new Vector2(3f, 0f));
            first.TryOpen();
            Assert.That(SelectionOpen, Is.True);

            Assert.That(second.TryOpen(), Is.True);
            Assert.That(second.IsSelectionActive, Is.False, "Open이 거부되면 보류한다.");
            Assert.That(second.CanOpen, Is.True, "E로 다시 열 수 있다.");

            Pick(0);
            Assert.That(first.IsConsumed, Is.True);
            Assert.That(second.TryOpen(), Is.True, "첫 선택창이 닫힌 뒤 다시 열린다.");
            Assert.That(SelectionOpen, Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EnsureInstalledReusesExistingWiring()
        {
            var ensure = WiringType.GetMethod("EnsureInstalled", BindingFlags.Public | BindingFlags.Static);
            var first = (Component)ensure.Invoke(null, null);
            var second = (Component)ensure.Invoke(null, null);
            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.SameAs(first));

            var total = 0;
            foreach (var item in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (item.GetType() == WiringType) total++;
            Assert.That(total, Is.EqualTo(1), "이미 연결이 있으면 새로 만들지 않는다.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator DuplicateDiscoverDoesNotGrantTwice()
        {
            var chest = NewChest();
            Call(wiring, "Discover");
            Call(wiring, "Discover");
            Assert.That(Subscribed, Is.EqualTo(1));
            chest.TryOpen();
            Pick(0);
            Assert.That(Count(EnvironmentAttackKind.BrazierFlame), Is.EqualTo(1));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DisablingOrDestroyingReleasesSubscriptions()
        {
            var chest = NewChest();
            Assert.That(Subscribed, Is.EqualTo(1));

            ((Behaviour)wiring).enabled = false;
            Assert.That(Subscribed, Is.Zero, "꺼지면 구독 해제");
            Assert.That(chest.TryOpen(), Is.True);
            Assert.That(SelectionOpen, Is.False, "구독이 없으면 선택창은 열리지 않는다.");
            Assert.That(chest.CanOpen, Is.True, "구독자 없는 개봉은 보류로 남는다.");

            ((Behaviour)wiring).enabled = true;
            Object.DestroyImmediate(chest.Object);
            Call(wiring, "Discover");
            Assert.That(Subscribed, Is.Zero, "파괴된 상자는 목록에서 지운다(새 판 정리).");
            yield return null;
        }
    }
}
#endif
