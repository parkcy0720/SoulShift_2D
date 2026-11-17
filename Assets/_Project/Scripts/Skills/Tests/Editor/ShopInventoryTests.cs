using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Skills.Tests
{
    public sealed class ShopInventoryTests
    {
        private GameObject owner;
        private CoinWallet wallet;
        private ShopInventory shop;

        [SetUp]
        public void SetUp()
        {
            owner = new GameObject("ShopInventoryTests");
            wallet = owner.AddComponent<CoinWallet>();
            shop = owner.AddComponent<ShopInventory>();
            shop.Bind(wallet);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(owner);
        }

        private void Fund(int coins) => Assert.That(wallet.TryAdd(coins), Is.True);

        [Test]
        public void DefaultCatalog_HasSevenProducts_WithSpecPrices()
        {
            Assert.That(shop.Products.Count, Is.EqualTo(7));
            Assert.That(shop.FindProduct(ShopProductIds.HealthPotion).Price, Is.EqualTo(50));
            Assert.That(shop.FindProduct(ShopProductIds.Teleport).Price, Is.EqualTo(70));
            Assert.That(shop.FindProduct(ShopProductIds.MaxHealthUp).Price, Is.EqualTo(100));
            Assert.That(shop.FindProduct(ShopProductIds.Shield).Price, Is.EqualTo(120));
            Assert.That(shop.FindProduct(ShopProductIds.Meteor).Price, Is.EqualTo(160));
            Assert.That(shop.FindProduct(ShopProductIds.Freeze).Price, Is.EqualTo(200));
            Assert.That(shop.FindProduct(ShopProductIds.ResurrectionTicket).Price, Is.EqualTo(1000));
        }

        [Test]
        public void Purchase_SpendsCoinsAndPlacesItemInFirstSlot()
        {
            Fund(100);

            var result = shop.TryPurchase(ShopProductIds.HealthPotion);

            Assert.That(result, Is.EqualTo(ShopPurchaseResult.Success));
            Assert.That(wallet.Balance, Is.EqualTo(50));
            Assert.That(shop.GetSlot(0).ProductId, Is.EqualTo(ShopProductIds.HealthPotion));
            Assert.That(shop.GetSlot(0).Count, Is.EqualTo(1));
            Assert.That(shop.GetSlot(1).IsEmpty, Is.True);
        }

        [Test]
        public void Purchase_SameKind_StacksInTheSameSlot()
        {
            Fund(150);

            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.HealthPotion);

            Assert.That(shop.GetSlot(0).Count, Is.EqualTo(2));
            Assert.That(shop.GetSlot(1).IsEmpty, Is.True);
            Assert.That(shop.CountOf(ShopProductIds.HealthPotion), Is.EqualTo(2));
        }

        [Test]
        public void Purchase_NewKinds_TakeFirstFreeNumberAndKeepExistingOnes()
        {
            Fund(1000);

            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.Teleport);
            shop.TryPurchase(ShopProductIds.Shield);

            Assert.That(shop.GetSlot(0).ProductId, Is.EqualTo(ShopProductIds.HealthPotion));
            Assert.That(shop.GetSlot(1).ProductId, Is.EqualTo(ShopProductIds.Teleport));
            Assert.That(shop.GetSlot(2).ProductId, Is.EqualTo(ShopProductIds.Shield));
        }

        [Test]
        public void Purchase_WithoutEnoughCoins_ChangesNothing()
        {
            Fund(49);

            var result = shop.TryPurchase(ShopProductIds.HealthPotion);

            Assert.That(result, Is.EqualTo(ShopPurchaseResult.NotEnoughCoins));
            Assert.That(wallet.Balance, Is.EqualTo(49));
            Assert.That(shop.GetSlot(0).IsEmpty, Is.True);
        }

        [Test]
        public void Purchase_ExactPrice_EmptiesTheWallet()
        {
            Fund(50);

            Assert.That(shop.TryPurchase(ShopProductIds.HealthPotion), Is.EqualTo(ShopPurchaseResult.Success));
            Assert.That(wallet.Balance, Is.Zero);
        }

        [Test]
        public void Purchase_AtHoldLimit_IsRejectedWithoutCharging()
        {
            Fund(50 * 6);
            for (var i = 0; i < 5; i++) shop.TryPurchase(ShopProductIds.HealthPotion);
            var before = wallet.Balance;

            var result = shop.TryPurchase(ShopProductIds.HealthPotion);

            Assert.That(result, Is.EqualTo(ShopPurchaseResult.HoldLimit));
            Assert.That(wallet.Balance, Is.EqualTo(before));
            Assert.That(shop.GetSlot(0).Count, Is.EqualTo(5));
        }

        [Test]
        public void Purchase_NewKindWhenAllSixSlotsAreFull_IsRejectedWithoutCharging()
        {
            // 기본 7종 중 슬롯을 쓰는 상품은 5종뿐이라, 환경 공격(#423) 같은 슬롯 아이템으로 6칸을 채운다.
            Fund(10000);
            Assert.That(shop.TryGrant("env.brazier"), Is.True);
            Assert.That(shop.TryGrant("env.beam"), Is.True);
            Assert.That(shop.TryGrant("env.rift"), Is.True);
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.Teleport);
            shop.TryPurchase(ShopProductIds.Shield);
            var before = wallet.Balance;

            var result = shop.TryPurchase(ShopProductIds.Meteor);

            Assert.That(result, Is.EqualTo(ShopPurchaseResult.SlotsFull));
            Assert.That(wallet.Balance, Is.EqualTo(before));
            Assert.That(shop.CountOf(ShopProductIds.Meteor), Is.Zero);
        }

        [Test]
        public void Purchase_ExistingKindWhenSlotsAreFull_StillStacks()
        {
            Fund(10000);
            shop.TryGrant("env.brazier");
            shop.TryGrant("env.beam");
            shop.TryGrant("env.rift");
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.Teleport);
            shop.TryPurchase(ShopProductIds.Shield);

            Assert.That(shop.TryPurchase(ShopProductIds.Teleport), Is.EqualTo(ShopPurchaseResult.Success));
            Assert.That(shop.CountOf(ShopProductIds.Teleport), Is.EqualTo(2));
        }

        [Test]
        public void ResurrectionTicket_DoesNotUseASlot_AndCapsAtFive()
        {
            Fund(6000);

            for (var i = 0; i < 5; i++)
            {
                Assert.That(shop.TryPurchase(ShopProductIds.ResurrectionTicket), Is.EqualTo(ShopPurchaseResult.Success));
            }

            var sixth = shop.TryPurchase(ShopProductIds.ResurrectionTicket);

            Assert.That(sixth, Is.EqualTo(ShopPurchaseResult.HoldLimit));
            Assert.That(shop.ResurrectionTickets, Is.EqualTo(5));
            Assert.That(wallet.Balance, Is.EqualTo(1000));
            Assert.That(shop.GetSlot(0).IsEmpty, Is.True);
        }

        [Test]
        public void TicketAndMaxHealthUp_DoNotBlockSlotsWhenSlotsAreFull()
        {
            Fund(10000);
            shop.TryGrant("a");
            shop.TryGrant("b");
            shop.TryGrant("c");
            shop.TryGrant("d");
            shop.TryGrant("e");
            shop.TryGrant("f");

            Assert.That(shop.TryPurchase(ShopProductIds.ResurrectionTicket), Is.EqualTo(ShopPurchaseResult.Success));
            Assert.That(shop.TryPurchase(ShopProductIds.MaxHealthUp), Is.EqualTo(ShopPurchaseResult.Success));
        }

        [Test]
        public void MaxHealthUp_StacksBonusAndStopsAtFivePurchases()
        {
            Fund(1000);
            var purchased = new List<ShopProduct>();
            shop.Purchased += purchased.Add;

            for (var i = 0; i < 5; i++)
            {
                Assert.That(shop.TryPurchase(ShopProductIds.MaxHealthUp), Is.EqualTo(ShopPurchaseResult.Success));
            }

            var sixth = shop.TryPurchase(ShopProductIds.MaxHealthUp);

            Assert.That(sixth, Is.EqualTo(ShopPurchaseResult.PurchaseLimit));
            Assert.That(shop.MaxHealthBonus, Is.EqualTo(50f));
            Assert.That(wallet.Balance, Is.EqualTo(500));
            Assert.That(purchased.Count, Is.EqualTo(5));
            Assert.That(shop.GetSlot(0).IsEmpty, Is.True);
        }

        [Test]
        public void Purchase_UnknownProduct_IsRejected()
        {
            Fund(100);

            Assert.That(shop.TryPurchase("nope"), Is.EqualTo(ShopPurchaseResult.UnknownProduct));
            Assert.That(shop.TryPurchase(null), Is.EqualTo(ShopPurchaseResult.UnknownProduct));
            Assert.That(wallet.Balance, Is.EqualTo(100));
        }

        [Test]
        public void Purchase_WithoutWallet_IsRejected()
        {
            var lone = new GameObject("NoWallet").AddComponent<ShopInventory>();
            try
            {
                Assert.That(lone.TryPurchase(ShopProductIds.HealthPotion), Is.EqualTo(ShopPurchaseResult.NoWallet));
            }
            finally
            {
                Object.DestroyImmediate(lone.gameObject);
            }
        }

        [Test]
        public void Changed_FiresOncePerSuccessfulPurchase_AndNotOnRejection()
        {
            Fund(60);
            var changes = 0;
            shop.Changed += () => changes++;

            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.HealthPotion);

            Assert.That(changes, Is.EqualTo(1));
        }

        [Test]
        public void UseSlot_ConsumesOneWhenEffectReportsUsed()
        {
            Fund(100);
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.HealthPotion);
            var calls = 0;
            shop.SetUseEffect(ShopProductIds.HealthPotion, () => { calls++; return true; });

            var result = shop.TryUseSlot(0);

            Assert.That(result, Is.EqualTo(ShopUseResult.Used));
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(shop.GetSlot(0).Count, Is.EqualTo(1));
        }

        [Test]
        public void UseSlot_RejectedEffect_KeepsTheItem()
        {
            Fund(50);
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.SetUseEffect(ShopProductIds.HealthPotion, () => false);

            Assert.That(shop.TryUseSlot(0), Is.EqualTo(ShopUseResult.Rejected));
            Assert.That(shop.GetSlot(0).Count, Is.EqualTo(1));
        }

        [Test]
        public void UseSlot_WithoutRegisteredEffect_KeepsTheItem()
        {
            Fund(50);
            shop.TryPurchase(ShopProductIds.HealthPotion);

            Assert.That(shop.TryUseSlot(0), Is.EqualTo(ShopUseResult.NoEffect));
            Assert.That(shop.GetSlot(0).Count, Is.EqualTo(1));
        }

        [Test]
        public void UseSlot_EmptyOrInvalidSlots_DoNothing()
        {
            Assert.That(shop.TryUseSlot(0), Is.EqualTo(ShopUseResult.EmptySlot));
            Assert.That(shop.TryUseSlot(-1), Is.EqualTo(ShopUseResult.InvalidSlot));
            Assert.That(shop.TryUseSlot(ShopInventory.SlotCount), Is.EqualTo(ShopUseResult.InvalidSlot));
        }

        [Test]
        public void UseSlot_ThrowingEffect_KeepsTheItemAndDoesNotCrash()
        {
            Fund(50);
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.SetUseEffect(ShopProductIds.HealthPotion, () => throw new System.InvalidOperationException("boom"));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, new System.Text.RegularExpressions.Regex("boom"));

            Assert.That(shop.TryUseSlot(0), Is.EqualTo(ShopUseResult.Rejected));
            Assert.That(shop.GetSlot(0).Count, Is.EqualTo(1));
        }

        [Test]
        public void UsingTheLastItem_FreesTheNumber_AndItIsReusedWithoutShiftingOthers()
        {
            Fund(1000);
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.Teleport);
            shop.SetUseEffect(ShopProductIds.HealthPotion, () => true);

            shop.TryUseSlot(0);
            shop.TryPurchase(ShopProductIds.Shield);

            Assert.That(shop.GetSlot(1).ProductId, Is.EqualTo(ShopProductIds.Teleport), "기존 번호는 바뀌지 않는다");
            Assert.That(shop.GetSlot(0).ProductId, Is.EqualTo(ShopProductIds.Shield), "비워진 앞 번호를 재사용한다");
        }

        [Test]
        public void ConsumeTicket_DecrementsAndFailsWhenEmpty()
        {
            Fund(1000);
            shop.TryPurchase(ShopProductIds.ResurrectionTicket);

            Assert.That(shop.TryConsumeResurrectionTicket(), Is.True);
            Assert.That(shop.ResurrectionTickets, Is.Zero);
            Assert.That(shop.TryConsumeResurrectionTicket(), Is.False);
        }

        [Test]
        public void Grant_StacksUpToLimit_AndRejectsBeyondIt()
        {
            for (var i = 0; i < 5; i++) Assert.That(shop.TryGrant("env.brazier"), Is.True);

            Assert.That(shop.TryGrant("env.brazier"), Is.False);
            Assert.That(shop.CountOf("env.brazier"), Is.EqualTo(5));
        }

        [Test]
        public void Grant_WithAllSlotsFull_RejectsNewKindOnly()
        {
            foreach (var id in new[] { "a", "b", "c", "d", "e", "f" }) shop.TryGrant(id);

            Assert.That(shop.CanGrant("g"), Is.False);
            Assert.That(shop.CanGrant("a"), Is.True);
        }

        [Test]
        public void ResetForNewRun_ClearsEverything_ButKeepsRegisteredEffects()
        {
            Fund(5000);
            shop.TryPurchase(ShopProductIds.HealthPotion);
            shop.TryPurchase(ShopProductIds.ResurrectionTicket);
            shop.TryPurchase(ShopProductIds.MaxHealthUp);
            shop.SetUseEffect(ShopProductIds.HealthPotion, () => true);
            var changes = 0;
            shop.Changed += () => changes++;

            shop.ResetForNewRun();

            Assert.That(shop.GetSlot(0).IsEmpty, Is.True);
            Assert.That(shop.ResurrectionTickets, Is.Zero);
            Assert.That(shop.MaxHealthBonus, Is.Zero);
            Assert.That(shop.PurchaseCount(ShopProductIds.MaxHealthUp), Is.Zero);
            Assert.That(changes, Is.EqualTo(1));

            // 새 판에서는 다시 5회까지 살 수 있고, 등록한 효과도 그대로 쓸 수 있다.
            shop.TryPurchase(ShopProductIds.HealthPotion);
            Assert.That(shop.TryUseSlot(0), Is.EqualTo(ShopUseResult.Used));
        }

        [Test]
        public void ResetForNewRun_WhenAlreadyEmpty_DoesNotNotify()
        {
            var changes = 0;
            shop.Changed += () => changes++;

            shop.ResetForNewRun();

            Assert.That(changes, Is.Zero);
        }

        [Test]
        public void CheckPurchaseLimits_ReportsWithoutSpending()
        {
            Fund(50 * 5);
            for (var i = 0; i < 5; i++) shop.TryPurchase(ShopProductIds.HealthPotion);

            Assert.That(shop.CheckPurchaseLimits(ShopProductIds.HealthPotion), Is.EqualTo(ShopPurchaseResult.HoldLimit));
            Assert.That(shop.CheckPurchaseLimits(ShopProductIds.Teleport), Is.EqualTo(ShopPurchaseResult.Success));
            Assert.That(shop.CheckPurchaseLimits("nope"), Is.EqualTo(ShopPurchaseResult.UnknownProduct));
        }
    }
}
