#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SoulShift.MapEffects;

namespace SoulShift.HunterMapChange.Tests
{
    /// <summary>#552: 맵 선택(첫 맵 랜덤·직전 맵 제외)과 연출 단계·시간 규칙.</summary>
    public sealed class HunterMapChangeRulesTests
    {
        private static Type Rules => Type.GetType("SoulShift.HunterMapChange.HunterMapChangeRules, Assembly-CSharp", true);
        private static Type PhaseType => Type.GetType("SoulShift.HunterMapChange.HunterMapChangePhase, Assembly-CSharp", true);

        private static T Const<T>(string name) => (T)Rules.GetField(name).GetValue(null);
        private static T Call<T>(string name, params object[] args) => (T)Rules.GetMethod(name).Invoke(null, args);
        private static string Phase(float elapsed) => Call<object>("PhaseAt", elapsed).ToString();

        private static readonly List<MapEffectMap> All = new List<MapEffectMap>
        {
            MapEffectMap.Lava, MapEffectMap.Platform, MapEffectMap.FearGraveyard, MapEffectMap.ManaRuins,
        };

        [Test]
        public void ApprovedValues_ThirtySecondCycle_TwoPointFiveSecondTransition()
        {
            Assert.That(Const<float>("IntervalSeconds"), Is.EqualTo(30f));
            Assert.That(Const<float>("RaiseSeconds"), Is.EqualTo(0.7f));
            Assert.That(Const<float>("FlashSeconds"), Is.EqualTo(0.3f));
            Assert.That(Const<float>("SpreadSeconds"), Is.EqualTo(1.5f));
            Assert.That(Const<float>("TransitionSeconds"), Is.EqualTo(2.5f).Within(1e-5f));
        }

        [TestCase(0f, "Raise")] [TestCase(0.69f, "Raise")] [TestCase(0.7f, "Flash")] [TestCase(0.99f, "Flash")]
        [TestCase(1.0f, "Spread")] [TestCase(2.49f, "Spread")] [TestCase(2.5f, "None")] [TestCase(9f, "None")]
        public void PhaseFollowsRaiseFlashSpread(float elapsed, string expected) => Assert.That(Phase(elapsed), Is.EqualTo(expected));

        [Test]
        public void SpreadProgress_IsZeroUntilSpreadStarts_ThenRampsToOne()
        {
            Assert.That(Call<float>("SpreadProgress", 0.5f), Is.Zero);
            Assert.That(Call<float>("SpreadProgress", 1.0f), Is.Zero);
            Assert.That(Call<float>("SpreadProgress", 1.75f), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(Call<float>("SpreadProgress", 2.5f), Is.EqualTo(1f));
            Assert.That(Call<float>("SpreadProgress", 99f), Is.EqualTo(1f));
        }

        [Test]
        public void FirstMap_IsRandomAmongAllFour_AndReproducibleBySeed()
        {
            var seen = new HashSet<MapEffectMap>();
            var rng = new System.Random(552);
            for (var i = 0; i < 400; i++) seen.Add(Call<MapEffectMap>("PickFirst", All, rng));
            Assert.That(seen.SetEquals(All), Is.True, "every one of the four maps can be the first map");
            Assert.That(Call<MapEffectMap>("PickFirst", All, new System.Random(1)), Is.EqualTo(Call<MapEffectMap>("PickFirst", All, new System.Random(1))));
            Assert.That(Call<MapEffectMap>("PickFirst", new List<MapEffectMap>(), new System.Random(1)), Is.EqualTo(MapEffectMap.None));
        }

        [Test]
        public void NextMap_NeverRepeatsTheCurrentOne_AndPicksAmongTheOtherThree()
        {
            var rng = new System.Random(7);
            foreach (var current in All)
            {
                var seen = new Dictionary<MapEffectMap, int>();
                for (var i = 0; i < 600; i++)
                {
                    var next = Call<MapEffectMap>("PickNext", All, current, rng);
                    Assert.That(next, Is.Not.EqualTo(current), "the previous map is excluded");
                    seen[next] = seen.TryGetValue(next, out var count) ? count + 1 : 1;
                }

                Assert.That(seen.Count, Is.EqualTo(3), "all three other maps are reachable from " + current);
                Assert.That(seen.Values.Min(), Is.GreaterThan(120), "roughly uniform among the three");
            }
        }

        [Test]
        public void NextMap_WithOnlyTheCurrentMapAvailable_KeepsIt_AndIgnoresDuplicates()
        {
            var rng = new System.Random(3);
            Assert.That(Call<MapEffectMap>("PickNext", new List<MapEffectMap> { MapEffectMap.ManaRuins }, MapEffectMap.ManaRuins, rng), Is.EqualTo(MapEffectMap.ManaRuins));
            for (var i = 0; i < 50; i++)
                Assert.That(Call<MapEffectMap>("PickNext", new List<MapEffectMap> { MapEffectMap.ManaRuins, MapEffectMap.ManaRuins, MapEffectMap.FearGraveyard }, MapEffectMap.ManaRuins, rng),
                    Is.EqualTo(MapEffectMap.FearGraveyard));
        }

        [Test]
        public void TransitionStarts_OnlyAfterThirtySeconds_AndNotWhileABossAttackIsRunning()
        {
            Assert.That(Call<bool>("ShouldBegin", 29.99f, false), Is.False);
            Assert.That(Call<bool>("ShouldBegin", 30f, false), Is.True);
            Assert.That(Call<bool>("ShouldBegin", 45f, true), Is.False, "waits until the running boss attack ends");
            Assert.That(Call<bool>("ShouldBegin", 45f, false), Is.True);
        }
    }
}
#endif
