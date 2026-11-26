using System;
using System.Collections.Generic;

namespace SoulShift.WardenLava
{
    /// <summary>Seeded continuous fissures. Reserved connected two-unit floor is independent of the art grid.</summary>
    public sealed class LavaRiftLayout
    {
        private const int Resolution = 8;
        private readonly float[] field;
        private readonly bool[] reserved;
        private readonly int columns, rows, samplesX, samplesY;
        public int Width { get; }
        public int Height { get; }
        public int Seed { get; }
        public double MoltenCoverage { get; private set; }

        private LavaRiftLayout(int width, int height, int seed)
        {
            Width = width; Height = height; Seed = seed;
            columns = width / 2; rows = height / 2;
            samplesX = width * Resolution + 1; samplesY = height * Resolution + 1;
            field = new float[samplesX * samplesY]; reserved = new bool[columns * rows];
        }

        public static LavaRiftLayout Generate(int width, int height, int seed, bool[] blocked)
            => GenerateWithCoverage(width, height, seed, blocked, .30);

        public static LavaRiftLayout GenerateWithCoverage(int width, int height, int seed, bool[] blocked, double coverage)
        {
            if (double.IsNaN(coverage) || coverage <= 0 || coverage >= 1) throw new ArgumentOutOfRangeException(nameof(coverage));
            if (width < 12 || height < 12 || width % 2 != 0 || height % 2 != 0) throw new ArgumentException("Rift dimensions must be even whole units >=12.");
            if (blocked != null && blocked.Length != width * height) throw new ArgumentException("Collision raster dimensions differ.");
            var map = new LavaRiftLayout(width, height, seed);
            map.ReserveRoutes(blocked);
            var random = new Random(seed); var phase = random.NextDouble() * 6.28;
            var scores = new float[map.field.Length]; var caps = new float[scores.Length];
            var candidates = new List<float>(); var navigable = width * height;
            if (blocked != null) foreach (var b in blocked) if (b) navigable--;
            for (var sy = 0; sy < map.samplesY; sy++) for (var sx = 0; sx < map.samplesX; sx++)
            {
                var x = sx / (double)Resolution; var y = sy / (double)Resolution;
                var score = double.NegativeInfinity;
                for (var n = 0; n < 3; n++)
                {
                    var p = phase + n * 2.31;
                    var center = height * (.18 + n * .31) + Math.Sin(x * .19 + p) * height * .11 + Math.Sin(x * .49 + p) * .7;
                    var slope = Math.Cos(x * .19 + p) * height * .0209 + Math.Cos(x * .49 + p) * .343;
                    score = Math.Max(score, 1.1 + .45 * Math.Sin(x * .29 + p) - Math.Abs(y - center) / Math.Sqrt(1 + slope * slope));
                }
                for (var n = 0; n < 2; n++)
                {
                    var p = phase + n * 3.73;
                    var center = width * (.27 + n * .46) + Math.Sin(y * .24 + p) * width * .11;
                    var slope = Math.Cos(y * .24 + p) * width * .0264;
                    score = Math.Max(score, .55 + .3 * Math.Sin(y * .43 + p) - Math.Abs(x - center) / Math.Sqrt(1 + slope * slope));
                }
                // World-space clustered irregularity, shared across all tile boundaries.
                score += .19 * Math.Sin(x * 2.7 + Math.Sin(y * 1.8 + phase)) + .12 * Math.Sin(y * 3.9 + x * 1.6 + phase);
                var i = sy * map.samplesX + sx;
                scores[i] = (float)score; caps[i] = (float)map.ClearanceCap(x, y, blocked);
                if (sx < width * Resolution && sy < height * Resolution && caps[i] >= 0) candidates.Add(scores[i]);
            }
            var target = (int)Math.Round(navigable * Resolution * Resolution * coverage);
            if (candidates.Count <= target) throw new InvalidOperationException("Insufficient connected clear floor for requested rifts and two-unit routes.");
            candidates.Sort();
            var threshold = candidates[candidates.Count - target];
            var hot = 0;
            for (var y = 0; y < map.samplesY; y++) for (var x = 0; x < map.samplesX; x++)
            {
                var i = y * map.samplesX + x;
                map.field[i] = Math.Min(scores[i] - threshold, caps[i]);
                if (x < width * Resolution && y < height * Resolution && map.field[i] >= 0) hot++;
            }
            map.MoltenCoverage = hot / (double)(navigable * Resolution * Resolution);
            return map;
        }

        public bool IsReservedSafe(int x, int y) => x >= 0 && y >= 0 && x < columns && y < rows && reserved[y * columns + x];
        public bool IsHot(double x, double y) => SignedDistance((Math.Floor(x * 32) + .5) / 32, (Math.Floor(y * 32) + .5) / 32) >= 0;
        public double SignedDistance(double x, double y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height) return -100;
            var fx = x * Resolution; var fy = y * Resolution;
            var ix = (int)fx; var iy = (int)fy; var tx = fx - ix; var ty = fy - iy;
            var i = iy * samplesX + ix;
            var a = field[i] * (1 - tx) + field[i + 1] * tx;
            var b = field[i + samplesX] * (1 - tx) + field[i + samplesX + 1] * tx;
            return a * (1 - ty) + b * ty;
        }

        private double ClearanceCap(double x, double y, bool[] blocked)
        {
            var cap = Math.Min(Math.Min(x, Width - x), Math.Min(y, Height - y)) - .95 - .24 * Math.Sin(x * .73 + y * .51 + Seed % 71);
            var bx = (int)x / 2; var by = (int)y / 2;
            for (var dy = -2; dy <= 2; dy++) for (var dx = -2; dx <= 2; dx++)
                if (IsReservedSafe(bx + dx, by + dy))
                {
                    var cx = (bx + dx) * 2 + 1; var cy = (by + dy) * 2 + 1;
                    var distance = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (IsReservedSafe(bx + dx + 1, by + dy)) distance = Math.Min(distance, SegmentDistance(x, y, cx, cy, cx + 2, cy));
                    if (IsReservedSafe(bx + dx, by + dy + 1)) distance = Math.Min(distance, SegmentDistance(x, y, cx, cy, cx, cy + 2));
                    // Full two-unit squares remain safe, but the bank follows rounded capsules instead of square block outlines.
                    cap = Math.Min(cap, distance - 1.52);
                }
            if (blocked != null)
                for (var cy = Math.Max(0, (int)y - 2); cy <= Math.Min(Height - 1, (int)y + 2); cy++)
                    for (var cx = Math.Max(0, (int)x - 2); cx <= Math.Min(Width - 1, (int)x + 2); cx++)
                        if (blocked[cy * Width + cx])
                        {
                            var dx = x - cx - .5; var dy = y - cy - .5;
                            cap = Math.Min(cap, Math.Sqrt(dx * dx + dy * dy) - 1.12);
                        }
            return cap;
        }

        private static double SegmentDistance(double x, double y, double ax, double ay, double bx, double by)
        {
            var dx = bx - ax; var dy = by - ay;
            var t = Math.Max(0, Math.Min(1, ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy)));
            dx = x - ax - t * dx; dy = y - ay - t * dy; return Math.Sqrt(dx * dx + dy * dy);
        }

        private void ReserveRoutes(bool[] blocked)
        {
            var eligible = new bool[columns * rows];
            for (var y = 0; y < rows; y++) for (var x = 0; x < columns; x++)
            {
                var clear = true;
                for (var dy = 0; dy < 2; dy++) for (var dx = 0; dx < 2; dx++)
                    if (blocked != null && blocked[(y * 2 + dy) * Width + x * 2 + dx]) clear = false;
                eligible[y * columns + x] = clear;
            }
            var center = -1; var nearest = double.MaxValue;
            for (var i = 0; i < eligible.Length; i++) if (eligible[i])
            {
                var d = Math.Abs(i % columns - columns / 2) + Math.Abs(i / columns - rows / 2);
                if (d < nearest) { center = i; nearest = d; }
            }
            if (center < 0) throw new InvalidOperationException("No clear floor for arena routes.");
            var parent = new int[eligible.Length]; for (var i = 0; i < parent.Length; i++) parent[i] = -2;
            var q = new Queue<int>(); parent[center] = -1; q.Enqueue(center);
            while (q.Count > 0)
            {
                var i = q.Dequeue(); var x = i % columns; var y = i / columns;
                // Break Manhattan ties per cell, avoiding the old perfectly straight H/grid-shaped bridges.
                var neighbors = new[] { x > 0 ? i - 1 : -1, x < columns - 1 ? i + 1 : -1, y > 0 ? i - columns : -1, y < rows - 1 ? i + columns : -1 };
                var hash = unchecked((uint)i * 2654435761u) ^ (uint)Seed; hash ^= hash >> 16;
                var turn = (int)(hash % 4);
                for (var n = 0; n < 4; n++)
                {
                    var next = neighbors[(turn + n) % 4];
                    if (next >= 0 && eligible[next] && parent[next] == -2) { parent[next] = i; q.Enqueue(next); }
                }
            }
            // Connected access to all four quadrants plus cardinal exits. Ordinary floor, not a road texture.
            foreach (var anchor in new[] { .1, .5, .9 }) foreach (var other in new[] { .1, .5, .9 })
            {
                var end = center; nearest = double.MaxValue;
                for (var i = 0; i < parent.Length; i++) if (parent[i] != -2)
                {
                    var d = Math.Abs(i % columns - anchor * (columns - 1)) + Math.Abs(i / columns - other * (rows - 1));
                    if (d < nearest) { end = i; nearest = d; }
                }
                for (var i = end; i >= 0; i = parent[i]) reserved[i] = true;
            }
        }
    }
}
