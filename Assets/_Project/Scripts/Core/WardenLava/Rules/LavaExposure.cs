using System;

namespace SoulShift.WardenLava
{
    public sealed class LavaExposure
    {
        public const float Damage = 10f;
        public const double Interval = 1.0;
        private double elapsed, nextAllowed;

        /// <summary>One player-wide gate, not one timer per pool/collider. Pauses freeze the gate.</summary>
        public bool Step(double delta, bool onMoltenGround, bool immune, bool suspended)
        {
            if (suspended) return false;
            if (delta < 0 || double.IsNaN(delta) || double.IsInfinity(delta)) throw new ArgumentOutOfRangeException(nameof(delta));
            elapsed += delta;
            if (!onMoltenGround || immune || elapsed + 0.000001 < nextAllowed) return false;
            nextAllowed = elapsed + Interval;
            return true;
        }

        public void Reset() { elapsed = 0; nextAllowed = 0; }
    }
}
