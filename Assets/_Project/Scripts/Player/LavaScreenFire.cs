using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 화면 아래·좌우 가장자리에서 타오르는 픽셀 불길과 불씨를 저해상도 텍스처에 그린다(#787).
    /// 시간만 받아 그리며 게임 상태는 읽지 않는다. 가운데는 항상 비워 둔다.
    /// </summary>
    public static class LavaScreenFire
    {
        public const int Width = 160;
        public const int Height = 90;

        private const int EmberCount = 36;
        private static readonly Color32 Core = new Color32(255, 224, 96, 235);
        private static readonly Color32 Flame = new Color32(255, 128, 20, 215);
        private static readonly Color32 Edge = new Color32(196, 30, 8, 170);
        private static readonly Color32 Glow = new Color32(150, 12, 4, 90);

        /// <param name="pixels">Width×Height 크기. 아래 줄부터 채운다.</param>
        public static void Paint(Color32[] pixels, float time)
        {
            for (var x = 0; x < Width; x++)
            {
                // 불기둥마다 높이가 따로 출렁인다.
                var tongue = Mathf.Clamp01((Mathf.PerlinNoise(x * .16f, time * 2.2f) - .25f) * 2f);
                var bottomHeight = Height * (.1f + .36f * tongue * tongue);
                for (var y = 0; y < Height; y++)
                {
                    var side = Mathf.Min(x, Width - 1 - x);
                    var sideWidth = Width * (.01f + .13f * Mathf.PerlinNoise(y * .13f - time * 3.1f, x < Width / 2 ? 3.7f : 9.2f));
                    // 위로 갈수록 옆 불길은 가늘어진다.
                    sideWidth *= Mathf.Max(.01f, 1f - .95f * y / Height);
                    var heat = Mathf.Max(1f - y / bottomHeight, 1f - side / sideWidth);
                    // 위로 흘러가는 노이즈로 불꽃 끝을 찢는다.
                    heat += (Mathf.PerlinNoise(x * .19f, y * .15f - time * 4.5f) - .5f) * 1.1f * Mathf.Clamp01(heat + .35f);
                    pixels[y * Width + x] = heat > .72f ? Core : heat > .44f ? Flame : heat > .18f ? Edge
                        : heat > 0f ? Glow : default;
                }
            }

            for (var i = 0; i < EmberCount; i++)
            {
                var seed = Mathf.Repeat(i * .618034f, 1f);
                var life = Mathf.Repeat(seed * 7f + time * (.45f + .5f * seed), 1f);
                // 불씨는 화면 가장자리 쪽에서만 올라간다.
                var lane = seed < .5f ? seed * .5f : 1f - (1f - seed) * .5f;
                var x = Mathf.RoundToInt(lane * (Width - 2) + Mathf.Sin(time * 3f + i) * 3f);
                var y = Mathf.RoundToInt(life * Height * .85f);
                if (x < 0 || x >= Width - 1 || y < 0 || y >= Height - 1) continue;
                var color = life < .45f ? Core : Flame;
                pixels[y * Width + x] = color;
                if (i % 3 == 0) pixels[y * Width + x + 1] = pixels[(y + 1) * Width + x] = color;
            }
        }
    }
}
