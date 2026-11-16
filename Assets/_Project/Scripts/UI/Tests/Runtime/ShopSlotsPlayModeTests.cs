using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SoulShift.UI.Tests
{
    /// <summary>
    /// #414 상점 숫자키 슬롯: 입력 허용 조건, HUD 6칸 표시, 새 판 초기화 연결을 확인한다.
    /// 구매·보유 규칙 자체는 Skills EditMode 테스트(ShopInventoryTests)가 맡는다.
    /// </summary>
    public sealed class ShopSlotsPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static void Set(object target, string field, object value) => target.GetType().GetField(field, Flags).SetValue(target, value);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);

        private GameObject owner;
        private Component flow;
        private CoinWallet wallet;
        private ShopInventory shop;

        [SetUp]
        public void SetUp()
        {
            flow = new GameObject("ShopFlow").AddComponent(Find("Core.GameFlow"));
            owner = new GameObject("ShopOwner");
            wallet = owner.AddComponent<CoinWallet>();
            shop = owner.AddComponent<ShopInventory>();
            shop.Bind(wallet);
            wallet.TryAdd(10000);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name != "Code-based tests runner") Object.DestroyImmediate(root);
            }

            Time.timeScale = 1f;
        }

        private Component NewInput()
        {
            var input = owner.AddComponent(Find("SkillsIntegration.ShopSlotInput"));
            Call(input, "Bind", flow, shop);
            return input;
        }

        [Test]
        public void SlotKey_IsIgnoredOutsidePlay_AndWorksInPlay()
        {
            shop.TryPurchase(ShopProductIds.HealthPotion);
            var uses = 0;
            shop.SetUseEffect(ShopProductIds.HealthPotion, () => { uses++; return true; });
            var input = NewInput();

            // 타이틀(START) 상태에서는 쓸 수 없다.
            Assert.That((bool)Call(input, "PressSlot", 0), Is.False);
            Assert.That(uses, Is.Zero);

            Assert.That((bool)Call(flow, "StartGame"), Is.True);
            Assert.That((bool)Call(input, "PressSlot", 0), Is.True);
            Assert.That(uses, Is.EqualTo(1));
            Assert.That(shop.CountOf(ShopProductIds.HealthPotion), Is.Zero);
        }

        [Test]
        public void SlotKey_IsIgnoredWhilePaused_AndKeepsTheItem()
        {
            shop.TryPurchase(ShopProductIds.Teleport);
            shop.SetUseEffect(ShopProductIds.Teleport, () => true);
            var input = NewInput();
            Call(flow, "StartGame");

            Assert.That((bool)Call(flow, "Pause"), Is.True);

            Assert.That((bool)Call(input, "PressSlot", 0), Is.False);
            Assert.That(shop.CountOf(ShopProductIds.Teleport), Is.EqualTo(1));
        }

        [Test]
        public void SlotKey_IsIgnoredDuringBossCinematic_AndWorksAfter()
        {
            shop.TryPurchase(ShopProductIds.Meteor);
            var uses = 0;
            shop.SetUseEffect(ShopProductIds.Meteor, () => { uses++; return true; });
            var input = NewInput();
            Call(flow, "StartGame");

            // BossArrivalSequence는 BossDirector가 필요하다. 연출 단계(phase)만 직접 바꿔 확인한다.
            // 참조 없는 BossDirector가 Awake에서 오류 로그를 남기므로 이 구간만 로그 실패를 무시한다.
            var arrivalObject = new GameObject("ShopArrival");
            Component arrival;
            LogAssert.ignoreFailingMessages = true;
            try { arrival = arrivalObject.AddComponent(Find("Bosses.BossArrivalSequence")); }
            finally { LogAssert.ignoreFailingMessages = false; }
            Call(input, "BindBossArrival", arrival);
            var phaseField = arrival.GetType().GetField("phase", Flags);

            phaseField.SetValue(arrival, Enum.Parse(phaseField.FieldType, "Warning"));
            Assert.That((bool)arrival.GetType().GetProperty("IsCinematic").GetValue(arrival), Is.True);
            Assert.That((bool)Call(input, "PressSlot", 0), Is.False, "경고 연출 중에는 막힌다");
            phaseField.SetValue(arrival, Enum.Parse(phaseField.FieldType, "Entrance"));
            Assert.That((bool)Call(input, "PressSlot", 0), Is.False, "입장 연출 중에는 막힌다");
            Assert.That(uses, Is.Zero);
            Assert.That(shop.CountOf(ShopProductIds.Meteor), Is.EqualTo(1), "막힌 동안 수량은 그대로다");

            phaseField.SetValue(arrival, Enum.Parse(phaseField.FieldType, "Fight"));
            Assert.That((bool)Call(input, "PressSlot", 0), Is.True, "전투가 시작되면 다시 쓸 수 있다");
            Assert.That(uses, Is.EqualTo(1));
        }

        [Test]
        public void SlotKey_RejectedEffect_DoesNotConsume()
        {
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.SetUseEffect(ShopProductIds.HealthPotion, () => false); // 만피·영혼 상태 등
            var input = NewInput();
            Call(flow, "StartGame");

            Assert.That((bool)Call(input, "PressSlot", 0), Is.False);
            Assert.That(shop.CountOf(ShopProductIds.HealthPotion), Is.EqualTo(1));
        }

        [Test]
        public void Hud_ShowsOccupiedSlots_AndClearsThemWhenUsedUp()
        {
            var root = BuildItemSlots(out var icons, out var counts);
            var hud = new GameObject("ShopHud").AddComponent(Find("UI.ShopItemSlotsHud"));
            Call(hud, "Bind", shop, root);

            Assert.That(icons.All(i => !i.enabled), Is.True, "빈 칸은 아이콘을 숨긴다");

            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.Meteor);

            Assert.That(icons[0].enabled, Is.True);
            Assert.That(counts[0].text, Is.EqualTo("2"));
            Assert.That(icons[1].enabled, Is.True);
            Assert.That(counts[1].text, Is.EqualTo("1"));
            Assert.That(icons[2].enabled, Is.False);
            Assert.That(counts[2].text, Is.Empty);

            shop.SetUseEffect(ShopProductIds.Meteor, () => true);
            shop.TryUseSlot(1);

            Assert.That(icons[1].enabled, Is.False);
            Assert.That(counts[1].text, Is.Empty);
        }

        [Test]
        public void NewRun_ClearsPurchasedItems_ThroughRunInventoryReset()
        {
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.ResurrectionTicket);
            shop.TryPurchase(ShopProductIds.MaxHealthUp);

            // Awake가 gameFlow를 읽으므로 비활성 상태에서 연결한 뒤 켠다.
            var resetObject = new GameObject("ShopReset");
            resetObject.SetActive(false);
            var reset = resetObject.AddComponent(Find("Core.RunInventoryReset"));
            Set(reset, "gameFlow", flow);
            Set(reset, "shop", shop);
            resetObject.SetActive(true);

            // 새 판 시작(START → PLAY)이 RunResetRequested를 통해 구매 상태를 비운다.
            Assert.That((bool)Call(flow, "StartGame"), Is.True);

            Assert.That(shop.GetSlot(0).IsEmpty, Is.True);
            Assert.That(shop.ResurrectionTickets, Is.Zero);
            Assert.That(shop.MaxHealthBonus, Is.Zero);
        }

        private static Transform BuildItemSlots(out Image[] icons, out Text[] counts)
        {
            var root = new GameObject("ItemSlots", typeof(RectTransform)).transform;
            icons = new Image[ShopInventory.SlotCount];
            counts = new Text[ShopInventory.SlotCount];
            for (var i = 0; i < ShopInventory.SlotCount; i++)
            {
                var slot = new GameObject($"Item_{i + 1}", typeof(RectTransform)).transform;
                slot.SetParent(root, false);
                var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(slot, false);
                icons[i] = icon.GetComponent<Image>();
                icons[i].enabled = false;
                var count = new GameObject("Count", typeof(RectTransform), typeof(Text));
                count.transform.SetParent(slot, false);
                counts[i] = count.GetComponent<Text>();
            }

            return root;
        }
    }
}
