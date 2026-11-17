using NUnit.Framework;
using SoulShift.EnvironmentAttacks;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.ShopSlotWiring.Tests
{
    /// <summary>상점 슬롯 연결 정책(상품 값 → 실행기 수치, 환경 공격 키) 시험.</summary>
    public sealed class ShopSlotWiringRulesTests
    {
        private static ShopProduct Default(string id)
        {
            foreach (var product in ShopProduct.CreateDefaults())
            {
                if (product.Id == id) return product;
            }

            Assert.Fail(id);
            return null;
        }

        [Test]
        public void Meteor_ProductAmountBecomesDamage_OtherValuesKeepExecutor()
        {
            var ok = ShopSlotWiringRules.TryBuildMeteorSettings(Default(ShopProductIds.Meteor), 8, 0.12f, 2f,
                out var count, out var interval, out var radius, out var damage);

            Assert.That(ok, Is.True);
            Assert.That(damage, Is.EqualTo(40f), "상품 데이터가 기준");
            Assert.That(count, Is.EqualTo(8));
            Assert.That(interval, Is.EqualTo(0.12f));
            Assert.That(radius, Is.EqualTo(2f));
        }

        [Test]
        public void Meteor_ChangedProductAmount_IsFollowed()
        {
            var product = new ShopProduct(ShopProductIds.Meteor, ShopProductKind.Meteor, "메테오", 160, amount: 75f);
            Assert.That(ShopSlotWiringRules.TryBuildMeteorSettings(product, 8, 0.12f, 2f, out _, out _, out _, out var damage), Is.True);
            Assert.That(damage, Is.EqualTo(75f));
        }

        [Test]
        public void Meteor_NullWrongKindOrNonPositiveAmount_FallsBackToExecutorValues()
        {
            Assert.That(ShopSlotWiringRules.TryBuildMeteorSettings(null, 8, 0.12f, 2f, out _, out _, out _, out _), Is.False);
            Assert.That(ShopSlotWiringRules.TryBuildMeteorSettings(Default(ShopProductIds.Freeze), 8, 0.12f, 2f, out _, out _, out _, out _), Is.False);
            var zero = new ShopProduct(ShopProductIds.Meteor, ShopProductKind.Meteor, "메테오", 160, amount: 0f);
            Assert.That(ShopSlotWiringRules.TryBuildMeteorSettings(zero, 8, 0.12f, 2f, out _, out _, out _, out _), Is.False);
        }

        [Test]
        public void Meteor_InvalidExecutorValues_AreRejected()
        {
            Assert.That(ShopSlotWiringRules.TryBuildMeteorSettings(Default(ShopProductIds.Meteor), 0, 0.12f, 2f, out _, out _, out _, out _), Is.False);
        }

        [Test]
        public void Freeze_ProductDurationIsUsed_InvalidIsRejected()
        {
            Assert.That(ShopSlotWiringRules.TryGetFreezeSeconds(Default(ShopProductIds.Freeze), out var seconds), Is.True);
            Assert.That(seconds, Is.EqualTo(5f));

            Assert.That(ShopSlotWiringRules.TryGetFreezeSeconds(null, out _), Is.False);
            Assert.That(ShopSlotWiringRules.TryGetFreezeSeconds(Default(ShopProductIds.Meteor), out _), Is.False);
            var zero = new ShopProduct(ShopProductIds.Freeze, ShopProductKind.Freeze, "얼리기", 200, durationSeconds: 0f);
            Assert.That(ShopSlotWiringRules.TryGetFreezeSeconds(zero, out _), Is.False);
        }

        [Test]
        public void EnvironmentIds_AreUnique_Prefixed_AndRoundTrip()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (EnvironmentAttackKind kind in System.Enum.GetValues(typeof(EnvironmentAttackKind)))
            {
                var id = ShopSlotWiringRules.EnvironmentItemId(kind);
                Assert.That(id, Does.StartWith(ShopSlotWiringRules.EnvironmentPrefix));
                Assert.That(seen.Add(id), Is.True, "키 중복 없음");
                Assert.That(ShopSlotWiringRules.TryParseEnvironmentItemId(id, out var parsed), Is.True);
                Assert.That(parsed, Is.EqualTo(kind));
            }
        }

        [Test]
        public void EnvironmentIds_DoNotCollideWithShopProducts_AndInvalidKindHasNoId()
        {
            foreach (var product in ShopProduct.CreateDefaults())
            {
                Assert.That(ShopSlotWiringRules.TryParseEnvironmentItemId(product.Id, out _), Is.False, product.Id);
            }

            Assert.That(ShopSlotWiringRules.EnvironmentItemId((EnvironmentAttackKind)9), Is.Null);
            Assert.That(ShopSlotWiringRules.TryParseEnvironmentItemId(null, out _), Is.False);
        }

        [Test]
        public void ClassifyGrant_DistinguishesKindFullFromSlotsFull()
        {
            Assert.That(ShopSlotWiringRules.ClassifyGrant(5, true, 5), Is.EqualTo(EnvironmentGrantResult.KindFull));
            Assert.That(ShopSlotWiringRules.ClassifyGrant(5, false, 5), Is.EqualTo(EnvironmentGrantResult.KindFull), "가진 종류가 가득이면 빈 슬롯과 무관");
            Assert.That(ShopSlotWiringRules.ClassifyGrant(0, false, 5), Is.EqualTo(EnvironmentGrantResult.SlotsFull));
            Assert.That(ShopSlotWiringRules.ClassifyGrant(0, true, 5), Is.EqualTo(EnvironmentGrantResult.Granted));
            Assert.That(ShopSlotWiringRules.ClassifyGrant(3, false, 5), Is.EqualTo(EnvironmentGrantResult.Granted), "가진 종류는 6칸 가득이어도 지급");
        }
    }
}
