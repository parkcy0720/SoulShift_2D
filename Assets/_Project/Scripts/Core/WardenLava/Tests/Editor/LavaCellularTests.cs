using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace SoulShift.WardenLava.Tests
{
    /// <summary>#628 셀룰러 오토마타 용암: 결정성, 비율, 시작점·기준점 연결, 발판, 설정값.</summary>
    public sealed class LavaCellularTests
    {
        private static LavaRiftLayout Make(int width, int height, int seed, bool[] blocked = null, LavaCellularSettings settings = null)
            => LavaRiftLayout.GenerateCellular(width, height, seed, blocked, settings);

        // 피해 판정(IsHot)을 칸 중심에서 읽어 4방향으로 걸어서 닿는 칸을 센다. 내부 격자가 아니라 실제 판정 마스크로 확인한다.
        private static bool[] Walk(LavaRiftLayout map, bool[] blocked)
        {
            var seen = new bool[map.Width * map.Height]; var q = new Queue<int>();
            bool Open(int x, int y) => x >= 0 && y >= 0 && x < map.Width && y < map.Height
                && (blocked == null || !blocked[y * map.Width + x]) && !map.IsHot(x + .5, y + .5);
            var s = map.StartCell;
            Assert.That(Open(s.x, s.y), Is.True, "Start must be dry ground.");
            seen[s.y * map.Width + s.x] = true; q.Enqueue(s.y * map.Width + s.x);
            while (q.Count > 0)
            {
                var i = q.Dequeue(); var x = i % map.Width; var y = i / map.Width;
                foreach (var d in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                {
                    var nx = x + d.Item1; var ny = y + d.Item2;
                    if (!Open(nx, ny) || seen[ny * map.Width + nx]) continue;
                    seen[ny * map.Width + nx] = true; q.Enqueue(ny * map.Width + nx);
                }
            }
            return seen;
        }

        [Test]
        public void SameSeed_GivesSameGrid_AndDifferentSeedDiffers()
        {
            var a = Make(50, 34, 628); var b = Make(50, 34, 628); var c = Make(50, 34, 629);
            var diff = 0;
            for (var y = 0; y < 34; y++) for (var x = 0; x < 50; x++)
            {
                Assert.That(b.IsLavaCell(x, y), Is.EqualTo(a.IsLavaCell(x, y)));
                if (c.IsLavaCell(x, y) != a.IsLavaCell(x, y)) diff++;
            }
            Assert.That(b.MoltenCoverage, Is.EqualTo(a.MoltenCoverage));
            Assert.That(b.StoneCount, Is.EqualTo(a.StoneCount));
            Assert.That(diff, Is.GreaterThan(200));
        }

        [TestCase(50, 34)] [TestCase(40, 28)]
        public void FiftySeeds_CoverageNearFiftyPercent_AndStartReachesEveryAnchor(int width, int height)
        {
            var settings = new LavaCellularSettings();
            for (var seed = 1; seed <= 50; seed++)
            {
                var map = Make(width, height, seed, null, settings);
                Assert.That(map.IsCoverageWithinTolerance, Is.True, "seed " + seed + " coverage " + map.MoltenCoverage);
                Assert.That(map.MoltenCoverage, Is.EqualTo(.5).Within(settings.coverageTolerance), "seed " + seed);
                Assert.That(map.UnreachedAnchorCount, Is.Zero, "seed " + seed);
                var seen = Walk(map, null);
                Assert.That(map.AnchorCells.Count, Is.EqualTo(8));
                foreach (var anchor in map.AnchorCells)
                    Assert.That(seen[anchor.y * width + anchor.x], Is.True, "seed " + seed + " anchor " + anchor);
            }
        }

        [Test]
        public void FiftySeeds_WithProps_StartStillReachesAnchors_AndPropsStayDry()
        {
            var blocked = new bool[50 * 34];
            for (var y = 12; y < 16; y++) for (var x = 10; x < 14; x++) blocked[y * 50 + x] = true;
            for (var y = 20; y < 25; y++) for (var x = 30; x < 36; x++) blocked[y * 50 + x] = true;
            for (var seed = 1; seed <= 50; seed++)
            {
                var map = Make(50, 34, seed, blocked);
                Assert.That(map.UnreachedAnchorCount, Is.Zero, "seed " + seed);
                var seen = Walk(map, blocked);
                foreach (var anchor in map.AnchorCells) Assert.That(seen[anchor.y * 50 + anchor.x], Is.True, "seed " + seed);
                for (var y = 0; y < 34; y++) for (var x = 0; x < 50; x++)
                    if (blocked[y * 50 + x]) Assert.That(map.IsHot(x + .5, y + .5), Is.False);
            }
        }

        [Test]
        public void Bridges_AreAddedOnlyWhenTheCellularResultWasCut()
        {
            var bridged = 0;
            for (var seed = 1; seed <= 50; seed++)
            {
                var map = Make(50, 34, seed);
                if (map.BridgeCellCount > 0) bridged++;
            }
            Assert.That(bridged, Is.GreaterThan(0), "At 50% fill some seeds must need the connection repair.");
        }

        [Test]
        public void SteppingStones_AreAddedInDeepLava_AndCanBeSwitchedOff()
        {
            var on = Make(50, 34, 628); var off = Make(50, 34, 628, null, new LavaCellularSettings { stoneChance = 0 });
            Assert.That(on.StoneCount, Is.GreaterThanOrEqualTo(2));
            Assert.That(off.StoneCount, Is.Zero);
            Assert.That(on.MoltenCoverage, Is.LessThan(off.MoltenCoverage));
        }

        [Test]
        public void InspectorValues_ChangeTheResult()
        {
            var half = Make(50, 34, 628); var third = Make(50, 34, 628, null, new LavaCellularSettings { initialFill = .3f });
            Assert.That(third.MoltenCoverage, Is.LessThan(half.MoltenCoverage - .1));
            var rough = Make(50, 34, 628, null, new LavaCellularSettings { smoothingPasses = 0 });
            var changed = 0;
            for (var y = 0; y < 34; y++) for (var x = 0; x < 50; x++) if (rough.IsLavaCell(x, y) != half.IsLavaCell(x, y)) changed++;
            Assert.That(changed, Is.GreaterThan(200), "Smoothing passes must reshape the lava into clumps.");
        }

        [Test]
        public void Smoothing_MakesClumps_NotNoise()
        {
            int Edges(LavaRiftLayout m)
            {
                var n = 0;
                for (var y = 0; y < 34; y++) for (var x = 0; x < 49; x++) if (m.IsLavaCell(x, y) != m.IsLavaCell(x + 1, y)) n++;
                return n;
            }
            var rough = Make(50, 34, 628, null, new LavaCellularSettings { smoothingPasses = 0, stoneChance = 0 });
            var smooth = Make(50, 34, 628, null, new LavaCellularSettings { stoneChance = 0 });
            Assert.That(Edges(smooth), Is.LessThan(Edges(rough) / 2));
        }

        [Test]
        public void InvalidSettings_Throw()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Make(50, 34, 1, null, new LavaCellularSettings { initialFill = 1f }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Make(50, 34, 1, null, new LavaCellularSettings { smoothingPasses = -1 }));
            Assert.Throws<ArgumentOutOfRangeException>(() => Make(50, 34, 1, null, new LavaCellularSettings { stoneSpacing = 1 }));
        }
    }
}
