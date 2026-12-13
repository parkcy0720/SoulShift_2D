using System;
using NUnit.Framework;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.Player.Tests
{
    /// <summary>#420 부활권: 만료 판정 정책과 ShopInventory의 슬롯 없는 부활권 수량. Player 코드는 기본 어셈블리라 리플렉션으로 부른다.</summary>
    public sealed class ShopRevivalPolicyTests
    {
        private static readonly Type Policy = Type.GetType("SoulShift.Player.ShopRevivalPolicy, Assembly-CSharp", true);

        private static string Decide(int tickets, bool hasLastBody) =>
            Policy.GetMethod("Decide").Invoke(null, new object[] { tickets, hasLastBody }).ToString();

        [Test]
        public void NoTicketMeansGameOverRegardlessOfHistory()
        {
            Assert.That(Decide(0, true), Is.EqualTo("GameOver"));
            Assert.That(Decide(0, false), Is.EqualTo("GameOver"));
            Assert.That(Decide(-1, true), Is.EqualTo("GameOver"));
        }

        [Test]
        public void TicketWithLastBodyReturnsToThatBody()
        {
            Assert.That(Decide(1, true), Is.EqualTo("ReturnToLastBody"));
            Assert.That(Decide(5, true), Is.EqualTo("ReturnToLastBody"));
        }

        [Test]
        public void TicketWithoutLastBodyExtendsSoul()
        {
            Assert.That(Decide(1, false), Is.EqualTo("ExtendSoul"));
        }

        [Test]
        public void OneTicketPerExpiryAndExtensionIsThirtySecondsWithSafeFallback()
        {
            Assert.That((int)Policy.GetField("TicketsPerExpiry").GetRawConstantValue(), Is.EqualTo(1));
            Assert.That((float)Policy.GetField("DefaultExtendSeconds").GetRawConstantValue(), Is.EqualTo(30f));
            var resolve = Policy.GetMethod("ResolveExtendSeconds");
            Assert.That((float)resolve.Invoke(null, new object[] { 45f }), Is.EqualTo(45f));
            Assert.That((float)resolve.Invoke(null, new object[] { 0f }), Is.EqualTo(30f));
            Assert.That((float)resolve.Invoke(null, new object[] { float.NaN }), Is.EqualTo(30f));
        }

        [Test]
        public void TicketIsPricedAtThousandUsesNoSlotAndIsConsumedOneByOne()
        {
            var go = new GameObject("RevivalShopTest");
            try
            {
                var wallet = go.AddComponent<CoinWallet>();
                var shop = go.AddComponent<ShopInventory>();
                shop.Bind(wallet);
                Assert.That(shop.FindProduct(ShopProductIds.ResurrectionTicket).Price, Is.EqualTo(1000));
                Assert.That(shop.FindProduct(ShopProductIds.ResurrectionTicket).UsesSlot, Is.False);

                wallet.TryAdd(2000);
                Assert.That(shop.TryPurchase(ShopProductIds.ResurrectionTicket), Is.EqualTo(ShopPurchaseResult.Success));
                Assert.That(shop.TryPurchase(ShopProductIds.ResurrectionTicket), Is.EqualTo(ShopPurchaseResult.Success));
                Assert.That(shop.ResurrectionTickets, Is.EqualTo(2));
                for (var i = 0; i < ShopInventory.SlotCount; i++) Assert.That(shop.GetSlot(i).IsEmpty, Is.True, "부활권은 숫자키 슬롯을 쓰지 않는다.");

                Assert.That(shop.TryConsumeResurrectionTicket(), Is.True);
                Assert.That(shop.ResurrectionTickets, Is.EqualTo(1));
                shop.ResetForNewRun();
                Assert.That(shop.ResurrectionTickets, Is.Zero);
                Assert.That(shop.TryConsumeResurrectionTicket(), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
