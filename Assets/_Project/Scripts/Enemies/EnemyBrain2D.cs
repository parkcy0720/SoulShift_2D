using System;
using System.Collections.Generic;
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

        /// <summary>외부 연출이 이 적의 이동과 행동 시간에 곱하는 배율.</summary>
        public float ActionTimeScale { get; set; } = 1f;
        /// <summary>Map effects multiply locomotion only, never attack cooldown or animation time (#549).</summary>
        public float MapMoveSpeedMultiplier { get; set; } = 1f;
        private float detourAngle;
        private bool subscribedToDeath;

        // 켜져 있는(살아 움직이는) 브레인 목록. 아군이 가장 가까운 비아군 적을 찾는 데만 쓴다. 사망(enabled=false)·비활성이면 빠진다.
        private static readonly List<EnemyBrain2D> ActiveBrains = new List<EnemyBrain2D>(32);
        private static readonly List<Vector2> CandidatePositions = new List<Vector2>(32);
        private static readonly List<EnemyBrain2D> CandidateBrains = new List<EnemyBrain2D>(32);
        private Transform allyTarget;
        private Transform aggroAllyTarget;

        public EnemyAiState State { get; private set; } = EnemyAiState.Idle;

        /// <summary>
        /// 아군 전환 중이면 가장 가까운 비아군 적(없으면 null). 아니면 플레이어 등 원래 대상이며, 비아군 적이 플레이어보다 가까운 아군을 대신 노리는 중이면 그 아군(#365, 제안, 팀 합의 대기). 보스는 항상 플레이어를 노린다.
        /// </summary>
        public Transform Target => IsAlly ? allyTarget : (aggroAllyTarget != null ? aggroAllyTarget : target);

        /// <summary>
        /// 꺼져 있으면 아군이 가까이 있어도 플레이어만 노린다(보스용, #365). 기본 켜짐. 보스 쪽 어댑터가 켜질 때 끈다.
        /// </summary>
        public bool TargetsAllies { get; set; } = true;

        /// <summary>아군으로 전환돼 있으면 true(제안, 팀 합의 대기). 원래 대상(target)은 건드리지 않아 풀리면 그대로 돌아간다.</summary>
        public bool IsAlly => statusEffects != null && statusEffects.IsAlly;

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
            if (!ActiveBrains.Contains(this)) ActiveBrains.Add(this);
        }

        private void Start()
        {
            TryFindPlayerTarget();
        }

        private void OnDisable()
        {
            ActiveBrains.Remove(this);
            allyTarget = null;
            aggroAllyTarget = null;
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
                    DelayAttackCooldown(Time.fixedDeltaTime);
                    body.linearVelocity = statusEffects.KnockbackVelocity;
                    return;
                }

                if (statusEffects.IsStunned || statusEffects.IsFrozen)
                {
                    DelayAttackCooldown(Time.fixedDeltaTime);
                    StopMoving();
                    return;
                }
            }

            DelayAttackCooldown(Time.fixedDeltaTime * (1f - ActionTimeScale));

            // 아군 전환(제안, 팀 합의 대기): 플레이어 대신 가장 가까운 비아군 적을 대상으로 삼는다. 없으면 대기한다.
            // 원래 target 필드는 바꾸지 않으므로 전환이 풀리면 바로 플레이어 추적으로 돌아간다.
            var current = target;
            if (statusEffects != null && statusEffects.IsAlly)
            {
                allyTarget = FindNearestNonAlly();
                if (allyTarget == null)
                {
                    SetState(EnemyAiState.Idle);
                    StopMoving();
                    return;
                }

                current = allyTarget;
            }
            else
            {
                allyTarget = null;
                // 비아군 적(보스 제외): 플레이어보다 가까운 아군이 있으면 그 아군을 노린다. 없으면 기존대로 플레이어.
                aggroAllyTarget = TargetsAllies && EnemyStatusEffects.AllyCount > 0 ? FindAggroAlly(target) : null;
                if (aggroAllyTarget != null) current = aggroAllyTarget;
            }

            if (current == null)
            {
                TryFindPlayerTarget();
                SetState(EnemyAiState.Idle);
                StopMoving();
                return;
            }

            var offset = (Vector2)(current.position - transform.position);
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
                body.linearVelocity = direction * (definition.MoveSpeed * slow * ActionTimeScale * MapMoveSpeedMultiplier);
                return;
            }

            SetState(EnemyAiState.Attacking);
            StopMoving();
            if (Time.time < nextAttackAt)
            {
                return;
            }

            nextAttackAt = Time.time + definition.AttackInterval;
            AttackRequested?.Invoke(new EnemyAttackRequest(this, current, Time.time));
        }

        /// <summary>살아 있는 아군 중 가장 가까운 것의 Transform. 플레이어(playerTarget)가 그보다 가깝거나 같으면 null.</summary>
        private Transform FindAggroAlly(Transform playerTarget)
        {
            CandidatePositions.Clear();
            CandidateBrains.Clear();
            for (var i = 0; i < ActiveBrains.Count; i++)
            {
                var other = ActiveBrains[i];
                if (other == null || other == this || other.State == EnemyAiState.Dead || !other.IsAlly) continue;
                if (other.health == null || !other.health.IsAlive) continue;

                CandidateBrains.Add(other);
                CandidatePositions.Add(other.transform.position);
            }

            var index = EnemyAllyRules.PickNearest(transform.position, CandidatePositions);
            if (index < 0) return null;

            var allyPosition = CandidatePositions[index];
            var preferAlly = EnemyAllyRules.PrefersAlly(transform.position, allyPosition,
                playerTarget != null, playerTarget != null ? (Vector2)playerTarget.position : Vector2.zero);
            return preferAlly ? CandidateBrains[index].transform : null;
        }

        /// <summary>자기 자신·아군·사망한 적을 뺀 가장 가까운 적의 Transform. 없으면 null.</summary>
        private Transform FindNearestNonAlly()
        {
            CandidatePositions.Clear();
            CandidateBrains.Clear();
            for (var i = 0; i < ActiveBrains.Count; i++)
            {
                var other = ActiveBrains[i];
                if (other == null || other == this || other.State == EnemyAiState.Dead || other.IsAlly) continue;
                if (other.health == null || !other.health.IsAlive) continue;

                CandidateBrains.Add(other);
                CandidatePositions.Add(other.transform.position);
            }

            var index = EnemyAllyRules.PickNearest(transform.position, CandidatePositions);
            return index < 0 ? null : CandidateBrains[index].transform;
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

        private void DelayAttackCooldown(float delay)
        {
            if (delay > 0f && nextAttackAt > Time.time - delay)
                nextAttackAt += delay;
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
