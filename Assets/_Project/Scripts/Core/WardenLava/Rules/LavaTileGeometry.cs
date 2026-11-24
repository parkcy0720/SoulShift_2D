using System;

namespace SoulShift.WardenLava
{
    /// <summary>32px source-art shoreline geometry. Pixel Y is measured from the PNG top.</summary>
    public static class LavaTileGeometry
    {
        public const int PixelsPerUnit = 32;
        public const double HotInteriorDistance = 8.0;
        private static readonly int[] hotPixels = BuildHotPixels();

        public static int NormalizeMask(int m)
        {
            if ((m & 5) != 5) m &= ~2;
            if ((m & 20) != 20) m &= ~8;
            if ((m & 80) != 80) m &= ~32;
            if ((m & 65) != 65) m &= ~128;
            return m & 255;
        }

        public static double ShoreDistance(int mask, int x, int y)
        {
            double d = 100;
            var rx = (Math.Min(x, 31 - x) / 4) % 2;
            var ry = (Math.Min(y, 31 - y) / 4) % 2;
            if ((mask & 1) == 0) d = Math.Min(d, y - 4 - rx);
            if ((mask & 4) == 0) d = Math.Min(d, 27 - x - ry);
            if ((mask & 16) == 0) d = Math.Min(d, 27 - y - rx);
            if ((mask & 64) == 0) d = Math.Min(d, x - 4 - ry);
            if ((mask & 65) == 65 && (mask & 128) == 0) d = Math.Min(d, Radius(x, y) - 4);
            if ((mask & 5) == 5 && (mask & 2) == 0) d = Math.Min(d, Radius(31 - x, y) - 4);
            if ((mask & 20) == 20 && (mask & 8) == 0) d = Math.Min(d, Radius(31 - x, 31 - y) - 4);
            if ((mask & 80) == 80 && (mask & 32) == 0) d = Math.Min(d, Radius(x, 31 - y) - 4);
            if ((mask & 65) == 0 && x < 10 && y < 10) d = Math.Min(d, 6 - Radius(x - 10, y - 10));
            if ((mask & 5) == 0 && x > 21 && y < 10) d = Math.Min(d, 6 - Radius(x - 21, y - 10));
            if ((mask & 20) == 0 && x > 21 && y > 21) d = Math.Min(d, 6 - Radius(x - 21, y - 21));
            if ((mask & 80) == 0 && x < 10 && y > 21) d = Math.Min(d, 6 - Radius(x - 10, y - 21));
            return d;
        }

        public static bool IsHotPixel(int mask, int x, int y) =>
            x >= 0 && x < 32 && y >= 0 && y < 32 && ShoreDistance(NormalizeMask(mask), x, y) >= HotInteriorDistance;
        public static int HotPixelCount(int mask) => hotPixels[NormalizeMask(mask)];
        private static double Radius(int x, int y) => Math.Sqrt(x * x + y * y);
        private static int[] BuildHotPixels()
        {
            var counts = new int[256];
            for (var m = 0; m < 256; m++)
                for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++)
                    if (IsHotPixel(m, x, y)) counts[m]++;
            return counts;
        }
    }
}
