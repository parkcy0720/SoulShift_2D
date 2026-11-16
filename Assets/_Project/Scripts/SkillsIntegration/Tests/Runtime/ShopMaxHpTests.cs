#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    // #419 상점 최대 체력 증가: 구매 즉시 최대 HP만 +10(현재 HP 불변), 한 판 5회·+50, 6번째 거부(코인 불변), 슬롯 미사용,
    // 육체 교체·부활 후 유지, 최대 HP = 기본 + 스택 + 상점, 직접 빙의 HP 비율은 합산 최대 HP 기준, 새 판 초기화, 영혼 상태 구매.
    // A의 PlayerStateController·PlayerShopMaxHp는 Assembly-CSharp라 리플렉션으로 다룬다.
    public sealed class ShopMaxHpTests
    {
        private GameObject owner, flowObject, shopObject;
        private Component flow, player, bridge;
        private ShopInventory shop;
        private CoinWallet wallet;
        private readonly List<ScriptableObject> bodies = new List<ScriptableObject>();

        [SetUp] public void Setup()
        {
            flowObject = new GameObject("ShopMaxHpFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            owner = new GameObject("ShopMaxHpPlayer");
            LogAssert.Expect(LogType.Error, "ShopMaxHpPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            player = owner.AddComponent(GameType("SoulShift.Player.PlayerStateController"));
            Call(flow, "StartGame");

            shopObject = new GameObject("ShopMaxHpShop");
            wallet = shopObject.AddComponent<CoinWallet>();
            shop = shopObject.AddComponent<ShopInventory>();
            shop.Bind(wallet);
            wallet.TryAdd(2000);

            bridge = owner.AddComponent(GameType("SoulShift.Player.PlayerShopMaxHp"));
            Call(bridge, "Bind", shop);
        }

        [TearDown] public void Teardown()
        {
            Object.DestroyImmediate(owner);
            Object.DestroyImmediate(shopObject);
            Object.DestroyImmediate(flowObject);
            foreach (var body in bodies) Object.DestroyImmediate(body);
            bodies.Clear();
            Time.timeScale = 1f;
        }

        // ---- 순수 정책 ----

        [Test] public void Rules_Total_AddsShopBonusToStackedMaxHp()
        {
            Assert.That(Rules("Total", 105f, 20f), Is.EqualTo(125f));
            Assert.That(Rules("Total", 100f, 0f), Is.EqualTo(100f));
            Assert.That(Rules("Total", 100f, -5f), Is.EqualTo(100f), "음수 가산은 0으로 본다.");
        }

        [TestCase(0, 0f)] [TestCase(1, 10f)] [TestCase(3, 30f)] [TestCase(5, 50f)]
        [TestCase(6, 50f)] [TestCase(99, 50f)] [TestCase(-1, 0f)]
        public void Rules_ShopBonus_CapsAtFivePurchases(int count, float expected)
        {
            Assert.That(Rules("ShopBonus", count, 10f, 5), Is.EqualTo(expected));
        }

        [Test] public void Rules_ShopBonus_ZeroMaxMeansUnlimited()
        {
            Assert.That(Rules("ShopBonus", 8, 10f, 0), Is.EqualTo(80f));
        }

        [TestCase(4, 5, false)] [TestCase(5, 5, true)] [TestCase(6, 5, true)] [TestCase(50, 0, false)]
        public void Rules_IsPurchaseBlocked(int count, int max, bool expected)
        {
            Assert.That(Rules("IsPurchaseBlocked", count, max), Is.EqualTo(expected));
        }

        // ---- 구매·즉시 적용 ----

        [Test] public void Purchase_RaisesMaxHpOnly_CurrentHpUnchanged()
        {
            Enter(Body(100f));
            Damage(30f);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(70f).Within(.0001));

            Assert.That(shop.TryPurchase(ShopProductIds.MaxHealthUp), Is.EqualTo(ShopPurchaseResult.Success));
            Assert.That(Hp("MaxHp"), Is.EqualTo(110f).Within(.0001));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(70f).Within(.0001), "현재 HP는 오르지 않는다.");
        }

        [Test] public void Purchase_FullHp_StaysBelowNewMax()
        {
            Enter(Body(100f));
            shop.TryPurchase(ShopProductIds.MaxHealthUp);
            Assert.That(Hp("MaxHp"), Is.EqualTo(110f).Within(.0001));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(100f).Within(.0001));
        }

        [Test] public void Purchase_FiresHpChangedWithNewMax()
        {
            Enter(Body(100f));
            float reportedHp = -1f, reportedMax = -1f;
            var evt = player.GetType().GetEvent("HpChanged");
            Action<float, float> handler = (hp, max) => { reportedHp = hp; reportedMax = max; };
            evt.AddEventHandler(player, handler);
            try { shop.TryPurchase(ShopProductIds.MaxHealthUp); }
            finally { evt.RemoveEventHandler(player, handler); }
            Assert.That(reportedHp, Is.EqualTo(100f).Within(.0001));
            Assert.That(reportedMax, Is.EqualTo(110f).Within(.0001));
        }

        [Test] public void FivePurchases_AddFifty_SixthRejectedWithoutSpendingCoins()
        {
            Enter(Body(100f));
            for (var i = 0; i < 5; i++)
                Assert.That(shop.TryPurchase(ShopProductIds.MaxHealthUp), Is.EqualTo(ShopPurchaseResult.Success));
            Assert.That(Hp("MaxHp"), Is.EqualTo(150f).Within(.0001));

            var coinsBefore = wallet.Balance;
            Assert.That(shop.TryPurchase(ShopProductIds.MaxHealthUp), Is.EqualTo(ShopPurchaseResult.PurchaseLimit));
            Assert.That(wallet.Balance, Is.EqualTo(coinsBefore), "거부된 구매는 코인을 차감하지 않는다.");
            Assert.That(Hp("MaxHp"), Is.EqualTo(150f).Within(.0001));
            Assert.That(shop.PurchaseCount(ShopProductIds.MaxHealthUp), Is.EqualTo(5));
        }

        [Test] public void Purchase_DoesNotUseNumberKeySlot()
        {
            shop.TryPurchase(ShopProductIds.MaxHealthUp);
            for (var i = 0; i < ShopInventory.SlotCount; i++)
                Assert.That(shop.GetSlot(i).IsEmpty, Is.True, "슬롯 " + i);
            Assert.That(shop.CountOf(ShopProductIds.MaxHealthUp), Is.Zero);
        }

        // ---- 육체 교체·부활·합산 ----

        [Test] public void Bonus_AppliesToEveryBody_AndSurvivesRevive()
        {
            Enter(Body(100f));
            shop.TryPurchase(ShopProductIds.MaxHealthUp);
            shop.TryPurchase(ShopProductIds.MaxHealthUp);

            Enter(Body(150f));
            Assert.That(Hp("MaxHp"), Is.EqualTo(170f).Within(.0001), "직접 교체 후에도 유지");

            Assert.That((bool)Call(player, "LeaveBody", LeaveReason("Voluntary")), Is.True);
            Enter(Body(80f));
            Assert.That(Hp("MaxHp"), Is.EqualTo(100f).Within(.0001), "영혼을 거쳐 새 육체로(부활) 가도 유지");
            Assert.That(Hp("CurrentHp"), Is.EqualTo(100f).Within(.0001), "영혼에서 빙의하면 합산 최대치로 시작");
        }

        [Test] public void MaxHp_IsBasePlusStackBonusPlusShop()
        {
            var stacks = owner.AddComponent(GameType("SoulShift.Player.PossessionStacks"));
            var knight = Body(100f, "knight");
            for (var i = 0; i < 10; i++) Call(stacks, "RecordPossession", knight); // 10스택 = +5%
            shop.TryPurchase(ShopProductIds.MaxHealthUp);
            shop.TryPurchase(ShopProductIds.MaxHealthUp);

            Enter(knight);
            Assert.That(Hp("MaxHp"), Is.EqualTo(125f).Within(.0001), "100 + 스택 5 + 상점 20");
        }

        [Test] public void DirectPossessionRatio_UsesCombinedMaxHp()
        {
            shop.TryPurchase(ShopProductIds.MaxHealthUp);
            shop.TryPurchase(ShopProductIds.MaxHealthUp);
            Enter(Body(100f));            // 합산 120
            Damage(60f);                  // 60/120 = 50%
            Enter(Body(200f));            // 합산 220 → 110 (기본값 기준이면 60/100=60% → 132)
            Assert.That(Hp("MaxHp"), Is.EqualTo(220f).Within(.0001));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(110f).Within(.0001));
        }

        [Test] public void SoulState_PurchaseAppliesOnNextBody()
        {
            Assert.That(Hp("MaxHp"), Is.Zero, "영혼 상태의 최대 HP는 0");
            Assert.That(shop.TryPurchase(ShopProductIds.MaxHealthUp), Is.EqualTo(ShopPurchaseResult.Success));
            Assert.That(Hp("MaxHp"), Is.Zero);
            Assert.That(Hp("ShopMaxHpBonus"), Is.EqualTo(10f).Within(.0001));

            Enter(Body(100f));
            Assert.That(Hp("MaxHp"), Is.EqualTo(110f).Within(.0001));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(110f).Within(.0001));
        }

        // ---- 새 판 ----

        [Test] public void NewRun_ResetsBonus_ShopFirst()
        {
            Enter(Body(100f));
            shop.TryPurchase(ShopProductIds.MaxHealthUp);
            shop.ResetForNewRun();
            Call(player, "ResetForNewRun");
            Assert.That(Hp("ShopMaxHpBonus"), Is.Zero);

            Enter(Body(100f));
            Assert.That(Hp("MaxHp"), Is.EqualTo(100f).Within(.0001));
            Assert.That(shop.TryPurchase(ShopProductIds.MaxHealthUp), Is.EqualTo(ShopPurchaseResult.Success), "횟수도 새 판에서 다시 센다.");
        }

        [Test] public void NewRun_ResetsBonus_PlayerFirst()
        {
            Enter(Body(100f));
            shop.TryPurchase(ShopProductIds.MaxHealthUp);
            Call(player, "ResetForNewRun");
            shop.ResetForNewRun();
            Assert.That(Hp("ShopMaxHpBonus"), Is.Zero);
            Enter(Body(100f));
            Assert.That(Hp("MaxHp"), Is.EqualTo(100f).Within(.0001));
        }

        private ScriptableObject Body(float maxHp, string id = null)
        {
            var body = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            body.GetType().GetField("maxHp", flags).SetValue(body, maxHp);
            body.GetType().GetField("id", flags).SetValue(body, id);
            bodies.Add(body);
            return body;
        }

        private void Enter(ScriptableObject body) => Assert.That((bool)Call(player, "EnterBody", body), Is.True);

        private void Damage(float amount) => Assert.That((bool)Call(player, "TakeDamage", amount), Is.True);

        private float Hp(string property) => (float)player.GetType().GetProperty(property).GetValue(player);

        private static object Rules(string method, params object[] args) =>
            GameType("SoulShift.Player.PlayerMaxHpRules").GetMethod(method).Invoke(null, args);

        private static object LeaveReason(string name) => Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), name);

        private static object Call(Component target, string method, params object[] args)
        {
            foreach (var candidate in target.GetType().GetMethods())
                if (candidate.Name == method && candidate.GetParameters().Length == args.Length)
                    return candidate.Invoke(target, args);
            throw new MissingMethodException(target.GetType().Name, method);
        }

        private static Type GameType(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(name);
                if (type != null) return type;
            }
            throw new InvalidOperationException("Missing gameplay type: " + name);
        }
    }
}
#endif
