using System;
using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Enemies
{
    [DisallowMultipleComponent]
    public sealed class EnemyHealth : MonoBehaviour, IDamageable
    {
        [SerializeField, HideInInspector] private float currentHealth;

        private bool deathRaised;

        public EnemyDefinition Definition { get; private set; }
        public bool IsAlive { get; private set; }
        public float CurrentHealth => currentHealth;
        public float MaxHealth => Definition == null ? 0f : Definition.MaxHealth;

        /// <summary>이 개체의 사망 때 한 번만 호출된다.</summary>
        public event Action<EnemyDeathInfo> Died;

        public bool Initialize(EnemyDefinition definition)
        {
            if (definition == null || !definition.IsValid)
            {
                return false;
            }

            Definition = definition;
            currentHealth = definition.MaxHealth;
            deathRaised = false;
            IsAlive = true;
            return true;
        }

        public bool TryTakeDamage(DamageInfo damage)
        {
            if (!IsAlive || !damage.IsValid)
            {
                return false;
            }

            currentHealth = Mathf.Max(0f, currentHealth - damage.Amount);
            if (currentHealth > 0f)
            {
                return true;
            }

            IsAlive = false;
            if (deathRaised)
            {
                return true;
            }

            deathRaised = true;
            var info = new EnemyDeathInfo(Definition.Id, gameObject, transform.position, damage);
            Died?.Invoke(info);
            EnemyDeathEvents.Raise(info);
            return true;
        }
    }
}
