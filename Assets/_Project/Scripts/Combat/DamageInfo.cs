using UnityEngine;

namespace SoulShift.Combat
{
    /// <summary>한 번의 피해 요청에 필요한 최소 정보.</summary>
    public readonly struct DamageInfo
    {
        public DamageInfo(float amount, GameObject source = null)
        {
            Amount = amount;
            Source = source;
        }

        public float Amount { get; }
        public GameObject Source { get; }

        public bool IsValid => Amount > 0f && !float.IsNaN(Amount) && !float.IsInfinity(Amount);
    }
}
