using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace SoulShift.WardenLava.Tests
{
    public sealed class LavaRulesTests
    {
        private static object Rift(int seed, bool[] blocked = null) => Rules("LavaRiftLayout").GetMethod("Generate").Invoke(null, new object[] { 50, 34, seed, blocked });
        private static bool RiftHot(object map, double x, double y) => (bool)map.GetType().GetMethod("IsHot").Invoke(map, new object[] { x, y });

        [Test]
        public void OrganicRifts_SubpixelMovementWithinOnePaintedPixelNeverChangesDamage()
        {
            var map = Rift(548);
            for (var y = .015625; y < 34; y += .1875) for (var x = .015625; x < 50; x += .21875)
            {
                var center = RiftHot(map, x, y);
                Assert.That(RiftHot(map, x + .014, y + .014), Is.EqualTo(center));
                Assert.That(RiftHot(map, x - .014, y - .014), Is.EqualTo(center));
            }
        }

        [TestCase(1)] [TestCase(548)] [TestCase(99999)]
        public void OrganicRifts_KeepThirtyPercent_AndConnectedTwoUnitSafeRoutes(int seed)
        {
            var map = Rift(seed);
            Assert.That(Get<double>(map, "MoltenCoverage"), Is.InRange(.295, .305));
            var safe = new HashSet<int>();
            for (var y = 0; y < 17; y++) for (var x = 0; x < 25; x++)
            {
                if (!(bool)map.GetType().GetMethod("IsReservedSafe").Invoke(map, new object[] { x, y })) continue;
                safe.Add(y * 25 + x);
                for (var dy = .0625; dy < 2; dy += .125) for (var dx = .0625; dx < 2; dx += .125)
                    Assert.That(RiftHot(map, x * 2 + dx, y * 2 + dy), Is.False, "Protected route must remain two full units wide.");
            }
            Assert.That(safe.Count, Is.GreaterThan(20));
            var q = new Queue<int>(); foreach (var n in safe) { q.Enqueue(n); break; }
            var seen = new HashSet<int>();
            while (q.Count > 0)
            {
                var n = q.Dequeue(); if (!safe.Contains(n) || !seen.Add(n)) continue;
                if (n % 25 > 0) q.Enqueue(n - 1); if (n % 25 < 24) q.Enqueue(n + 1);
                if (n >= 25) q.Enqueue(n - 25); if (n < 400) q.Enqueue(n + 25);
            }
            Assert.That(seen.Count, Is.EqualTo(safe.Count));
        }

        [Test]
        public void OrganicRifts_AreStable_ButNotQuantizedToTwoUnitSquares()
        {
            var a = Rift(548); var b = Rift(548); var c = Rift(549);
            var mixed = 0; var changed = 0;
            for (var y = 0; y < 34; y += 2) for (var x = 0; x < 50; x += 2)
            {
                var hot = 0;
                for (var dy = .125; dy < 2; dy += .25) for (var dx = .125; dx < 2; dx += .25)
                {
                    var value = RiftHot(a, x + dx, y + dy); if (value) hot++;
                    Assert.That(RiftHot(b, x + dx, y + dy), Is.EqualTo(value));
                    if (RiftHot(c, x + dx, y + dy) != value) changed++;
                }
                if (hot > 0 && hot < 64) mixed++;
            }
            Assert.That(mixed, Is.GreaterThan(80), "Contour must cross cells organically, not inherit the old 2x2 squares.");
            Assert.That(changed, Is.GreaterThan(500));
        }

        [Test]
        public void OrganicRifts_ExcludeOriginalProps_AndMatchHotSignedField()
        {
            var blocked = new bool[50 * 34]; for (var y = 14; y < 18; y++) for (var x = 20; x < 24; x++) blocked[y * 50 + x] = true;
            var map = Rift(548, blocked);
            for (var y = 14.125; y < 18; y += .25) for (var x = 20.125; x < 24; x += .25) Assert.That(RiftHot(map, x, y), Is.False);
            var field = map.GetType().GetMethod("SignedDistance");
            for (var y = .0625; y < 34; y += .375) for (var x = .0625; x < 50; x += .375)
                Assert.That(RiftHot(map, x, y), Is.EqualTo((double)field.Invoke(map, new object[] { (Math.Floor(x * 32) + .5) / 32, (Math.Floor(y * 32) + .5) / 32 }) >= 0));
            Assert.That(Get<double>(map, "MoltenCoverage"), Is.InRange(.295, .305));
            Assert.That(RiftHot(map, -1, 4), Is.False); Assert.That(RiftHot(map, 50, 4), Is.False);
        }
        private static Type Rules(string name)
        {
            var type = Type.GetType("SoulShift.WardenLava." + name + ", SoulShift.WardenLava.Rules", false);
            if (type == null)
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    type = assembly.GetType("SoulShift.WardenLava." + name, false);
                    if (type != null) break;
                }
            Assert.That(type, Is.Not.Null, "#548 lava rules must exist: " + name);
            return type;
        }

        private static object Generate(int seed, bool[] blocked = null) =>
            Rules("LavaLayout").GetMethod("Generate").Invoke(null, new object[] { 70, 46, seed, blocked });
        private static T Get<T>(object obj, string property) => (T)obj.GetType().GetProperty(property).GetValue(obj);
        private static bool Pool(object layout, int x, int y) =>
            (bool)layout.GetType().GetMethod("IsPoolCell").Invoke(layout, new object[] { x, y });

        [TestCase(1)] [TestCase(548)] [TestCase(20261121)] [TestCase(99999)]
        public void RandomPools_CoverThirtyPercentOfMoltenPixels_AndLeaveTwoUnitConnectedRoutes(int seed)
        {
            var layout = Generate(seed);
            Assert.That(Get<double>(layout, "MoltenCoverage"), Is.InRange(.298, .303));
            // Independent 2-unit block flood fill: safe regions must not depend on a one-unit gap.
            var safe = new HashSet<int>();
            for (var y = 0; y < 23; y++)
                for (var x = 0; x < 35; x++)
                {
                    var occupied = Pool(layout, x * 2, y * 2);
                    Assert.That(Pool(layout, x * 2 + 1, y * 2), Is.EqualTo(occupied));
                    Assert.That(Pool(layout, x * 2, y * 2 + 1), Is.EqualTo(occupied));
                    Assert.That(Pool(layout, x * 2 + 1, y * 2 + 1), Is.EqualTo(occupied));
                    if (!occupied) safe.Add(y * 35 + x);
                }
            var queue = new Queue<int>();
            foreach (var first in safe) { queue.Enqueue(first); break; }
            var visited = new HashSet<int>();
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (!safe.Contains(cell) || !visited.Add(cell)) continue;
                var x = cell % 35; var y = cell / 35;
                if (x > 0) queue.Enqueue(cell - 1);
                if (x < 34) queue.Enqueue(cell + 1);
                if (y > 0) queue.Enqueue(cell - 35);
                if (y < 22) queue.Enqueue(cell + 35);
            }
            Assert.That(visited.Count, Is.EqualTo(safe.Count));
        }

        [Test]
        public void SameSeed_IsStable_DifferentSeedChangesPools_AndQueriesDoNotMutate()
        {
            var a = Generate(42); var b = Generate(42); var c = Generate(43);
            var differs = false;
            for (var y = 0; y < 46; y++) for (var x = 0; x < 70; x++)
            {
                Assert.That(Pool(a, x, y), Is.EqualTo(Pool(b, x, y)));
                differs |= Pool(a, x, y) != Pool(c, x, y);
            }
            Assert.That(differs, Is.True);
            Assert.That(Pool(a, -1, 0), Is.False);
            Assert.That(Pool(a, 70, 0), Is.False);
        }

        [Test]
        public void ExistingBlockingProps_AreExcludedWithoutLosingCoverage()
        {
            var blocked = new bool[70 * 46];
            for (var y = 12; y < 16; y++) for (var x = 24; x < 28; x++) blocked[y * 70 + x] = true;
            var layout = Generate(548, blocked);
            for (var y = 12; y < 16; y++) for (var x = 24; x < 28; x++) Assert.That(Pool(layout, x, y), Is.False);
            Assert.That(Get<double>(layout, "MoltenCoverage"), Is.InRange(.298, .303));
        }

        [Test]
        public void ShoreMask_UsesWorldNorth_AndOnlyMoltenInteriorDamages()
        {
            var type = Rules("LavaTileGeometry");
            int Canonical(int m) => (int)type.GetMethod("NormalizeMask").Invoke(null, new object[] { m });
            bool Hot(int mask, int x, int topY) => (bool)type.GetMethod("IsHotPixel").Invoke(null, new object[] { mask, x, topY });
            var unique = new HashSet<int>();
            for (var m = 0; m < 256; m++) unique.Add(Canonical(m));
            Assert.That(unique.Count, Is.EqualTo(47));
            Assert.That(Canonical(2), Is.Zero, "A diagonal without both orthogonal neighbors is removed.");
            Assert.That(Hot(255, 16, 0), Is.True);
            Assert.That(Hot(255 - 1 - 2 - 128, 16, 0), Is.False, "North shore is top of PNG.");
            Assert.That(Hot(0, 4, 16), Is.False, "Transparent shoreline / cooled bank is safe.");
            Assert.That(Hot(0, 8, 16), Is.False, "Opaque cooled bank is also safe.");
            Assert.That(Hot(0, 16, 16), Is.True);
        }

        [TestCase(true, "knight", true)] [TestCase(true, null, true)]
        [TestCase(false, "golem", true)] [TestCase(false, "knight", false)]
        [TestCase(false, "mage", false)] [TestCase(false, "assassin", false)]
        public void LavaImmunity_IsOnlySoulOrGolem(bool soul, string body, bool expected)
        {
            Assert.That(Rules("LavaImmunity").GetMethod("IsImmune").Invoke(null, new object[] { soul, body }), Is.EqualTo(expected));
        }

        [Test]
        public void Exposure_ImmediateThenEverySecond_WithOnePlayerWideReentryGate()
        {
            var timer = Activator.CreateInstance(Rules("LavaExposure"));
            bool Step(double dt, bool hot, bool immune = false, bool paused = false) =>
                (bool)timer.GetType().GetMethod("Step").Invoke(timer, new object[] { dt, hot, immune, paused });
            Assert.That(Step(0, true), Is.True);
            Assert.That(Step(.25, false), Is.False);
            Assert.That(Step(.25, true), Is.False, "Crossing pools must not reset the damage gate.");
            Assert.That(Step(.5, true), Is.True);
            Assert.That(Step(1, true), Is.True);
            Assert.That(Step(1, true, true), Is.False);
            Assert.That(Step(0, true), Is.True, "An immune body never acquires permanent generic invulnerability.");
        }

        [Test]
        public void Exposure_PauseFreezesCooldown_AndResetRestoresImmediateDamage()
        {
            var timer = Activator.CreateInstance(Rules("LavaExposure"));
            bool Step(double dt, bool paused) => (bool)timer.GetType().GetMethod("Step").Invoke(timer, new object[] { dt, true, false, paused });
            Assert.That(Step(0, false), Is.True);
            Assert.That(Step(.4, false), Is.False);
            Assert.That(Step(5, true), Is.False);
            Assert.That(Step(.59, false), Is.False);
            Assert.That(Step(.01, false), Is.True);
            timer.GetType().GetMethod("Reset").Invoke(timer, null);
            Assert.That(Step(0, false), Is.True);
        }
    }
}
