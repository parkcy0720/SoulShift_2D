using SoulShift.Enemies;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>
    /// Forward to B's existing status owner; its immunity, life and stacking rules remain authoritative.
    /// The only skill slow today is the Mage frost field, so it is forwarded as a frost slow (snowflake marker, #430).
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(EnemyStatusEffects))]
    public sealed class EnemySlowSkillReceiver : MonoBehaviour, ISkillSlowReceiver
    {
        private EnemyStatusEffects status;
        private void Awake() => status = GetComponent<EnemyStatusEffects>();
        public bool TryApplySkillSlow(float speedMultiplier, float seconds, GameObject source) => isActiveAndEnabled && status != null
            && status.isActiveAndEnabled && status.ApplyFrostSlow(speedMultiplier, seconds);
    }
}
