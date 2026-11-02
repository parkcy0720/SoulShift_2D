using SoulShift.Player;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>골렘 밀쳐내기를 A의 상태이상 소유자(PlayerStatusEffects)로 전달만 한다. 위치·속도·타이머를 직접 다루지 않는다.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerStatusEffects))]
    public sealed class PlayerKnockbackSkillReceiver : MonoBehaviour, ISkillKnockbackReceiver
    {
        private PlayerStatusEffects status;
        private void Awake() => status = GetComponent<PlayerStatusEffects>();
        public bool TryKnockback(Vector2 direction, float distance) => isActiveAndEnabled && status != null
            && status.isActiveAndEnabled && status.ApplyKnockback(direction, distance);
    }
}
