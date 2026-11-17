using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Bosses.Tests
{
    /// <summary>보스 상자 규칙(#421). 수치는 시험값이며 Inspector(BossChestSettings)로 바꾼다.</summary>
    public sealed class BossChestRulesTests
    {
        [Test]
        public void Mid1_Is10CoinsOf10_AndPotion30()
        {
            Assert.IsTrue(BossChestRules.TryGetTier(BossChestRules.DefaultTiers(), 0, false, out var tier));
            Assert.AreEqual(10, tier.coinCount);
            Assert.AreEqual(10, tier.coinValue);
            Assert.AreEqual(100, tier.TotalCoins);
            Assert.AreEqual(30, tier.potionHeal);
        }

        [Test]
        public void Mid2_Is50CoinsOf10_AndPotion50()
        {
            Assert.IsTrue(BossChestRules.TryGetTier(BossChestRules.DefaultTiers(), 1, false, out var tier));
            Assert.AreEqual(50, tier.coinCount);
            Assert.AreEqual(10, tier.coinValue);
            Assert.AreEqual(500, tier.TotalCoins);
            Assert.AreEqual(50, tier.potionHeal);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void FinalBoss_NeverGetsChest(int index) =>
            Assert.IsFalse(BossChestRules.TryGetTier(BossChestRules.DefaultTiers(), index, true, out _));

        [TestCase(2)]
        [TestCase(-1)]
        [TestCase(99)]
        public void UnknownIndex_GetsNoChest(int index) =>
            Assert.IsFalse(BossChestRules.TryGetTier(BossChestRules.DefaultTiers(), index, false, out _));

        [Test]
        public void NullTiers_GetNoChest() => Assert.IsFalse(BossChestRules.TryGetTier(null, 0, false, out _));

        [Test]
        public void CustomTiers_AreHonored()
        {
            var tiers = new[] { new BossChestTier(1, 3, 7, 11) };
            Assert.IsTrue(BossChestRules.TryGetTier(tiers, 1, false, out var tier));
            Assert.AreEqual(21, tier.TotalCoins);
            Assert.AreEqual(11, tier.potionHeal);
            Assert.IsFalse(BossChestRules.TryGetTier(tiers, 0, false, out _));
        }

        [Test]
        public void DropsOnlyOnFirstOpen()
        {
            Assert.IsTrue(BossChestRules.ShouldGenerateDrops(false));
            Assert.IsFalse(BossChestRules.ShouldGenerateDrops(true));
        }

        [Test]
        public void OpenRange_IsTwoUnits_LikePossession()
        {
            Assert.AreEqual(2f, BossChestRules.OpenRange);
            Assert.IsTrue(BossChestRules.IsInOpenRange(4f));
            Assert.IsTrue(BossChestRules.IsInOpenRange(3.61f)); // 1.9유닛
            Assert.IsFalse(BossChestRules.IsInOpenRange(4.01f));
        }

        [Test]
        public void SelectionLocksOnlyWhenListenerExists()
        {
            Assert.IsTrue(BossChestRules.ShouldLockSelection(true));
            Assert.IsFalse(BossChestRules.ShouldLockSelection(false), "구독자가 없으면 보류로 둬서 재개봉 가능");
        }

        [Test]
        public void RewardDelivered_OnlyWhenSpawnCompleted()
        {
            Assert.IsTrue(BossChestRules.IsRewardDelivered(true));
            Assert.IsFalse(BossChestRules.IsRewardDelivered(false), "실패한 개봉은 지급 완료로 기록하지 않는다");
        }

        [Test]
        public void OpenInfo_CarriesProgress_DefaultNull()
        {
            var tier = new BossChestTier(0, 10, 10, 30);
            Assert.IsNull(new BossChestOpenInfo(0, Vector2.zero, tier).Progress);
            var progress = new BossChestRewardProgress { CoinsSpawned = 3 };
            Assert.AreSame(progress, new BossChestOpenInfo(0, Vector2.zero, tier, progress).Progress);
        }
    }
}
