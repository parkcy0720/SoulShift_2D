using System;

namespace SoulShift.WardenLava
{
    /// <summary>#628 용암 셀룰러 오토마타 설정. 모두 Inspector에서 바꾼다. 같은 시드와 같은 값이면 같은 결과다.</summary>
    [Serializable]
    public sealed class LavaCellularSettings
    {
        public float initialFill = .5f;
        public int smoothingPasses = 5;
        public int birthNeighbors = 5;
        public int surviveNeighbors = 4;
        public int stoneSpacing = 4;
        public float stoneChance = .8f;
        public int stoneSize = 2;
        public float coverageTolerance = .15f;

        public static LavaCellularSettings CreateDefault() => new LavaCellularSettings();

        public void Validate()
        {
            if (float.IsNaN(initialFill) || initialFill <= 0 || initialFill >= 1) throw new ArgumentOutOfRangeException(nameof(initialFill));
            if (smoothingPasses < 0 || smoothingPasses > 20) throw new ArgumentOutOfRangeException(nameof(smoothingPasses));
            if (birthNeighbors < 0 || birthNeighbors > 8) throw new ArgumentOutOfRangeException(nameof(birthNeighbors));
            if (surviveNeighbors < 0 || surviveNeighbors > 8) throw new ArgumentOutOfRangeException(nameof(surviveNeighbors));
            if (stoneSpacing < 3) throw new ArgumentOutOfRangeException(nameof(stoneSpacing));
            if (float.IsNaN(stoneChance) || stoneChance < 0 || stoneChance > 1) throw new ArgumentOutOfRangeException(nameof(stoneChance));
            if (stoneSize < 1 || stoneSize > 4) throw new ArgumentOutOfRangeException(nameof(stoneSize));
            if (float.IsNaN(coverageTolerance) || coverageTolerance < 0 || coverageTolerance > 1) throw new ArgumentOutOfRangeException(nameof(coverageTolerance));
        }
    }
}
