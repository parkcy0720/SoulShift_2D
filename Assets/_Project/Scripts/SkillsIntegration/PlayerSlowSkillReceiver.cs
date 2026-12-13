using SoulShift.Player;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>Forward to A's existing status owner; never store HP, movement or status timers.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerStatusEffects))]
    public sealed class PlayerSlowSkillReceiver : MonoBehaviour, ISkillSlowReceiver
    {
        private PlayerStatusEffects status;
        private void Awake() => status = GetComponent<PlayerStatusEffects>();
        public bool TryApplySkillSlow(float speedMultiplier, float seconds, GameObject source) => isActiveAndEnabled && status != null
            && status.isActiveAndEnabled && status.ApplySlow(speedMultiplier, seconds);
    }
}
