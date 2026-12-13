#if UNITY_EDITOR
using System;
using SoulShift.WardenLava;
using UnityEngine;

namespace SoulShift.HunterMapAssets.Editor
{
    /// <summary>Art preview only. Runtime damage must use its own matching surface mask when integrated.</summary>
    public static class HunterLavaArtRasterizer
    {
        public const float TargetCoverage = .18f;
        public const float BankWidth = .18f;

        public static Texture2D Bake(LavaRiftLayout layout, Texture2D molten, Texture2D pebbles)
        {
            const int ppu = 32;
            var width = layout.Width * ppu; var height = layout.Height * ppu;
            var field = new float[width * height];
            for (var y = 0; y < height; y++) for (var x = 0; x < width; x++)
            {
                var wx = (x + .5) / ppu; var wy = (y + .5) / ppu;
                var center = layout.SignedDistance(wx, wy);
                var average = (center * 4 + layout.SignedDistance(wx - .18, wy) +
                    layout.SignedDistance(wx + .18, wy) + layout.SignedDistance(wx, wy - .18) +
                    layout.SignedDistance(wx, wy + .18)) / 8;
                // Erosion only: never encroach on the source layout's reserved safe routes.
                field[y * width + x] = (float)Math.Min(center, average);
            }
            var sorted = (float[])field.Clone(); Array.Sort(sorted);
            var threshold = sorted[(int)(sorted.Length * (1 - TargetCoverage))];
            var lava = molten.GetPixels32(); var rock = pebbles.GetPixels32();
            var pixels = new Color32[field.Length]; var hot = 0;
            for (var y = 0; y < height; y++) for (var x = 0; x < width; x++)
            {
                var i = y * width + x; var d = field[i] - threshold;
                if (d >= 0) { pixels[i] = Sample(lava, molten.width, molten.height, x, y); hot++; }
                else if (d > -BankWidth)
                {
                    var color = Sample(rock, pebbles.width, pebbles.height, x, y);
                    // Soft, broken deposits, without a black shadow or luminous contour line.
                    var grain = Mathf.PerlinNoise(x * .21f + layout.Seed, y * .21f);
                    color.a = (byte)(255 * Mathf.Clamp01(1 + d / BankWidth) * Mathf.Lerp(.35f, .8f, grain));
                    pixels[i] = color;
                }
            }
            var coverage = hot / (double)pixels.Length;
            if (Math.Abs(coverage - TargetCoverage) > .002)
                throw new InvalidOperationException("Hunter art coverage differs from 18%: " + coverage);
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                { name = "HunterReducedLavaArt_" + layout.Seed, filterMode = FilterMode.Point };
            texture.SetPixels32(pixels); texture.Apply();
            Debug.Log("[HunterArt] Molten coverage=" + coverage.ToString("P2") + "; pebble bank width=" + BankWidth);
            return texture;
        }

        private static Color32 Sample(Color32[] pixels, int width, int height, int x, int y)
        {
            x %= width * 2; y %= height * 2;
            if (x >= width) x = width * 2 - x - 1;
            if (y >= height) y = height * 2 - y - 1;
            return pixels[y * width + x];
        }
    }
}
#endif
