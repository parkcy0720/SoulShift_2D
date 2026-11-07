using UnityEngine;

namespace SoulShift.Combat
{
    // 피해 수치와 별개인 연출 정보. 투사체가 날아가는 중 육체를 바꿔도 발사 때의 느낌을 유지한다.
    public enum ImpactStyle { Magic, Slash, Pierce, Heavy, Soul }

    /// <summary>한 번의 피해 요청에 필요한 최소 정보.</summary>
    public readonly struct DamageInfo
    {
        public DamageInfo(float amount, GameObject source = null) : this(amount, source, ImpactStyle.Magic) { }

        public DamageInfo(float amount, GameObject source, ImpactStyle style)
        {
            Amount = amount;
            Source = source;
            Style = style;
        }

        public float Amount { get; }
        public GameObject Source { get; }
        public ImpactStyle Style { get; }

        public bool IsValid => Amount > 0f && !float.IsNaN(Amount) && !float.IsInfinity(Amount);
    }
}
