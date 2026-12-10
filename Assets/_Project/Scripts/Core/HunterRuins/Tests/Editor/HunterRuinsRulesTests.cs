#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.HunterRuins.Tests
{
    /// <summary>#551: 마력 유적 배치 규칙, 문양 위치·피해·크기 규칙, 승인 PNG 임포트·문양 크기 측정.</summary>
    public sealed class HunterRuinsRulesTests
    {
        private static Type Layout => Type.GetType("SoulShift.HunterRuins.HunterRuinsLayout, Assembly-CSharp", true);
        private static Type PropType => Type.GetType("SoulShift.HunterRuins.HunterRuinsProp, Assembly-CSharp", true);
        private static Type Rules => Type.GetType("SoulShift.HunterRuins.HunterRuinsGlyphRules, Assembly-CSharp", true);

        private static T Const<T>(string name) => (T)Rules.GetField(name).GetValue(null);
        private static T Call<T>(string name, params object[] args) => (T)Rules.GetMethod(name).Invoke(null, args);

        // ---- 배치 ------------------------------------------------------------------------------------------------

        private readonly struct Item
        {
            public readonly string Prop; public readonly Vector2 Position; public readonly bool Solid; public readonly string Layer;
            public Item(string prop, Vector2 position, bool solid, string layer) { Prop = prop; Position = position; Solid = solid; Layer = layer; }
        }

        private static List<Item> Build(Vector2 size)
        {
            var list = (IEnumerable)Layout.GetMethod("Build").Invoke(null, new object[] { size });
            var result = new List<Item>();
            foreach (var placement in list)
            {
                var type = placement.GetType();
                result.Add(new Item(type.GetField("Prop").GetValue(placement).ToString(), (Vector2)type.GetField("Position").GetValue(placement),
                    (bool)type.GetProperty("IsSolid").GetValue(placement), type.GetProperty("Layer").GetValue(placement).ToString()));
            }

            return result;
        }

        private static bool TryCollider(string prop, out Vector2 size)
        {
            var args = new object[] { Enum.Parse(PropType, prop), null };
            var found = (bool)Layout.GetMethod("TryGetCollider").Invoke(null, args);
            size = found ? (Vector2)args[1] : Vector2.zero;
            return found;
        }

        private static readonly Vector2[] Sizes = { new Vector2(40, 28), new Vector2(50, 34) };

        [TestCaseSource(nameof(Sizes))]
        public void SolidStructuresStayOutsideTheOpenCenter_AndEveryPropIsInsideTheArena(Vector2 size)
        {
            var scale = new Vector2(size.x / 40f, size.y / 28f);
            var open = new Rect(-14f * scale.x, -8f * scale.y, 28f * scale.x, 16f * scale.y);
            var items = Build(size);
            Assert.That(items.Count, Is.GreaterThan(60));
            foreach (var item in items)
            {
                Assert.That(Mathf.Abs(item.Position.x), Is.LessThanOrEqualTo(size.x * .5f), item.Prop);
                Assert.That(Mathf.Abs(item.Position.y), Is.LessThanOrEqualTo(size.y * .5f), item.Prop);
                if (!item.Solid) continue;
                Assert.That(TryCollider(item.Prop, out var box), Is.True, item.Prop);
                var footprint = Rect.MinMaxRect(item.Position.x - box.x * .5f, item.Position.y, item.Position.x + box.x * .5f, item.Position.y + box.y);
                Assert.That(footprint.Overlaps(open), Is.False, item.Prop + " blocks the central combat space at " + item.Position);
            }
        }

        [Test]
        public void OnlyTallStructuresHaveColliders_RubbleFlagstonesAndWiringArePassable()
        {
            foreach (var item in Build(new Vector2(40, 28)))
            {
                var hasCollider = TryCollider(item.Prop, out _);
                Assert.That(hasCollider, Is.EqualTo(item.Solid), item.Prop);
                Assert.That(item.Solid, Is.EqualTo(item.Layer == "Tall"), item.Prop);
            }
        }

        [Test]
        public void RequiredOuterStructuresExist_AndNoPlatformOrCorridorIsInTheCenter()
        {
            var items = Build(new Vector2(40, 28));
            foreach (var kind in new[] { "AstralArch", "ObeliskGate", "MarbleColumn", "BrokenColumn", "Balustrade", "BookshelfLectern", "ArmillaryRing", "CrystalPedestal" })
                Assert.That(items.Any(i => i.Prop == kind), Is.True, kind);
            foreach (var wiring in new[] { "ConduitStraight", "ConduitCorner", "ConduitJunction" })
                Assert.That(items.Where(i => i.Prop == wiring).All(i => i.Layer == "Floor"), Is.True, wiring);
            var centerBand = new Rect(-12f, -6f, 24f, 12f);
            Assert.That(items.Any(i => i.Solid && centerBand.Contains(i.Position)), Is.False);
            // 공격 예고 문양은 영구 배치가 아니다: 배치 목록에 문양 관련 항목이 없다.
            Assert.That(Enum.GetNames(PropType).Any(n => n.ToLowerInvariant().Contains("glyph") || n.ToLowerInvariant().Contains("telegraph") || n.ToLowerInvariant().Contains("sigil")), Is.False);
        }

        // ---- 문양 규칙 ---------------------------------------------------------------------------------------------

        [Test]
        public void SpecConstants_ThreeSecondRounds_TwelveGlyphs_OneSecondTelegraph_RadiusOnePointFive_DamageTwenty()
        {
            Assert.That(Const<float>("IntervalSeconds"), Is.EqualTo(3f));
            Assert.That(Const<int>("GlyphsPerRound"), Is.EqualTo(12));
            Assert.That(Const<float>("TelegraphSeconds"), Is.EqualTo(1f));
            Assert.That(Const<float>("BlastRadius"), Is.EqualTo(1.5f));
            Assert.That(Const<float>("Damage"), Is.EqualTo(20f));
        }

        [Test]
        public void VisibleRingRadiusMatchesTheBlastRadius_NotTheFullPngCanvas()
        {
            var scale = (float)Rules.GetProperty("SpriteScale").GetValue(null);
            var ringPixels = Const<float>("VisibleRingRadiusPixels");
            Assert.That(ringPixels / 32f * scale, Is.EqualTo(1.5f).Within(1e-4f), "visible ring radius after scaling == blast radius");
            Assert.That(256f / 2f / 32f * scale, Is.GreaterThan(2f), "the 256px canvas (radius 4) must not be used as the blast radius");
            // PNG를 직접 측정: 문양 프레임의 보이는 고리 바깥 반지름이 상수보다 크지 않고 4px 안쪽이어야 한다.
            foreach (var name in new[] { "00" })
            {
                var path = "Assets/_Project/Art/Map/HunterRuins_Burst_v2/HunterRuins_burst_v2_" + name + ".png";
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    Assert.That(ImageConversion.LoadImage(texture, File.ReadAllBytes(path)), Is.True);
                    int min = int.MaxValue, max = int.MinValue;
                    for (var rowFromTop = 110; rowFromTop <= 158; rowFromTop++)
                        for (var x = 0; x < texture.width; x++)
                            if (texture.GetPixel(x, texture.height - 1 - rowFromTop).a * 255f > 40f) { min = Mathf.Min(min, x); max = Mathf.Max(max, x); }
                    var outerRadius = (max - min + 1) / 2f;
                    Assert.That(outerRadius, Is.InRange(ringPixels, ringPixels + 4f), name + " visible ring outer radius (px)");
                }
                finally { UnityEngine.Object.DestroyImmediate(texture); }
            }
        }

        [Test]
        public void PlacementArea_IsCameraViewIntersectedWithPlayable_ShrunkByTheRadius()
        {
            var camera = Call<Rect>("CameraRect", new Vector2(40f, 28f), 5.625f, 16f / 9f);
            Assert.That(camera.width, Is.EqualTo(20f).Within(1e-4f)); Assert.That(camera.height, Is.EqualTo(11.25f).Within(1e-4f));
            var playable = new Rect(20, 14, 40, 28);
            var area = Call<Rect>("PlacementArea", camera, playable, 1.5f);
            Assert.That(area.xMin, Is.EqualTo(camera.xMin + 1.5f).Within(1e-4f)); Assert.That(area.xMax, Is.EqualTo(camera.xMax - 1.5f).Within(1e-4f));
            Assert.That(area.yMin, Is.EqualTo(camera.yMin + 1.5f).Within(1e-4f)); Assert.That(area.yMax, Is.EqualTo(camera.yMax - 1.5f).Within(1e-4f));

            // 카메라가 영역 모서리에 걸치면 교집합만 쓴다.
            var edge = Call<Rect>("CameraRect", new Vector2(22f, 16f), 5.625f, 16f / 9f);
            var edgeArea = Call<Rect>("PlacementArea", edge, playable, 1.5f);
            Assert.That(edgeArea.xMin, Is.GreaterThanOrEqualTo(playable.xMin + 1.5f - 1e-4f)); Assert.That(edgeArea.yMin, Is.GreaterThanOrEqualTo(playable.yMin + 1.5f - 1e-4f));
            // 교집합이 없으면 빈 사각형.
            Assert.That(Call<Rect>("PlacementArea", new Rect(100, 100, 10, 10), playable, 1.5f).width, Is.Zero);
        }

        [Test]
        public void PickPositions_AlwaysFiveInsideTheArea_FreshEveryRound_NeverAFixedOrSymmetricSet()
        {
            var area = new Rect(31.5f, 21.4f, 17f, 8.25f);
            var rng = new System.Random(551);
            var previous = new HashSet<string>();
            var centroidX = new List<float>();
            for (var round = 0; round < 300; round++)
            {
                var picks = Call<List<Vector2>>("PickPositions", area, 5, rng, 1f);
                Assert.That(picks.Count, Is.EqualTo(5));
                foreach (var pick in picks)
                {
                    Assert.That(pick.x, Is.InRange(area.xMin, area.xMax)); Assert.That(pick.y, Is.InRange(area.yMin, area.yMax));
                }

                var key = string.Join("|", picks.Select(p => p.x.ToString("F3") + "," + p.y.ToString("F3")));
                Assert.That(previous.Add(key), Is.True, "a round must not repeat an earlier set");
                centroidX.Add(picks.Average(p => p.x));
                for (var i = 0; i < 5; i++) for (var j = i + 1; j < 5; j++)
                    Assert.That(Vector2.Distance(picks[i], picks[j]), Is.GreaterThanOrEqualTo(.5f), "glyphs must not collapse onto one point");
            }

            var mean = centroidX.Average(); var variance = centroidX.Average(x => (x - mean) * (x - mean));
            Assert.That(variance, Is.GreaterThan(.2f), "positions must really vary round to round");
            // 같은 시드는 같은 결과(시험 재현), 다른 시드는 다른 결과.
            var a = Call<List<Vector2>>("PickPositions", area, 5, new System.Random(1), 1f);
            var b = Call<List<Vector2>>("PickPositions", area, 5, new System.Random(1), 1f);
            var c = Call<List<Vector2>>("PickPositions", area, 5, new System.Random(2), 1f);
            Assert.That(a, Is.EqualTo(b)); Assert.That(a, Is.Not.EqualTo(c));
        }

        [Test]
        public void RoundDamage_IsAtMostTwenty_EvenWhenSeveralGlyphsOverlap_AndZeroWhenImmuneOrOutside()
        {
            var overlapping = new List<Vector2> { new Vector2(10, 10), new Vector2(10.5f, 10), new Vector2(10, 10.5f), new Vector2(9.6f, 9.8f), new Vector2(10.2f, 10.2f) };
            Assert.That(Call<float>("RoundDamage", overlapping, new Vector2(10.1f, 10.1f), false), Is.EqualTo(20f), "five overlaps still 20");
            Assert.That(Call<float>("RoundDamage", overlapping, new Vector2(10.1f, 10.1f), true), Is.Zero, "immune");
            Assert.That(Call<float>("RoundDamage", overlapping, new Vector2(20f, 20f), false), Is.Zero, "outside");
            var single = new List<Vector2> { Vector2.zero };
            Assert.That(Call<float>("RoundDamage", single, new Vector2(1.5f, 0f), false), Is.EqualTo(20f), "the edge is inside");
            Assert.That(Call<float>("RoundDamage", single, new Vector2(1.51f, 0f), false), Is.Zero, "just outside 1.5");
            // #792: 보이는 원이 납작한 타원이라 세로 범위는 더 좁다.
            Assert.That(Call<float>("RoundDamage", single, new Vector2(0f, .8f), false), Is.EqualTo(20f), "inside the flat ring");
            Assert.That(Call<float>("RoundDamage", single, new Vector2(0f, .83f), false), Is.Zero, "above the flat ring");
        }

        [Test]
        public void ApprovedPngPackage_Is280Pngs_At32PpuPointFilter()
        {
            var installer = Type.GetType("SoulShift.HunterRuins.Editor.HunterRuinsInstaller, Assembly-CSharp-Editor", true);
            Assert.DoesNotThrow(() =>
            {
                try { installer.GetMethod("ValidateImports").Invoke(null, null); }
                catch (TargetInvocationException error) { throw error.InnerException; }
            });
        }
    }
}
#endif
