using SoulShift.Enemies;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>Forward to B's existing status owner; its immunity, life and stacking rules remain authoritative.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(EnemyStatusEffects))]
    public sealed class EnemyStunSkillReceiver : MonoBehaviour, ISkillStunReceiver
    {
        private EnemyStatusEffects status;
        private void Awake() => status = GetComponent<EnemyStatusEffects>();
        public bool TryStun(float seconds, GameObject source) => isActiveAndEnabled && status != null
            && status.isActiveAndEnabled && status.ApplyStun(seconds);
    }
}
