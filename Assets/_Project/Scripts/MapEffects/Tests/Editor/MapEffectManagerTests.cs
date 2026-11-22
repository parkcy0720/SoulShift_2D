using System.Collections.Generic;
using NUnit.Framework;

namespace SoulShift.MapEffects.Tests
{
    public sealed class MapEffectManagerTests
    {
        private sealed class FakeEffect : IMapEffect
        {
            public static readonly List<FakeEffect> Alive = new List<FakeEffect>();
            public int Applies, Removes, Pauses, Resumes;
            public float Ticked;
            public MapEffectMap Map;
            public void Apply(IMapEffectContext c) { Applies++; Map = c.Map; Alive.Add(this); }
            public void Remove() { if (Alive.Remove(this)) Removes++; }
            public void Pause() => Pauses++;
            public void Resume() => Resumes++;
            public void Tick(float dt) => Ticked += dt;
        }

        private static readonly MapEffectMap[] Maps = { MapEffectMap.Lava, MapEffectMap.Platform, MapEffectMap.FearGraveyard, MapEffectMap.ManaRuins };
        private static readonly MapEffectBody[] Bodies = { MapEffectBody.Knight, MapEffectBody.Mage, MapEffectBody.Assassin, MapEffectBody.Golem, MapEffectBody.Soul };

        private MapEffectManager manager;
        private List<FakeEffect> created;

        [SetUp]
        public void SetUp()
        {
            FakeEffect.Alive.Clear();
            created = new List<FakeEffect>();
            manager = new MapEffectManager();
            foreach (var m in Maps)
                manager.Register(m, () => { var e = new FakeEffect(); created.Add(e); return e; });
        }

        [Test]
        public void ImmunityTable_AllBodiesAndMaps()
        {
            // 열 순서: 기사, 마법사, 암살자, 골렘, 영혼
            var expected = new Dictionary<MapEffectMap, bool[]>
            {
                { MapEffectMap.Lava,          new[] { false, false, false, true,  true } },
                { MapEffectMap.Platform,      new[] { false, false, true,  false, true } },
                { MapEffectMap.FearGraveyard, new[] { true,  false, false, false, true } },
                { MapEffectMap.ManaRuins,     new[] { false, true,  false, false, true } },
            };
            foreach (var map in Maps)
                for (var i = 0; i < Bodies.Length; i++)
                    Assert.AreEqual(expected[map][i], MapImmunity.IsImmune(map, Bodies[i]), map + " / " + Bodies[i]);
        }

        [Test]
        public void Immunity_NoneMapAndUnknownBody_NeverImmune()
        {
            foreach (var b in Bodies) Assert.IsFalse(MapImmunity.IsImmune(MapEffectMap.None, b), b.ToString());
            foreach (var m in Maps) Assert.IsFalse(MapImmunity.IsImmune(m, MapEffectBody.Unknown), m.ToString());
        }

        [Test]
        public void BodyFromId_MapsIdsAndSoul()
        {
            Assert.AreEqual(MapEffectBody.Knight, MapImmunity.BodyFromId("knight", false));
            Assert.AreEqual(MapEffectBody.Mage, MapImmunity.BodyFromId("mage", false));
            Assert.AreEqual(MapEffectBody.Assassin, MapImmunity.BodyFromId("assassin", false));
            Assert.AreEqual(MapEffectBody.Golem, MapImmunity.BodyFromId("golem", false));
            Assert.AreEqual(MapEffectBody.Soul, MapImmunity.BodyFromId("knight", true));
            Assert.AreEqual(MapEffectBody.Unknown, MapImmunity.BodyFromId(null, false));
            Assert.AreEqual(MapEffectBody.Unknown, MapImmunity.BodyFromId("slime", false));
        }

        [Test]
        public void Context_ReflectsCurrentBodyImmunity_OnlyForThatMap()
        {
            manager.SetMap(MapEffectMap.Lava);
            manager.SetBody(MapEffectBody.Knight);
            Assert.IsFalse(manager.IsImmune);
            manager.SetBody(MapEffectBody.Golem);
            Assert.IsTrue(manager.IsImmune);
            manager.SetMap(MapEffectMap.FearGraveyard);
            Assert.IsFalse(manager.IsImmune, "골렘은 용암에만 면역이다.");
        }

        [Test]
        public void SetMap_RemovesPreviousEffect_NothingLeft()
        {
            foreach (var first in Maps)
                foreach (var second in Maps)
                {
                    if (first == second) continue;
                    FakeEffect.Alive.Clear();
                    var m = new MapEffectManager();
                    foreach (var k in Maps) m.Register(k, () => new FakeEffect());
                    m.SetMap(first);
                    var old = (FakeEffect)m.ActiveEffect;
                    m.SetMap(second);
                    var label = first + "->" + second;
                    Assert.AreEqual(1, old.Removes, label);
                    Assert.AreEqual(1, FakeEffect.Alive.Count, label);
                    Assert.AreEqual(second, ((FakeEffect)m.ActiveEffect).Map, label);
                }
        }

        [Test]
        public void SetMap_SameMapTwice_AppliesOnce()
        {
            Assert.IsTrue(manager.SetMap(MapEffectMap.Lava));
            Assert.IsFalse(manager.SetMap(MapEffectMap.Lava));
            Assert.AreEqual(1, created.Count);
            Assert.AreEqual(1, created[0].Applies);
            Assert.AreEqual(0, created[0].Removes);
        }

        [Test]
        public void ClearMap_RemovesEffect()
        {
            manager.SetMap(MapEffectMap.ManaRuins);
            manager.ClearMap();
            Assert.AreEqual(MapEffectMap.None, manager.Map);
            Assert.IsNull(manager.ActiveEffect);
            Assert.AreEqual(0, FakeEffect.Alive.Count);
        }

        [Test]
        public void Pause_StopsTick_ResumeContinues()
        {
            manager.SetMap(MapEffectMap.Lava);
            var e = created[0];
            manager.Tick(1f);
            manager.HoldPause("menu");
            manager.Tick(5f);
            Assert.AreEqual(1f, e.Ticked);
            Assert.AreEqual(1, e.Pauses);
            manager.ReleasePause("menu");
            manager.Tick(2f);
            Assert.AreEqual(3f, e.Ticked);
            Assert.AreEqual(1, e.Resumes);
        }

        [Test]
        public void Pause_MultipleReasons_ResumeOnlyWhenAllReleased()
        {
            manager.SetMap(MapEffectMap.Platform);
            var e = created[0];
            manager.HoldPause("menu");
            manager.HoldPause("menu");
            manager.HoldPause("transition");
            manager.ReleasePause("menu");
            Assert.IsTrue(manager.IsPaused);
            manager.Tick(1f);
            Assert.AreEqual(0f, e.Ticked);
            manager.ReleasePause("transition");
            Assert.IsFalse(manager.IsPaused);
            Assert.AreEqual(1, e.Pauses);
            Assert.AreEqual(1, e.Resumes);
        }

        [Test]
        public void MapChangedWhilePaused_NewEffectStartsPaused()
        {
            manager.SetMap(MapEffectMap.Lava);
            manager.HoldPause("transition");
            manager.SetMap(MapEffectMap.ManaRuins);
            var e = created[1];
            Assert.AreEqual(1, e.Pauses);
            manager.Tick(1f);
            Assert.AreEqual(0f, e.Ticked);
            manager.ReleasePause("transition");
            Assert.AreEqual(1, e.Resumes);
            Assert.AreEqual(1, FakeEffect.Alive.Count);
        }

        [Test]
        public void ResetRun_RemovesEffect_ClearsMapPauseAndBody()
        {
            manager.SetMap(MapEffectMap.FearGraveyard);
            manager.SetBody(MapEffectBody.Mage);
            manager.HoldPause("menu");
            manager.ResetRun();
            Assert.AreEqual(MapEffectMap.None, manager.Map);
            Assert.IsNull(manager.ActiveEffect);
            Assert.AreEqual(0, FakeEffect.Alive.Count);
            Assert.IsFalse(manager.IsPaused);
            Assert.AreEqual(MapEffectBody.Soul, manager.CurrentBody);
            Assert.IsTrue(manager.SetMap(MapEffectMap.Lava), "등록은 유지되어 새 판에서 다시 적용된다.");
            Assert.AreEqual(1, FakeEffect.Alive.Count);
        }

        [Test]
        public void UnregisteredMap_RemovesOldEffect_NoCrash()
        {
            FakeEffect.Alive.Clear();
            var m = new MapEffectManager();
            m.Register(MapEffectMap.Lava, () => new FakeEffect());
            m.SetMap(MapEffectMap.Lava);
            m.SetMap(MapEffectMap.Platform);
            Assert.AreEqual(MapEffectMap.Platform, m.Map);
            Assert.IsNull(m.ActiveEffect);
            Assert.AreEqual(0, FakeEffect.Alive.Count);
        }

        [Test]
        public void BodyChanged_EventFiresOnlyOnChange()
        {
            var count = 0;
            manager.BodyChanged += _ => count++;
            manager.SetBody(MapEffectBody.Knight);
            manager.SetBody(MapEffectBody.Knight);
            Assert.AreEqual(1, count);
        }
    }
}
