using SoulShift.Player;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>Forward to A's existing status owner; never store HP, movement or status timers.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerStatusEffects))]
    public sealed class PlayerStunSkillReceiver : MonoBehaviour, ISkillStunReceiver
    {
        private PlayerStatusEffects status;
        private void Awake() => status = GetComponent<PlayerStatusEffects>();
        public bool TryStun(float seconds, GameObject source) => isActiveAndEnabled && status != null
            && status.isActiveAndEnabled && status.ApplyStun(seconds);
    }
}
