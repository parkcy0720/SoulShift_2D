#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace SoulShift.HunterCemetery.Tests
{
    /// <summary>#550: 공포 묘지 배치 규칙(중앙 비움·막는 구조물은 외곽·불규칙 간격)과 승인 PNG 임포트 검사.</summary>
    public sealed class HunterCemeteryLayoutTests
    {
        private static Type Layout => Type.GetType("SoulShift.HunterCemetery.HunterCemeteryLayout, Assembly-CSharp", true);
        private static Type PropType => Type.GetType("SoulShift.HunterCemetery.HunterCemeteryProp, Assembly-CSharp", true);

        private readonly struct Item
        {
            public readonly string Prop;
            public readonly Vector2 Position;
            public readonly bool Solid;
            public readonly string Layer;

            public Item(string prop, Vector2 position, bool solid, string layer)
            {
                Prop = prop; Position = position; Solid = solid; Layer = layer;
            }
        }

        private static List<Item> Build(Vector2 size)
        {
            var list = (IEnumerable)Layout.GetMethod("Build").Invoke(null, new object[] { size });
            var result = new List<Item>();
            foreach (var placement in list)
            {
                var type = placement.GetType();
                result.Add(new Item(type.GetField("Prop").GetValue(placement).ToString(),
                    (Vector2)type.GetField("Position").GetValue(placement),
                    (bool)type.GetProperty("IsSolid").GetValue(placement),
                    type.GetProperty("Layer").GetValue(placement).ToString()));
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

        private static Rect OpenCenter(Vector2 size)
        {
            var scale = new Vector2(size.x / 40f, size.y / 28f);
            return new Rect(-14f * scale.x, -8f * scale.y, 28f * scale.x, 16f * scale.y);
        }

        private static readonly Vector2[] Sizes = { new Vector2(40, 28), new Vector2(50, 34) };

        [TestCaseSource(nameof(Sizes))]
        public void SolidStructuresStayOutsideTheOpenCenter_AndEveryPropIsInsideTheArena(Vector2 size)
        {
            var open = OpenCenter(size);
            var items = Build(size);
            Assert.That(items.Count, Is.GreaterThan(60));
            var half = size * .5f;
            foreach (var item in items)
            {
                Assert.That(Mathf.Abs(item.Position.x), Is.LessThanOrEqualTo(half.x), item.Prop);
                Assert.That(Mathf.Abs(item.Position.y), Is.LessThanOrEqualTo(half.y), item.Prop);
                if (!item.Solid) continue;
                Assert.That(TryCollider(item.Prop, out var box), Is.True, item.Prop);
                var footprint = Rect.MinMaxRect(item.Position.x - box.x * .5f, item.Position.y, item.Position.x + box.x * .5f, item.Position.y + box.y);
                Assert.That(footprint.Overlaps(open), Is.False, item.Prop + " blocks the central combat space at " + item.Position);
            }
        }

        [Test]
        public void OnlyTallStructuresHaveColliders_FlatAndLowDecorNeverBlockMovement()
        {
            foreach (var item in Build(new Vector2(40, 28)))
            {
                var hasCollider = TryCollider(item.Prop, out _);
                Assert.That(hasCollider, Is.EqualTo(item.Solid), item.Prop);
                Assert.That(item.Solid, Is.EqualTo(item.Layer == "Tall"), item.Prop);
                if (item.Layer == "Floor" || item.Layer == "Low") Assert.That(hasCollider, Is.False, item.Prop + " must be passable.");
            }
        }

        [Test]
        public void LargeStructuresSitOnTheOuterRing_AndAllRequiredPropKindsExist()
        {
            var items = Build(new Vector2(40, 28));
            foreach (var big in new[] { "CryptDoor", "BellArch", "DeadTreeA", "DeadTreeB" })
            {
                var item = items.Single(i => i.Prop == big);
                Assert.That(Mathf.Abs(item.Position.x) > 14f || Mathf.Abs(item.Position.y) > 8f, Is.True, big);
                Assert.That(Mathf.Abs(item.Position.x), Is.GreaterThanOrEqualTo(15f), big + " belongs on the left/right outer strip.");
            }

            foreach (var kind in new[] { "CoffinSlab", "OpenSarcophagus", "GraveMound", "FuneralFlowers", "CrossHeadstone", "SmallHeadstone", "ScytheHeadstone", "FlagstonePatch" })
                Assert.That(items.Any(i => i.Prop == kind), Is.True, kind);
        }

        [Test]
        public void HeadstonesAreNotPlacedInEvenlySpacedRows()
        {
            var items = Build(new Vector2(40, 28));
            foreach (var row in new Func<Item, bool>[] { i => i.Position.y > 10.5f, i => i.Position.y < -11.5f })
            {
                var xs = items.Where(i => (i.Prop.EndsWith("Headstone") || i.Prop == "BrokenCross") && row(i)).Select(i => i.Position.x).OrderBy(x => x).ToArray();
                Assert.That(xs.Length, Is.GreaterThanOrEqualTo(6));
                var gaps = xs.Zip(xs.Skip(1), (a, b) => b - a).ToArray();
                Assert.That(gaps.Max() - gaps.Min(), Is.GreaterThan(1.2f), "uneven spacing");
                var ys = items.Where(i => (i.Prop.EndsWith("Headstone") || i.Prop == "BrokenCross") && row(i)).Select(i => i.Position.y).ToArray();
                Assert.That(ys.Max() - ys.Min(), Is.GreaterThan(.5f), "rows must wander in depth too");
            }
        }

        [Test]
        public void FogAndMoteSpotsStayOnTheOuterStrip_NeverOverTheCenter()
        {
            var open = new Rect(-12f, -7f, 24f, 14f);
            foreach (var name in new[] { "MistSpots", "MoteSpots" })
                foreach (var spot in (Vector2[])Layout.GetField(name).GetValue(null))
                    Assert.That(open.Contains(spot), Is.False, name + " " + spot);
        }

        [Test]
        public void ApprovedPngPackage_Is280Pngs_At32PpuPointFilter()
        {
            var installer = Type.GetType("SoulShift.HunterCemetery.Editor.HunterCemeteryInstaller, Assembly-CSharp-Editor", true);
            Assert.DoesNotThrow(() =>
            {
                try { installer.GetMethod("ValidateImports").Invoke(null, null); }
                catch (TargetInvocationException error) { throw error.InnerException; }
            });
        }
    }
}
#endif
