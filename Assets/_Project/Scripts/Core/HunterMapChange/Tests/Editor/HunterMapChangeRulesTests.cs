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

        private static Type Spread => Type.GetType("SoulShift.HunterMapChange.HunterMapSpreadRules, Assembly-CSharp", true);
        private static float S(string name, params object[] args) => (float)Spread.GetMethod(name).Invoke(null, args);

        [Test]
        public void SpreadFront_StartsAtTheBoss_GrowsOutward_CoversTheScreenThenTheWholeArena()
        {
            Assert.That(S("FrontRadius", 0f, 1.2f, 13f, 60f), Is.EqualTo(1.2f).Within(1e-4f));
            Assert.That(S("FrontRadius", .75f, 1.2f, 13f, 60f), Is.EqualTo(13f).Within(1e-4f), "most of the time is spent on screen");
            Assert.That(S("FrontRadius", 1f, 1.2f, 13f, 60f), Is.EqualTo(60f).Within(1e-4f));
            Assert.That(S("FrontRadius", 5f, 1.2f, 13f, 60f), Is.EqualTo(60f).Within(1e-4f));
            var last = 0f;
            for (var i = 0; i <= 100; i++)
            {
                var radius = S("FrontRadius", i / 100f, 1.2f, 13f, 60f);
                Assert.That(radius, Is.GreaterThanOrEqualTo(last), "the front never moves back");
                last = radius;
            }
        }

        [TestCase(0.016f, 0.016f)] [TestCase(0.05f, 0.05f)] [TestCase(0.4f, 0.05f)]
        public void TheFrameThatBuiltAMap_DoesNotSkipTheCinematic(float frameSeconds, float expected) =>
            Assert.That(S("CinematicStep", frameSeconds, true), Is.EqualTo(expected).Within(1e-5f), "building a heavy map must not eat the start of the spread");

        [TestCase(0.016f)] [TestCase(0.12f)] [TestCase(0.4f)]
        public void OtherFrames_KeepRealTime_SoTheApprovedDurationHoldsAtLowFrameRates(float frameSeconds) =>
            Assert.That(S("CinematicStep", frameSeconds, false), Is.EqualTo(frameSeconds).Within(1e-5f));

        [Test]
        public void TileFlip_FoldsTheOldFaceAway_ThenUnfoldsTheNewFace()
        {
            Assert.That(S("FlipProgress", 8f, 5f, 3f), Is.Zero, "ahead of the front");
            Assert.That(S("FlipProgress", 3.5f, 5f, 3f), Is.EqualTo(.5f).Within(1e-4f));
            Assert.That(S("FlipProgress", 3f, 20f, 3f), Is.EqualTo(1f), "behind the front");
            Assert.That(S("OldFace", 0f), Is.EqualTo(1f)); Assert.That(S("NewFace", 0f), Is.Zero);
            Assert.That(S("OldFace", .25f), Is.InRange(.1f, .9f)); Assert.That(S("NewFace", .25f), Is.Zero);
            Assert.That(S("OldFace", .75f), Is.Zero); Assert.That(S("NewFace", .75f), Is.InRange(.1f, .9f));
            Assert.That(S("OldFace", 1f), Is.Zero); Assert.That(S("NewFace", 1f), Is.EqualTo(1f));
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
