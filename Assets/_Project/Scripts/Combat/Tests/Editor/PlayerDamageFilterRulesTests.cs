using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.Combat.Tests
{
    public sealed class PlayerDamageFilterRulesTests
    {
        private sealed class Stub : IPlayerDamageFilter
        {
            private readonly System.Func<PlayerDamageContext, float> filter;
            public Stub(int order, System.Func<PlayerDamageContext, float> filter) { Order = order; this.filter = filter; }
            public int Order { get; }
            public int Calls { get; private set; }
            public PlayerDamageContext LastContext { get; private set; }
            public float Filter(in PlayerDamageContext context) { Calls++; LastContext = context; return filter(context); }
        }

        [TestCase(5f, 10f, 5f)]
        [TestCase(0f, 10f, 0f)]
        [TestCase(-3f, 10f, 0f)]
        [TestCase(20f, 10f, 10f)]
        [TestCase(float.NaN, 10f, 10f)]
        [TestCase(float.PositiveInfinity, 10f, 10f)]
        public void Sanitize_ClampsToCurrent(float returned, float current, float expected) =>
            Assert.AreEqual(expected, PlayerDamageFilterRules.Sanitize(returned, current));

        [Test]
        public void SortByOrder_LowestFirstAndStableForTies()
        {
            var a = new Stub(0, c => c.CurrentAmount);
            var b = new Stub(-100, c => c.CurrentAmount);
            var c2 = new Stub(0, c => c.CurrentAmount);
            var list = new List<IPlayerDamageFilter> { a, b, c2 };
            PlayerDamageFilterRules.SortByOrder(list);
            Assert.AreSame(b, list[0]);
            Assert.AreSame(a, list[1]);
            Assert.AreSame(c2, list[2]);
        }

        [Test]
        public void Resolve_NoFiltersKeepsAmount()
        {
            Assert.AreEqual(10f, PlayerDamageFilterRules.Resolve(null, 10f, null));
            Assert.AreEqual(10f, PlayerDamageFilterRules.Resolve(new List<IPlayerDamageFilter>(), 10f, null));
        }

        [Test]
        public void Resolve_ChainsReductionsAndKeepsOriginalAmountInContext()
        {
            var first = new Stub(0, c => c.CurrentAmount * 0.8f);
            var second = new Stub(1, c => c.CurrentAmount - 1f);
            var source = new GameObject("attacker");
            try
            {
                var result = PlayerDamageFilterRules.Resolve(new List<IPlayerDamageFilter> { first, second }, 10f, source);
                Assert.AreEqual(7f, result, 0.0001f);
                Assert.AreEqual(10f, second.LastContext.OriginalAmount);
                Assert.AreEqual(8f, second.LastContext.CurrentAmount, 0.0001f);
                Assert.AreSame(source, second.LastContext.Source);
            }
            finally { Object.DestroyImmediate(source); }
        }

        [Test]
        public void Resolve_FullBlockSkipsLaterFilters()
        {
            var block = new Stub(-100, c => 0f);
            var later = new Stub(0, c => c.CurrentAmount);
            Assert.AreEqual(0f, PlayerDamageFilterRules.Resolve(new List<IPlayerDamageFilter> { block, later }, 10f, null));
            Assert.AreEqual(0, later.Calls);
        }

        [Test]
        public void Resolve_FilterCannotIncreaseDamage()
        {
            var bad = new Stub(0, c => c.CurrentAmount * 3f);
            Assert.AreEqual(10f, PlayerDamageFilterRules.Resolve(new List<IPlayerDamageFilter> { bad }, 10f, null));
        }

        [Test]
        public void DamageInfo_ReflectedFlagDefaultsFalse()
        {
            Assert.IsFalse(new DamageInfo(5f).IsReflected);
            Assert.IsFalse(new DamageInfo(5f, null, ImpactStyle.Heavy).IsReflected);
            Assert.IsTrue(new DamageInfo(5f, null, ImpactStyle.Heavy, true).IsReflected);
        }
    }
}
