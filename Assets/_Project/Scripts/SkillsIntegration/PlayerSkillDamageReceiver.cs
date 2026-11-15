using SoulShift.Combat;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>Expose A's existing body HP to Combat queries without owning any HP state.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerStateController))]
    public sealed class PlayerSkillDamageReceiver : MonoBehaviour, IDamageable
    {
        private PlayerStateController player;
        private void Awake() => player = GetComponent<PlayerStateController>();
        public bool IsAlive => isActiveAndEnabled && player != null && player.isActiveAndEnabled
            && player.Form == PlayerForm.Body && !player.IsGameOverRequested && player.CurrentHp > 0f;
        public float CurrentHealth => player != null ? player.CurrentHp : 0f;
        public float MaxHealth => player != null ? player.MaxHp : 0f;
        public bool TryTakeDamage(DamageInfo damage) => IsAlive && damage.IsValid
            && player.TakeDamage(damage.Amount, damage.Source);
    }
}
