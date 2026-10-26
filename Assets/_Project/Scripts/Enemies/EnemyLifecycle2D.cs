using SoulShift.Combat;
using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>EnemyDefinition 한 곳에서 런타임 컴포넌트를 초기화하고 사망을 시체 상태로 전환한다.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(EnemyHealth))]
    [RequireComponent(typeof(EnemyBrain2D), typeof(EnemyCorpse))]
    public sealed class EnemyLifecycle2D : MonoBehaviour
    {
        [SerializeField] private EnemyDefinition definition;
        [SerializeField] private Transform initialTarget;

        private Rigidbody2D body;
        private Collider2D bodyCollider;
        private EnemyHealth health;
        private EnemyBrain2D brain;
        private EnemyCorpse corpse;
        private bool subscribedToDeath;

        public EnemyDefinition Definition => definition;
        public EnemyHealth Health => health;
        public EnemyBrain2D Brain => brain;
        public EnemyCorpse Corpse => corpse;

        private void Awake()
        {
            ResolveComponents();
            ApplyDefinition();
        }

        private void OnEnable()
        {
            ResolveComponents();
            SubscribeToDeath();
        }

        private void OnDisable()
        {
            if (health != null && subscribedToDeath)
            {
                health.Died -= OnDied;
                subscribedToDeath = false;
            }
        }

        public bool Configure(EnemyDefinition value, Transform target = null)
        {
            definition = value;
            initialTarget = target;
            ResolveComponents();
            SubscribeToDeath();
            return ApplyDefinition();
        }

        public void SetTarget(Transform target)
        {
            initialTarget = target;
            if (brain != null)
            {
                brain.SetTarget(target);
            }
        }

        public bool ApplyDamage(float amount, GameObject source = null)
        {
            return health != null && health.TryTakeDamage(new DamageInfo(amount, source));
        }

        private bool ApplyDefinition()
        {
            if (definition == null || !definition.IsValid || health == null || brain == null)
            {
                return false;
            }

            return health.Initialize(definition) && brain.Configure(definition, initialTarget);
        }

        private void ResolveComponents()
        {
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (bodyCollider == null) bodyCollider = GetComponent<Collider2D>();
            if (health == null) health = GetComponent<EnemyHealth>();
            if (brain == null) brain = GetComponent<EnemyBrain2D>();
            if (corpse == null) corpse = GetComponent<EnemyCorpse>();
        }

        private void SubscribeToDeath()
        {
            if (health == null || subscribedToDeath)
            {
                return;
            }

            health.Died += OnDied;
            subscribedToDeath = true;
        }

        private void OnDied(EnemyDeathInfo _)
        {
            brain.MarkDead();
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.bodyType = RigidbodyType2D.Kinematic;

            var sprite = GetComponentInChildren<SpriteRenderer>();
            if (sprite != null)
            {
                sprite.color = new Color(0.45f, 0.45f, 0.45f, 0.8f);
            }

            if (corpse == null || !corpse.Activate(definition))
            {
                Destroy(gameObject);
            }
        }
    }
}
