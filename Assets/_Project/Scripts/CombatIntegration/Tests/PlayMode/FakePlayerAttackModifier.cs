using UnityEngine;

namespace SoulShift.Combat.Tests
{
    /// <summary>테스트용 가짜 배율(#293). 실제 구현은 C가 나중에 만든다.</summary>
    public sealed class FakePlayerAttackModifier : MonoBehaviour, IPlayerAttackModifier
    {
        public float multiplier = 1f;
        public float AttackMultiplier => multiplier;
    }
}
