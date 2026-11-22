using System;
using System.Collections.Generic;

namespace SoulShift.WardenLava
{
    /// <summary>Immutable pool topology on two-unit blocks. Existing collisions remain separate and untouched.</summary>
    public sealed class LavaLayout
    {
        private readonly bool[] pools, eligible;
        private readonly int columns, rows, eligibleCount;
        private readonly int navigableCells;
        private readonly int[] visited, queue;
        private int visitStamp;
        public int Width { get; }
        public int Height { get; }
        public int Seed { get; }
        public double MoltenCoverage { get; private set; }
        public int PoolCellCount { get; private set; }

        private LavaLayout(int width, int height, int seed, bool[] blocked)
        {
            Width = width; Height = height; Seed = seed;
            columns = width / 2; rows = height / 2;
            pools = new bool[columns * rows]; eligible = new bool[pools.Length];
            visited = new int[pools.Length]; queue = new int[pools.Length];
            navigableCells = width * height;
            if (blocked != null) foreach (var value in blocked) if (value) navigableCells--;
            for (var y = 0; y < rows; y++) for (var x = 0; x < columns; x++)
            {
                var clear = true;
                for (var dy = 0; dy < 2; dy++) for (var dx = 0; dx < 2; dx++)
                    if (blocked != null && blocked[(y * 2 + dy) * width + x * 2 + dx]) clear = false;
                eligible[y * columns + x] = clear;
            }
            // Existing obstacles may already isolate a tiny pocket. Never invent a new connection through them.
            KeepLargestOriginalComponent();
            foreach (var value in eligible) if (value) eligibleCount++;
        }

        public static LavaLayout Generate(int width, int height, int seed, bool[] blocked)
        {
            if (width < 8 || height < 8 || width % 2 != 0 || height % 2 != 0) throw new ArgumentException("Lava map dimensions must be even whole units, at least 8 by 8.");
            if (blocked != null && blocked.Length != width * height) throw new ArgumentException("Collision raster dimensions differ from map bounds.");
            var map = new LavaLayout(width, height, seed, blocked);
            if (map.eligibleCount < 16) throw new InvalidOperationException("Not enough connected floor for safe lava pools.");
            var random = new Random(seed);
            var centers = new double[14, 4];
            for (var i = 0; i < 14; i++)
            {
                centers[i, 0] = random.NextDouble() * map.columns;
                centers[i, 1] = random.NextDouble() * map.rows;
                centers[i, 2] = 2.5 + random.NextDouble() * 5.5;
                centers[i, 3] = 2 + random.NextDouble() * 4.5;
            }
            var scores = new double[map.pools.Length]; var candidates = new List<int>();
            for (var y = 0; y < map.rows; y++) for (var x = 0; x < map.columns; x++)
            {
                var index = y * map.columns + x;
                if (!map.eligible[index]) continue;
                var score = double.NegativeInfinity;
                for (var i = 0; i < 14; i++)
                {
                    var dx = (x - centers[i, 0]) / centers[i, 2]; var dy = (y - centers[i, 1]) / centers[i, 3];
                    score = Math.Max(score, 1 - dx * dx - dy * dy);
                }
                scores[index] = score + random.NextDouble() * .08;
                candidates.Add(index);
            }
            candidates.Sort((a, b) => { var order = scores[b].CompareTo(scores[a]); return order != 0 ? order : a.CompareTo(b); });
            var count = 0;
            foreach (var candidate in candidates)
            {
                map.pools[candidate] = true;
                if (!map.SafeConnected(map.eligibleCount - count - 1)) { map.pools[candidate] = false; continue; }
                count++;
                map.UpdateCoverage();
                if (map.MoltenCoverage >= .3) break;
            }
            if (map.MoltenCoverage < .298) throw new InvalidOperationException("Unable to meet lava coverage while retaining two-unit safe routes.");
            return map;
        }

        public bool IsPoolCell(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && pools[(y / 2) * columns + x / 2];

        public int GetTileMask(int x, int y)
        {
            if (!IsPoolCell(x, y)) return -1;
            var mask = 0;
            if (IsPoolCell(x, y + 1)) mask |= 1;
            if (IsPoolCell(x + 1, y + 1)) mask |= 2;
            if (IsPoolCell(x + 1, y)) mask |= 4;
            if (IsPoolCell(x + 1, y - 1)) mask |= 8;
            if (IsPoolCell(x, y - 1)) mask |= 16;
            if (IsPoolCell(x - 1, y - 1)) mask |= 32;
            if (IsPoolCell(x - 1, y)) mask |= 64;
            if (IsPoolCell(x - 1, y + 1)) mask |= 128;
            return LavaTileGeometry.NormalizeMask(mask);
        }

        /// <summary>Local world coordinates relative to the playable area's lower-left corner.</summary>
        public bool IsHot(double x, double y)
        {
            var cx = (int)Math.Floor(x); var cy = (int)Math.Floor(y);
            var mask = GetTileMask(cx, cy);
            if (mask < 0) return false;
            var px = (int)((x - cx) * 32); var py = 31 - (int)((y - cy) * 32);
            return LavaTileGeometry.IsHotPixel(mask, px, py);
        }

        private void UpdateCoverage()
        {
            long pixels = 0; var cells = 0;
            for (var y = 0; y < Height; y++) for (var x = 0; x < Width; x++)
            {
                var mask = GetTileMask(x, y);
                if (mask < 0) continue;
                cells++; pixels += LavaTileGeometry.HotPixelCount(mask);
            }
            PoolCellCount = cells;
            MoltenCoverage = pixels / (navigableCells * 1024.0);
        }

        private bool SafeConnected(int expected)
        {
            if (expected <= 0) return false;
            var first = -1;
            for (var i = 0; i < pools.Length; i++) if (eligible[i] && !pools[i]) { first = i; break; }
            if (first < 0) return false;
            visitStamp++;
            var tail = 1; queue[0] = first; visited[first] = visitStamp;
            for (var head = 0; head < tail; head++)
            {
                var cell = queue[head]; var x = cell % columns; var y = cell / columns;
                if (x > 0) EnqueueSafe(cell - 1, ref tail);
                if (x < columns - 1) EnqueueSafe(cell + 1, ref tail);
                if (y > 0) EnqueueSafe(cell - columns, ref tail);
                if (y < rows - 1) EnqueueSafe(cell + columns, ref tail);
            }
            return tail == expected;
        }

        private void EnqueueSafe(int cell, ref int tail)
        {
            if (!eligible[cell] || pools[cell] || visited[cell] == visitStamp) return;
            visited[cell] = visitStamp; queue[tail++] = cell;
        }

        private void KeepLargestOriginalComponent()
        {
            var seen = new bool[eligible.Length]; var largest = new List<int>();
            for (var first = 0; first < eligible.Length; first++)
            {
                if (!eligible[first] || seen[first]) continue;
                var component = new List<int>(); var work = new Queue<int>(); work.Enqueue(first); seen[first] = true;
                while (work.Count > 0)
                {
                    var cell = work.Dequeue(); component.Add(cell); var x = cell % columns; var y = cell / columns;
                    var next = new[] { x > 0 ? cell - 1 : -1, x < columns - 1 ? cell + 1 : -1, y > 0 ? cell - columns : -1, y < rows - 1 ? cell + columns : -1 };
                    foreach (var n in next) if (n >= 0 && eligible[n] && !seen[n]) { seen[n] = true; work.Enqueue(n); }
                }
                if (component.Count > largest.Count) largest = component;
            }
            Array.Clear(eligible, 0, eligible.Length);
            foreach (var cell in largest) eligible[cell] = true;
        }
    }
}
