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
        private float detourAngle;
        private bool subscribedToDeath;

        public EnemyAiState State { get; private set; } = EnemyAiState.Idle;
        public Transform Target => target;

        /// <summary>
        /// 켜져 있는 동안 이동·추적·새 공격 요청을 하지 않는다(보스 공격 모션처럼 제자리에서 끝내야 하는 행동용).
        /// 끄는 책임은 켠 쪽에 있으며, 이 값은 사망 처리 자체를 막지 않는다.
        /// </summary>
        public bool ActionLocked { get; set; }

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

            if (ActionLocked)
            {
                StopMoving();
                return;
            }

            // 상태이상: 밀려나는 동안은 그 속도로만 움직이고, 기절 중에는 멈춘다. 둘 다 추적·공격 요청을 하지 않고
            // 멈춰 있던 만큼 남은 공격 쿨다운도 줄어들지 않게 뒤로 민다.
            if (statusEffects != null)
            {
                if (statusEffects.IsKnockedBack)
                {
                    HoldAttackCooldown();
                    body.linearVelocity = statusEffects.KnockbackVelocity;
                    return;
                }

                if (statusEffects.IsStunned)
                {
                    HoldAttackCooldown();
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
                // 추적 차단(제안, 팀 합의 대기): 대상 방향 이동만 0으로 한다. 방향 계산(직선·우회) 앞에서 처리하며,
                // 차단이 풀리면 다음 칸에서 바로 AlwaysChase 추적으로 돌아간다.
                if (statusEffects != null && statusEffects.IsChaseBlocked)
                {
                    SetState(EnemyAiState.Idle);
                    StopMoving();
                    return;
                }

                SetState(EnemyAiState.Chasing);
                var slow = statusEffects != null ? statusEffects.SlowMultiplier : 1f;
                var direction = EnemyChaseMath.Direction(offset, definition.ChaseStyle, detourAngle,
                    definition.ConvergeDistance, definition.AttackRange);
                body.linearVelocity = direction * (definition.MoveSpeed * slow);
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
            detourAngle = EnemyChaseMath.AngleFromSeed(GetInstanceID(), value.DetourAngleMin, value.DetourAngleMax);
            return true;
        }

        public void SetTarget(Transform value) => target = value;

        /// <summary>
        /// 기절·밀쳐내기로 멈춘 FixedUpdate 한 칸마다 남은 쿨다운이 있을 때만 그 칸만큼 다음 공격 시각을 뒤로 민다.
        /// 남은 쿨다운이 없으면(이미 만료) 밀지 않으므로 음수나 과도한 지연이 생기지 않고, 효과가 겹쳐 갱신돼도 한 칸에 한 번만 민다.
        /// 일시정지(timeScale 0)는 이 경로에 오기 전에 반환되고 Time.time도 멈춰 있어 따로 밀지 않는다.
        /// </summary>
        private void HoldAttackCooldown()
        {
            if (nextAttackAt > Time.time)
            {
                nextAttackAt += Time.fixedDeltaTime;
            }
        }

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
