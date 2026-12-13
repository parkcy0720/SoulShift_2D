using UnityEngine;

namespace SoulShift.WardenLava
{
    /// <summary>World-aligned material and relief, clipped by the exact field used for damage. No per-tile shore seams.</summary>
    public static class LavaRiftRasterizer
    {
        public const int PixelsPerUnit = 32;
        public const float BankWidth = .55f;

        public static Texture2D Bake(LavaRiftLayout layout, Texture2D molten, Texture2D basalt)
            => BakeSurface(layout, molten, basalt, false);

        public static Texture2D BakeHunter(LavaRiftLayout layout, Texture2D molten, Texture2D pebbles)
            => BakeSurface(layout, molten, pebbles, true);

        private static Texture2D BakeSurface(LavaRiftLayout layout, Texture2D molten, Texture2D basalt, bool hunter)
        {
            var bankWidth = hunter ? .18f : BankWidth;
            var width = layout.Width * PixelsPerUnit; var height = layout.Height * PixelsPerUnit;
            var pixels = new Color32[width * height];
            var lava = molten.GetPixels32(); var rock = basalt.GetPixels32();
            for (var y = 0; y < height; y++) for (var x = 0; x < width; x++)
            {
                var wx = (x + .5) / PixelsPerUnit; var wy = (y + .5) / PixelsPerUnit;
                var d = layout.SignedDistance(wx, wy);
                if (d < -bankWidth) continue;
                if (d >= 0)
                {
                    var color = Sample(lava, molten.width, molten.height, x + layout.Seed % 127, y);
                    // A thin, readable molten lip. No bloom or white noise over the whole floor.
                    if (!hunter && d < .055) color = Color32.Lerp(color, new Color32(255, 147, 30, 255), .7f);
                    pixels[y * width + x] = color;
                }
                else
                {
                    var color = Sample(rock, basalt.width, basalt.height, x, y);
                    if (hunter)
                    {
                        color.a = (byte)(255 * Mathf.Clamp01((float)(1 + d / bankWidth)) * (.35f + Hash(x / 3, y / 3, layout.Seed) * .45f));
                        pixels[y * width + x] = color;
                        continue;
                    }
                    var grain = Hash(x / 5, y / 4, layout.Seed);
                    var face = layout.SignedDistance(wx, wy + .125) - layout.SignedDistance(wx, wy - .125);
                    var shade = face > 0 ? .48f : .9f;
                    color = Multiply(color, shade + grain * .13f);
                    if (d > -.09) color = Color32.Lerp(color, new Color32(117, 44, 20, 255), .45f);
                    if (d < -.45) color.a = (byte)(255 * Mathf.Clamp01((float)((d + BankWidth) / .10)));
                    pixels[y * width + x] = color;
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            { name = "WardenOrganicRifts_" + layout.Seed, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            texture.SetPixels32(pixels); texture.Apply(false, false); return texture;
        }

        private static Color32 Sample(Color32[] pixels, int width, int height, int x, int y)
        {
            // Mirrored material repeat hides source borders without any grid-shaped contour.
            x = Mirror(x, width); y = Mirror(y, height); return pixels[y * width + x];
        }
        private static int Mirror(int x, int size) { x = (x % (size * 2) + size * 2) % (size * 2); return x < size ? x : size * 2 - x - 1; }
        private static Color32 Multiply(Color32 c, float v) => new Color32((byte)(c.r * v), (byte)(c.g * v), (byte)(c.b * v), 255);
        private static float Hash(int x, int y, int seed) { unchecked { var h = (uint)(x * 374761393 + y * 668265263 + seed); h = (h ^ h >> 13) * 1274126177u; return (h & 255) / 255f; } }
    }
}
