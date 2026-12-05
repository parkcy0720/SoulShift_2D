using System;

namespace SoulShift.MapEffects
{
    /// <summary>#549: elapsed combat time only; no attack/animation time scale.</summary>
    public sealed class InspectorPlateBoost
    {
        // #779: 보스전 맵이 기존 맵(70×46)으로 넓어져, 예전 감찰관 전투(40×28에 28개)와 같은 밀도가 되도록 80개.
        public const int PlateCount = 80;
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

