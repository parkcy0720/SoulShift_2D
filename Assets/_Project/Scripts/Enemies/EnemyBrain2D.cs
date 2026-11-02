using System;
using UnityEngine;

namespace SoulShift.Enemies
{
    public enum EnemyAiState
    {
        Idle,
        Chasing,
        Attacking,
        Dead
    }

    public readonly struct EnemyAttackRequest
    {
        public EnemyAttackRequest(EnemyBrain2D attacker, Transform target, float requestedAt)
        {
            Attacker = attacker;
            Target = target;
            RequestedAt = requestedAt;
        }

        public EnemyBrain2D Attacker { get; }
        public Transform Target { get; }
        public float RequestedAt { get; }
    }

    /// <summary>2D 평면에서 탐지·추적하고, 사거리 안에서 공격 요청만 발생시킨다.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D), typeof(EnemyHealth))]
    public sealed class EnemyBrain2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private bool findPlayerByTag = true;

        private Rigidbody2D body;
        private EnemyHealth health;
        private EnemyStatusEffects statusEffects;
        private EnemyDefinition definition;
        private float nextAttackAt;
        private bool subscribedToDeath;

        public EnemyAiState State { get; private set; } = EnemyAiState.Idle;
        public Transform Target => target;

        public event Action<EnemyAiState> StateChanged;
        public event Action<EnemyAttackRequest> AttackRequested;

        private void Awake()
        {
            ResolveComponents();
        }

        private void OnEnable()
        {
            ResolveComponents();
            SubscribeToDeath();
        }

        private void Start()
        {
            TryFindPlayerTarget();
        }

        private void OnDisable()
        {
            if (health != null && subscribedToDeath)
            {
                health.Died -= OnDied;
                subscribedToDeath = false;
            }

            StopMoving();
        }

        private void FixedUpdate()
        {
            if (definition == null || health == null || !health.IsAlive)
            {
                StopMoving();
                return;
            }

            if (Time.timeScale <= 0f)
            {
                StopMoving();
                return;
            }

            // 상태이상: 밀려나는 동안은 그 속도로만 움직이고, 기절 중에는 멈춘다. 둘 다 추적·공격 요청을 하지 않는다.
            if (statusEffects != null)
            {
                if (statusEffects.IsKnockedBack)
                {
                    body.linearVelocity = statusEffects.KnockbackVelocity;
                    return;
                }

                if (statusEffects.IsStunned)
                {
                    StopMoving();
                    return;
                }
            }

            if (target == null)
            {
                TryFindPlayerTarget();
                SetState(EnemyAiState.Idle);
                StopMoving();
                return;
            }

            var offset = (Vector2)(target.position - transform.position);
            var distanceSquared = offset.sqrMagnitude;
            if (!definition.AlwaysChase
                && distanceSquared > definition.DetectionRange * definition.DetectionRange)
            {
                SetState(EnemyAiState.Idle);
                StopMoving();
                return;
            }

            if (distanceSquared > definition.AttackRange * definition.AttackRange)
            {
                SetState(EnemyAiState.Chasing);
                var slow = statusEffects != null ? statusEffects.SlowMultiplier : 1f;
                body.linearVelocity = offset.normalized * (definition.MoveSpeed * slow);
                return;
            }

            SetState(EnemyAiState.Attacking);
            StopMoving();
            if (Time.time < nextAttackAt)
            {
                return;
            }

            nextAttackAt = Time.time + definition.AttackInterval;
            AttackRequested?.Invoke(new EnemyAttackRequest(this, target, Time.time));
        }

        public bool Configure(EnemyDefinition value, Transform valueTarget = null)
        {
            if (value == null || !value.IsValid)
            {
                return false;
            }

            ResolveComponents();
            SubscribeToDeath();
            definition = value;
            if (valueTarget != null)
            {
                target = valueTarget;
            }

            nextAttackAt = 0f;
            return true;
        }

        public void SetTarget(Transform value) => target = value;

        public void MarkDead()
        {
            StopMoving();
            SetState(EnemyAiState.Dead);
            enabled = false;
        }

        private void OnDied(EnemyDeathInfo _) => MarkDead();

        private void SetState(EnemyAiState next)
        {
            if (State == next)
            {
                return;
            }

            State = next;
            StateChanged?.Invoke(next);
        }

        private void StopMoving()
        {
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
            }
        }

        private void ResolveComponents()
        {
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (health == null) health = GetComponent<EnemyHealth>();
            if (statusEffects == null) statusEffects = GetComponent<EnemyStatusEffects>();
            if (body != null)
            {
                body.gravityScale = 0f;
                body.freezeRotation = true;
            }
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

        private void TryFindPlayerTarget()
        {
            if (target != null || !findPlayerByTag)
            {
                return;
            }

            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                target = player.transform;
            }
        }
    }
}
