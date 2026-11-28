using System;
using System.Collections.Generic;

namespace SoulShift.WardenLava
{
    /// <summary>
    /// #628 셀룰러 오토마타 용암. 1유닛 격자에 초기 채움(기본 50%)을 뿌리고 4-5 규칙으로 여러 번 다듬어 덩어리를 만든다.
    /// 그다음 시작 지점과 가장자리·구역 기준점이 용암 없이 이어지는지 검사하고, 끊기면 폭 2칸의 발판 길을 깐다.
    /// 마지막으로 큰 용암 안에 흩어진 발판(섬)을 놓는다. 같은 시드·같은 설정이면 결과가 같다.
    /// 피해 판정과 그림은 둘 다 SignedDistance(0 이상이 용암)를 쓴다.
    /// </summary>
    public sealed class LavaRiftLayout
    {
        private const int Resolution = 8;
        private readonly float[] field;
        private readonly bool[] lava;
        private readonly bool[] eligible;
        private readonly List<(int x, int y)> anchors = new List<(int x, int y)>();
        private readonly int samplesX, samplesY;
        public int Width { get; }
        public int Height { get; }
        public int Seed { get; }
        public double MoltenCoverage { get; private set; }
        /// <summary>연결 보정이 용암 칸을 발판으로 바꾼 칸 수.</summary>
        public int BridgeCellCount { get; private set; }
        /// <summary>용암 안에 흩어 놓은 발판(섬) 개수.</summary>
        public int StoneCount { get; private set; }
        /// <summary>보정을 해도 닿지 못한 기준점 수(막는 소품 때문). 소품이 없으면 항상 0.</summary>
        public int UnreachedAnchorCount { get; private set; }
        public (int x, int y) StartCell { get; private set; }
        public IReadOnlyList<(int x, int y)> AnchorCells => anchors;
        public double CoverageTolerance { get; private set; }
        public bool IsCoverageWithinTolerance => Math.Abs(MoltenCoverage - TargetFill) <= CoverageTolerance;
        public double TargetFill { get; private set; }

        private LavaRiftLayout(int width, int height, int seed)
        {
            Width = width; Height = height; Seed = seed;
            samplesX = width * Resolution + 1; samplesY = height * Resolution + 1;
            field = new float[samplesX * samplesY]; lava = new bool[width * height]; eligible = new bool[width * height];
        }

        public static LavaRiftLayout Generate(int width, int height, int seed, bool[] blocked)
            => GenerateCellular(width, height, seed, blocked, null);

        public static LavaRiftLayout GenerateCellular(int width, int height, int seed, bool[] blocked, LavaCellularSettings settings)
        {
            settings = settings ?? LavaCellularSettings.CreateDefault();
            settings.Validate();
            if (width < 12 || height < 12) throw new ArgumentException("Rift dimensions must be whole units >=12.");
            if (blocked != null && blocked.Length != width * height) throw new ArgumentException("Collision raster dimensions differ.");
            var map = new LavaRiftLayout(width, height, seed) { TargetFill = settings.initialFill, CoverageTolerance = settings.coverageTolerance };
            for (var i = 0; i < map.eligible.Length; i++) map.eligible[i] = blocked == null || !blocked[i];
            var random = new Random(seed);
            map.FillRandom(random, settings);
            map.Smooth(settings);
            map.Connect();
            map.PlaceStones(random, settings);
            map.BuildField();
            return map;
        }

        public bool IsLavaCell(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && lava[y * Width + x];
        public bool IsEligibleCell(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && eligible[y * Width + x];

        private bool Interior(int x, int y) => x >= 1 && y >= 1 && x < Width - 1 && y < Height - 1;
        private bool CanBeLava(int x, int y) => Interior(x, y) && eligible[y * Width + x];

        private void FillRandom(Random random, LavaCellularSettings settings)
        {
            // 막힌 칸이 달라도 난수 소비 순서가 같도록 칸마다 항상 한 번 뽑는다.
            for (var y = 0; y < Height; y++) for (var x = 0; x < Width; x++)
            {
                var roll = random.NextDouble();
                lava[y * Width + x] = CanBeLava(x, y) && roll < settings.initialFill;
            }
        }

        private void Smooth(LavaCellularSettings settings)
        {
            var next = new bool[lava.Length];
            for (var pass = 0; pass < settings.smoothingPasses; pass++)
            {
                for (var y = 0; y < Height; y++) for (var x = 0; x < Width; x++)
                {
                    if (!CanBeLava(x, y)) { next[y * Width + x] = false; continue; }
                    var n = 0;
                    for (var dy = -1; dy <= 1; dy++) for (var dx = -1; dx <= 1; dx++)
                        if ((dx != 0 || dy != 0) && (IsLavaCell(x + dx, y + dy) || !Interior(x + dx, y + dy))) n++; // 가장자리 띠 밖은 용암으로 쳐서 가장자리 용암이 말라 죽지 않게 한다
                    next[y * Width + x] = lava[y * Width + x] ? n >= settings.surviveNeighbors : n >= settings.birthNeighbors;
                }
                Array.Copy(next, lava, lava.Length);
            }
        }

        private (int x, int y) NearestEligible(double tx, double ty)
        {
            var best = (x: -1, y: -1); var nearest = double.MaxValue;
            for (var y = 1; y < Height - 1; y++) for (var x = 1; x < Width - 1; x++)
            {
                if (!eligible[y * Width + x]) continue;
                var d = Math.Abs(x - tx) + Math.Abs(y - ty);
                if (d < nearest) { nearest = d; best = (x, y); }
            }
            if (best.x < 0) throw new InvalidOperationException("No clear floor for arena routes.");
            return best;
        }

        // 2x2 발판 한 조각. 용암이던 칸만 센다. 막힌 칸·가장자리 밖은 건드리지 않는다.
        private void Carve(int x, int y)
        {
            for (var dy = 0; dy < 2; dy++) for (var dx = 0; dx < 2; dx++)
            {
                var nx = x + dx; var ny = y + dy;
                if (!CanBeLava(nx, ny) || !lava[ny * Width + nx]) continue;
                lava[ny * Width + nx] = false; BridgeCellCount++;
            }
        }

        private bool[] Flood((int x, int y) start)
        {
            var seen = new bool[lava.Length]; var q = new Queue<int>();
            var s = start.y * Width + start.x;
            if (lava[s] || !eligible[s]) return seen;
            seen[s] = true; q.Enqueue(s);
            while (q.Count > 0)
            {
                var i = q.Dequeue(); var x = i % Width; var y = i / Width;
                for (var n = 0; n < 4; n++)
                {
                    var nx = x + (n == 0 ? -1 : n == 1 ? 1 : 0); var ny = y + (n == 2 ? -1 : n == 3 ? 1 : 0);
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                    var j = ny * Width + nx;
                    if (seen[j] || lava[j] || !eligible[j]) continue;
                    seen[j] = true; q.Enqueue(j);
                }
            }
            return seen;
        }

        private void Connect()
        {
            var start = NearestEligible((Width - 1) / 2.0, (Height - 1) / 2.0);
            StartCell = start;
            Carve(start.x, start.y);
            foreach (var fy in new[] { .1, .5, .9 }) foreach (var fx in new[] { .1, .5, .9 })
                if (fx != .5 || fy != .5) anchors.Add(NearestEligible(fx * (Width - 1), fy * (Height - 1)));
            var reach = Flood(start);
            foreach (var anchor in anchors)
            {
                if (reach[anchor.y * Width + anchor.x]) continue;
                if (!BuildBridge(anchor, reach)) { UnreachedAnchorCount++; continue; }
                reach = Flood(start);
                if (!reach[anchor.y * Width + anchor.x]) UnreachedAnchorCount++;
            }
        }

        // 기준점에서 이미 이어진 구역까지 용암을 가장 적게 건너는 길(0-1 너비 우선)을 찾아 그 길을 발판으로 바꾼다.
        private bool BuildBridge((int x, int y) from, bool[] reach)
        {
            var dist = new int[lava.Length]; var prev = new int[lava.Length];
            for (var i = 0; i < dist.Length; i++) { dist[i] = int.MaxValue; prev[i] = -1; }
            var deque = new LinkedList<int>(); var s = from.y * Width + from.x;
            dist[s] = 0; deque.AddFirst(s);
            var target = -1;
            while (deque.Count > 0)
            {
                var i = deque.First.Value; deque.RemoveFirst();
                if (reach[i]) { target = i; break; }
                var x = i % Width; var y = i / Width;
                for (var n = 0; n < 4; n++)
                {
                    var nx = x + (n == 0 ? -1 : n == 1 ? 1 : 0); var ny = y + (n == 2 ? -1 : n == 3 ? 1 : 0);
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                    var j = ny * Width + nx;
                    if (!eligible[j]) continue;
                    var cost = lava[j] ? 1 : 0;
                    if (dist[i] + cost >= dist[j]) continue;
                    dist[j] = dist[i] + cost; prev[j] = i;
                    if (cost == 0) deque.AddFirst(j); else deque.AddLast(j);
                }
            }
            if (target < 0) return false;
            for (var i = target; i >= 0; i = prev[i]) Carve(i % Width, i / Width);
            return true;
        }

        // 큰 용암 한가운데에 사방이 용암으로 둘러싸인 작은 섬을 놓는다. 걸어서 이어지지는 않고, 용암을 짧게 건너 쉬는 자리다.
        private void PlaceStones(Random random, LavaCellularSettings settings)
        {
            var size = settings.stoneSize; var step = settings.stoneSpacing;
            for (var by = 1; by + step < Height; by += step) for (var bx = 1; bx + step < Width; bx += step)
            {
                var rx = random.NextDouble(); var ry = random.NextDouble(); var roll = random.NextDouble();
                if (roll >= settings.stoneChance) continue;
                var x = bx + (int)(rx * step); var y = by + (int)(ry * step);
                var open = true;
                for (var dy = -1; dy <= size && open; dy++) for (var dx = -1; dx <= size; dx++)
                    if (!CanBeLava(x + dx, y + dy) || !lava[(y + dy) * Width + x + dx]) { open = false; break; }
                if (!open) continue;
                for (var dy = 0; dy < size; dy++) for (var dx = 0; dx < size; dx++) lava[(y + dy) * Width + x + dx] = false;
                StoneCount++;
            }
        }

        private float Value(int cx, int cy) => cx >= 0 && cy >= 0 && cx < Width && cy < Height && lava[cy * Width + cx] ? 1f : -1f;

        // 칸 중심의 ±1을 쌍선형으로 이어 윤곽을 만든다. 0.5를 곱해 값이 대략 유닛 거리와 비슷하게(기울기 약 1) 한다.
        private void BuildField()
        {
            var hot = 0; var navigable = 0;
            foreach (var e in eligible) if (e) navigable++;
            for (var sy = 0; sy < samplesY; sy++) for (var sx = 0; sx < samplesX; sx++)
            {
                var u = sx / (double)Resolution - .5; var v = sy / (double)Resolution - .5;
                var ix = (int)Math.Floor(u); var iy = (int)Math.Floor(v);
                var tx = (float)(u - ix); var ty = (float)(v - iy);
                var a = Value(ix, iy) * (1 - tx) + Value(ix + 1, iy) * tx;
                var b = Value(ix, iy + 1) * (1 - tx) + Value(ix + 1, iy + 1) * tx;
                var value = .5f * (a * (1 - ty) + b * ty);
                field[sy * samplesX + sx] = value;
                if (sx < Width * Resolution && sy < Height * Resolution && value >= 0) hot++;
            }
            MoltenCoverage = hot / (double)(navigable * Resolution * Resolution);
        }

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
    }
}
