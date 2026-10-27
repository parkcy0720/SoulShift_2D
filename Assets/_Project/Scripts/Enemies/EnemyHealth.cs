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
        private float healthMultiplier = 1f;

        public EnemyDefinition Definition { get; private set; }
        public bool IsAlive { get; private set; }
        public float CurrentHealth => currentHealth;
        public float HealthMultiplier => healthMultiplier;
        public float MaxHealth => Definition == null ? 0f : Definition.MaxHealth * healthMultiplier;

        /// <summary>이 개체의 사망 때 한 번만 호출된다.</summary>
        public event Action<EnemyDeathInfo> Died;

        public bool Initialize(EnemyDefinition definition)
        {
            if (definition == null || !definition.IsValid)
            {
                return false;
            }

            Definition = definition;
            healthMultiplier = 1f;
            currentHealth = definition.MaxHealth;
            deathRaised = false;
            IsAlive = true;
            return true;
        }

        /// <summary>
        /// 원본 최대 체력 대비 배율을 설정한다. 원본 정의는 바꾸지 않으며 현재 체력은 같은 비율로 맞춘다.
        /// 0 이하·비정상 값이나 사망한 개체에는 적용하지 않는다.
        /// </summary>
        public bool SetHealthMultiplier(float multiplier)
        {
            if (!IsAlive || Definition == null || !IsValidMultiplier(multiplier))
            {
                return false;
            }

            var ratio = currentHealth / MaxHealth;
            healthMultiplier = multiplier;
            currentHealth = MaxHealth * ratio;
            return true;
        }

        internal static bool IsValidMultiplier(float multiplier)
        {
            return multiplier > 0f && !float.IsInfinity(multiplier);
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
