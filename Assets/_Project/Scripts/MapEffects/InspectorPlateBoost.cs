using System;

namespace SoulShift.MapEffects
{
    /// <summary>#549: elapsed combat time only; no attack/animation time scale.</summary>
    public sealed class InspectorPlateBoost
    {
        // #789: 80개(#779)에서 1.5배로 늘림. 임시값, 플레이테스트 뒤 조정.
        public const int PlateCount = 120;
        public const float Duration = 5f;
        public const float SpeedMultiplier = 3f;
        public const float Radius = .6f;
        public const float SpawnClearance = 2f;
        public float Remaining { get; private set; }
        public float Multiplier => Remaining > 0f ? SpeedMultiplier : 1f;

        public bool TryTrigger(MapEffectBody body)
        {
            if (MapImmunity.IsImmune(MapEffectMap.Platform, body)) return false;
            Remaining = Duration;
            return true;
        }

        public void Advance(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) return;
            Remaining = Math.Max(0f, Remaining - seconds);
        }

        public void Reset() => Remaining = 0f;
    }
}

