using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.UI.Story
{
    /// <summary>승인된 320×180 그림의 픽셀을 정수 단위로 움직인다. 대사/UI 합성 전에만 적용한다.</summary>
    internal sealed class StoryPixelMotion
    {
        private const int Width = 320, Height = 180;
        private readonly byte[] original;
        private readonly Color32[] palette;
        private readonly byte[] scratch = new byte[Width * Height];
        private readonly List<Layer> layers = new List<Layer>();
        private readonly int seed;
        private readonly bool spectral;

        private sealed class Layer
        {
            public int[] positions;
            public byte[] colors, backdrop;
            public RectInt bounds;
            public bool soul, floating;
            public float phase;
        }

        public StoryPixelMotion(string id, byte[] pixels, Color32[] colors)
        {
            original = pixels;
            palette = colors;
            foreach (var ch in id) seed = (seed * 31 + ch) & 0x7fffffff;
            spectral = id == "afterlife_escape" || id == "victims_return" || id == "soul_retribution" || id == "still_running";
            // 이 영역은 승인된 컷씬 그림 안의 캐릭터 위치다. 그림을 교체하면 해당 영역도 함께 맞춘다.
            switch (id)
            {
                case "lost_path": Actor(54, 82, 28, 39); break;
                case "same_tree": Actor(144, 79, 51, 48); break;
                case "passing_nights": Actor(141, 80, 35, 39); break;
                case "last_sleep": Actor(83, 52, 143, 77); break;
                case "awakening": Soul(150, 28, 34, 48); Actor(112, 82, 102, 47); break;
                case "refusal": Soul(143, 76, 32, 39); break;
                case "possession": Soul(63, 16, 35, 49); Actor(70, 55, 111, 76); break;
                case "discovery":
                    Soul(31, 48, 30, 36); Actor(27, 76, 64, 45);
                    Actor(126, 70, 49, 48); Actor(173, 82, 40, 37);
                    Actor(212, 72, 53, 47); Actor(266, 65, 53, 55); break;
                case "interception":
                    Soul(28, 32, 28, 34); Actor(9, 60, 70, 65);
                    Actor(104, 59, 58, 60); Actor(162, 69, 49, 52);
                    Actor(213, 49, 54, 67); Actor(270, 22, 49, 94); break;
                case "collapse": Soul(148, 21, 28, 35); Actor(114, 68, 86, 54); break;
                case "warden": Soul(48, 111, 25, 32); Actor(110, 1, 207, 132); break;
                case "inspector": Soul(29, 102, 21, 26); Actor(133, 27, 66, 79, true); break;
                case "hunter": Soul(50, 113, 25, 29); Actor(91, 4, 214, 127, true); break;
                case "hunter_defeated": Soul(85, 92, 25, 33); break;
                case "no_collector": Soul(65, 81, 22, 30); break;
                case "afterlife_escape":
                    Soul(233, 87, 40, 49); Actor(22, 59, 63, 58, true);
                    Actor(59, 24, 53, 54, true); Actor(105, 57, 64, 56, true);
                    Actor(170, 29, 72, 64, true); break;
                case "victims_return":
                    Soul(15, 79, 43, 57); Actor(55, 49, 63, 69, true);
                    Actor(113, 55, 59, 63, true); Actor(169, 45, 64, 71, true);
                    Actor(231, 18, 86, 98, true); break;
                case "soul_retribution":
                    Soul(186, 84, 27, 35); Actor(5, 39, 77, 59, true);
                    Actor(87, 50, 54, 49, true); Actor(48, 75, 66, 46, true);
                    Actor(114, 78, 62, 43, true); break;
                case "still_running":
                    Soul(174, 86, 16, 18); Actor(13, 66, 103, 37, true); break;
            }
        }

        private void Soul(int x, int y, int w, int h) => Add(new RectInt(x, y, w, h), true, true);
        private void Actor(int x, int y, int w, int h, bool floating = false) => Add(new RectInt(x, y, w, h), false, floating);

        private void Add(RectInt bounds, bool soul, bool floating)
        {
            var mask = new bool[Width * Height];
            for (var y = bounds.yMin; y < bounds.yMax; y++)
            for (var x = bounds.xMin; x < bounds.xMax; x++)
            {
                var c = palette[original[y * Width + x]];
                var cyan = c.b > 105 && c.g > 70 && c.r < c.g * .85f;
                var blue = c.b > 100 && c.b > c.g * 1.4f && c.r < c.b * .6f;
                var warm = c.r >= 20 && c.r > c.g * 1.1f;
                var metal = c.r >= 45 && c.r >= c.g * .85f && c.b - c.r < 80 && c.r + c.g + c.b > 240;
                mask[y * Width + x] = soul ? cyan || blue : warm || metal;
            }
            // 한 픽셀 외곽선과 눈처럼 내부에 둘러싸인 픽셀도 같은 몸에 포함한다.
            var expanded = (bool[])mask.Clone();
            for (var y = bounds.yMin + 1; y < bounds.yMax - 1; y++)
            for (var x = bounds.xMin + 1; x < bounds.xMax - 1; x++)
            {
                var p = y * Width + x;
                expanded[p] |= mask[p - 1] || mask[p + 1] || mask[p - Width] || mask[p + Width];
            }
            FillHoles(expanded, bounds);
            var positions = new List<int>();
            var colors = new List<byte>();
            var backdrop = new List<byte>();
            for (var y = bounds.yMin; y < bounds.yMax; y++)
            for (var x = bounds.xMin; x < bounds.xMax; x++)
            {
                var p = y * Width + x;
                if (!expanded[p]) continue;
                positions.Add(p); colors.Add(original[p]); backdrop.Add(FindBackdrop(x, y, expanded));
            }
            if (positions.Count == 0) return;
            layers.Add(new Layer {
                positions = positions.ToArray(), colors = colors.ToArray(), backdrop = backdrop.ToArray(),
                bounds = bounds, soul = soul, floating = floating, phase = layers.Count * .73f
            });
        }

        private static void FillHoles(bool[] mask, RectInt bounds)
        {
            var visited = new bool[Width * Height];
            var queue = new Queue<int>();
            for (var x = bounds.xMin; x < bounds.xMax; x++) { Visit(x, bounds.yMin); Visit(x, bounds.yMax - 1); }
            for (var y = bounds.yMin; y < bounds.yMax; y++) { Visit(bounds.xMin, y); Visit(bounds.xMax - 1, y); }
            while (queue.Count > 0)
            {
                var p = queue.Dequeue(); var x = p % Width; var y = p / Width;
                Visit(x - 1, y); Visit(x + 1, y); Visit(x, y - 1); Visit(x, y + 1);
            }
            for (var y = bounds.yMin; y < bounds.yMax; y++)
            for (var x = bounds.xMin; x < bounds.xMax; x++)
                if (!visited[y * Width + x]) mask[y * Width + x] = true;
            void Visit(int x, int y)
            {
                if (x < bounds.xMin || x >= bounds.xMax || y < bounds.yMin || y >= bounds.yMax) return;
                var p = y * Width + x;
                if (mask[p] || visited[p]) return;
                visited[p] = true; queue.Enqueue(p);
            }
        }

        private byte FindBackdrop(int x, int y, bool[] mask)
        {
            // 그림에 가려진 배경은 가장 가까운 주변 픽셀로 채우고 이동 폭을 1~2px로 제한한다.
            for (var distance = 1; distance < Width; distance++)
            {
                var found = false; var darkest = int.MaxValue; byte result = original[y * Width + x];
                Sample(x - distance, y); Sample(x + distance, y); Sample(x, y - distance); Sample(x, y + distance);
                if (found) return result;
                void Sample(int xx, int yy)
                {
                    if (xx < 0 || xx >= Width || yy < 0 || yy >= Height || mask[yy * Width + xx]) return;
                    var value = original[yy * Width + xx]; var color = palette[value];
                    var light = color.r * 2 + color.g * 3 + color.b;
                    if (light < darkest) { darkest = light; result = value; found = true; }
                }
            }
            return original[y * Width + x];
        }

        public void Apply(byte[] target, float time)
        {
            if (time <= 0) return; // 첫 프레임은 승인한 원화와 정확히 같다.
            var tick = Mathf.Floor(time * 10) / 10f;
            foreach (var layer in layers)
            {
                var wave = Mathf.Sin(tick * (layer.soul ? 2.4f : 1.8f) + layer.phase) - Mathf.Sin(layer.phase);
                var dy = Mathf.RoundToInt(wave * (layer.soul ? 1.5f : .65f));
                var dx = spectral && layer.soul ? Mathf.RoundToInt(Mathf.Sin(tick * 1.6f) * 2) : 0;
                if (dy == 0 && dx == 0) continue;
                for (var i = 0; i < layer.positions.Length; i++) target[layer.positions[i]] = layer.backdrop[i];
                for (var i = 0; i < layer.positions.Length; i++)
                {
                    var p = layer.positions[i]; var x = p % Width; var y = p / Width;
                    var offsetY = layer.floating || y < layer.bounds.yMax - 5 ? dy : 0;
                    var xx = x + dx; var yy = y + offsetY;
                    if (xx >= 0 && xx < Width && yy >= 0 && yy < Height) target[yy * Width + xx] = layer.colors[i];
                }
            }
            // 화면은 1px만 천천히 흔든다. 글자와 버튼은 나중에 합성하므로 움직이지 않는다.
            var cameraX = Mathf.RoundToInt(Mathf.Sin(tick * .45f) * .8f);
            if (cameraX != 0)
            {
                Buffer.BlockCopy(target, 0, scratch, 0, scratch.Length);
                for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                    target[y * Width + x] = scratch[y * Width + Mathf.Clamp(x - cameraX, 0, Width - 1)];
            }
            // 어두운 잎·영혼 입자만 소량 더해 전체 그림의 밝기는 유지한다.
            for (var i = 0; i < 8; i++)
            {
                var x = (int)Mathf.Repeat(seed % 311 + i * 47 - tick * (3 + i % 3), Width);
                var y = 24 + (int)Mathf.Repeat(seed % 71 + i * 19 + tick * (1 + i % 2), 102);
                var blink = (Mathf.FloorToInt(tick * 3) + i) % 5 == 0;
                if (blink) target[y * Width + x] = (byte)(spectral ? 31 : 8);
            }
        }
    }
}
