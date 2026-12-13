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
        private float damageMultiplier = 1f;

        public EnemyDefinition Definition => definition;
        public float HealthMultiplier => health == null ? 1f : health.HealthMultiplier;
        /// <summary>공격 시스템이 definition.AttackDamage에 곱하는 런타임 배율. 기본값 1.</summary>
        public float DamageMultiplier => damageMultiplier;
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

        /// <summary>
        /// 시간 구간별 난이도 배율을 이 개체에만 적용한다. 생성 직후 호출을 가정하며, 공유 원본인
        /// EnemyDefinition 값은 바꾸지 않는다. 배율은 누적되지 않고 원본 값 기준으로 덮어쓴다.
        /// 0 이하·비정상 값이 하나라도 있거나 사망한 적이면 아무것도 바꾸지 않고 false를 반환한다.
        /// 배율 값 자체는 미정(TBD-09)이다.
        /// </summary>
        public bool ApplyDifficulty(float healthMultiplier, float damageMultiplier)
        {
            ResolveComponents();
            if (!EnemyHealth.IsValidMultiplier(healthMultiplier)
                || !EnemyHealth.IsValidMultiplier(damageMultiplier)
                || health == null
                || !health.SetHealthMultiplier(healthMultiplier))
            {
                return false;
            }

            this.damageMultiplier = damageMultiplier;
            return true;
        }

        private bool ApplyDefinition()
        {
            damageMultiplier = 1f;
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

            // 사망 애니메이션이 연결된 프리팹은 Death/Corpse 스프라이트를 그대로 보여준다.
            var sprite = GetComponentInChildren<SpriteRenderer>();
            if (sprite != null && GetComponentInChildren<EnemyAnimator2D>() == null)
            {
                sprite.color = new Color(0.45f, 0.45f, 0.45f, 0.8f);
            }

            if (corpse == null || !corpse.Activate(definition))
            {
                // 사망 연출이 끝날 때까지 본체를 남겨야 하는 개체는 그 컴포넌트가 직접 정리한다.
                var hold = GetComponent<IEnemyDeathHold>();
                if (hold == null || !hold.HoldsBodyUntilDone)
                {
                    Destroy(gameObject);
                }
            }
        }
    }
}
