using SoulShift.Enemies;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>Forward to B's existing status owner; its immunity, life and stacking rules remain authoritative.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(EnemyStatusEffects))]
    public sealed class EnemySlowSkillReceiver : MonoBehaviour, ISkillSlowReceiver
    {
        private EnemyStatusEffects status;
        private void Awake() => status = GetComponent<EnemyStatusEffects>();
        public bool TryApplySkillSlow(float speedMultiplier, float seconds, GameObject source) => isActiveAndEnabled && status != null
            && status.isActiveAndEnabled && status.ApplySlow(speedMultiplier, seconds);
    }
}
