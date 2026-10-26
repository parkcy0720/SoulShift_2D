using System;
using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>사망한 일반 적을 설정된 시간 동안 빙의 가능한 Trigger로 제공한다.</summary>
    [DisallowMultipleComponent]
    public sealed class EnemyCorpse : MonoBehaviour, IPossessableCorpse
    {
        [SerializeField] private Collider2D interactionTrigger;

        private EnemyDefinition definition;
        private float remainingLifetime;

        public string BodyId => definition == null ? string.Empty : definition.Id;
        public EnemyDefinition Definition => definition;
        public Transform Transform => transform;
        public bool IsAvailable { get; private set; }
        public float RemainingLifetime => Mathf.Max(0f, remainingLifetime);

        public event Action<bool> AvailabilityChanged;

        private void Awake()
        {
            if (interactionTrigger == null)
            {
                interactionTrigger = GetComponent<Collider2D>();
            }
        }

        private void Update()
        {
            if (!IsAvailable)
            {
                return;
            }

            remainingLifetime -= Time.deltaTime;
            if (remainingLifetime <= 0f)
            {
                Expire();
            }
        }

        public bool Activate(EnemyDefinition value)
        {
            if (interactionTrigger == null)
            {
                interactionTrigger = GetComponent<Collider2D>();
            }

            if (value == null || !value.IsValid || !value.LeavesPossessableCorpse
                || interactionTrigger == null)
            {
                return false;
            }

            definition = value;
            remainingLifetime = value.CorpseLifetime;
            interactionTrigger.enabled = true;
            interactionTrigger.isTrigger = true;
            IsAvailable = true;
            AvailabilityChanged?.Invoke(true);
            return true;
        }

        public bool TryConsume()
        {
            if (!IsAvailable)
            {
                return false;
            }

            MakeUnavailable();
            RemoveOwner();
            return true;
        }

        private void Expire()
        {
            MakeUnavailable();
            RemoveOwner();
        }

        private void MakeUnavailable()
        {
            IsAvailable = false;
            remainingLifetime = 0f;
            if (interactionTrigger != null)
            {
                interactionTrigger.enabled = false;
            }

            AvailabilityChanged?.Invoke(false);
        }

        private void RemoveOwner()
        {
            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
            }
        }
    }
}
