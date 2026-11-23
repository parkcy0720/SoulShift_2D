using System;
using NUnit.Framework;
using SoulShift.MapEffects;

namespace SoulShift.Mobs.Tests
{
    /// <summary>맵별 잡몹 외형 규칙(#560). Mobs 코드는 기본 어셈블리라 리플렉션으로 부른다.</summary>
    public sealed class MobMapLookPolicyTests
    {
        private static readonly Type Policy = Type.GetType("SoulShift.Mobs.MobMapLookPolicy, Assembly-CSharp", true);
        private static readonly MapEffectMap[] BossMaps = { MapEffectMap.Lava, MapEffectMap.Platform, MapEffectMap.None };

        private static MapEffectMap Resolve(MapEffectMap manager, int themeIndex, MapEffectMap[] bossMaps) =>
            (MapEffectMap)Policy.GetMethod("Resolve").Invoke(null, new object[] { manager, themeIndex, bossMaps });

        private static MapEffectMap Next(MapEffectMap applied, MapEffectMap target, bool spreading) =>
            (MapEffectMap)Policy.GetMethod("NextApplied").Invoke(null, new object[] { applied, target, spreading });

        [Test]
        public void ManagerMapWinsOverThemeBoss()
        {
            Assert.AreEqual(MapEffectMap.ManaRuins, Resolve(MapEffectMap.ManaRuins, 0, BossMaps));
            Assert.AreEqual(MapEffectMap.FearGraveyard, Resolve(MapEffectMap.FearGraveyard, -1, BossMaps));
        }

        [Test]
        public void ThemeBossMapsToItsMapWhenManagerHasNone()
        {
            Assert.AreEqual(MapEffectMap.Lava, Resolve(MapEffectMap.None, 0, BossMaps), "철쇄 집행관 = 용암");
            Assert.AreEqual(MapEffectMap.Platform, Resolve(MapEffectMap.None, 1, BossMaps), "영혼 감찰관 = 발판");
            Assert.AreEqual(MapEffectMap.None, Resolve(MapEffectMap.None, 2, BossMaps), "영혼 사냥꾼은 맵을 계속 바꾸므로 관리자가 알려 준다");
        }

        [TestCase(-1)]
        [TestCase(3)]
        [TestCase(99)]
        public void NoThemeOrOutOfRangeIsForest(int themeIndex)
        {
            Assert.AreEqual(MapEffectMap.None, Resolve(MapEffectMap.None, themeIndex, BossMaps));
        }

        [Test]
        public void MissingBossMapsIsForest()
        {
            Assert.AreEqual(MapEffectMap.None, Resolve(MapEffectMap.None, 0, null));
        }

        [Test]
        public void SpreadingKeepsCurrentLookAndFinishingAppliesTarget()
        {
            Assert.AreEqual(MapEffectMap.None, Next(MapEffectMap.None, MapEffectMap.Lava, true), "퍼지는 중에는 숲 외형 유지");
            Assert.AreEqual(MapEffectMap.Lava, Next(MapEffectMap.None, MapEffectMap.Lava, false), "퍼짐이 끝나면 용암 외형");
            Assert.AreEqual(MapEffectMap.Lava, Next(MapEffectMap.Lava, MapEffectMap.None, true), "숲으로 돌아가는 중에도 끝나기 전까지 유지");
            Assert.AreEqual(MapEffectMap.None, Next(MapEffectMap.Lava, MapEffectMap.None, false), "끝나면 숲 외형으로 원복");
        }
    }
}
