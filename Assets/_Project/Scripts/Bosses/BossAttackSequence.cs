using System;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스의 기본 공격 한 번을 "요청 → 방향별 공격 모션 → 타격 프레임에 한 번 피해 신호 → 모션 끝"으로 진행한다(중간 보스 2종·최종 보스 일반 공격).
    /// 피해 자체는 주지 않고 HitReached만 알린다. 실제 피해는 Integration 쪽 어댑터가 받아 처리해 Player 어셈블리에 의존하지 않는다.
    /// 시간은 deltaTime으로 쌓으므로 일시정지(timeScale 0)에서는 타이머·애니메이션이 함께 멈춘다.
    /// 타격 전에 보스가 죽거나 컴포넌트가 꺼지면 피해 신호 없이 정리하고, 공격 중에는 EnemyBrain2D를 잠가 이동·새 요청을 막는다.
    /// 공격 쿨다운은 EnemyBrain2D의 기존 규칙(요청 시각 + AttackInterval)을 그대로 쓴다. 기절·밀쳐내기는 보스가 면역이라 따로 다루지 않지만, 얼림(#418)은 보스도 받으므로 얼어 있는 동안 타격 타이머를 멈춘다(풀리면 이어서 진행).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyBrain2D), typeof(EnemyHealth))]
    public sealed class BossAttackSequence : MonoBehaviour
    {
        public const string StatePrefix = "Attack_";

        [SerializeField, Min(1), Tooltip("공격 클립의 프레임 수(시트 8열).")]
        private int frameCount = 8;

        [SerializeField, Min(1f), Tooltip("공격 클립 재생 속도. 집행관 12, 감찰관 16(README).")]
        private float fps = 12f;

        [SerializeField, Min(0), Tooltip("피해를 주는 프레임 번호(0부터). README 기준 4.")]
        private int hitFrame = 4;

        private EnemyBrain2D brain;
        private EnemyHealth health;
        private EnemyAnimator2D visual;
        private EnemyStatusEffects status;
        private bool subscribed;
        private bool attacking;
        private bool hitSent;
        private float elapsed;
        private EnemyAttackRequest request;

        public bool IsAttacking => attacking;
        public float HitTime => BossAttackTiming.FrameStartTime(hitFrame, fps);
        public float Duration => BossAttackTiming.ClipDuration(frameCount, fps);
        public int HitFrame => hitFrame;
        public int FrameCount => frameCount;
        public float Fps => fps;

        /// <summary>공격 모션을 시작할 때 한 번 호출된다.</summary>
        public event Action<EnemyAttackRequest> AttackStarted;

        /// <summary>타격 프레임 시각에 공격 한 번당 정확히 한 번 호출된다. 취소되면 호출되지 않는다.</summary>
        public event Action<EnemyAttackRequest> HitReached;

        /// <summary>공격이 끝나거나(피해 후) 취소될 때 호출된다. 인자는 타격 신호를 보냈는지.</summary>
        public event Action<bool> AttackEnded;

        /// <summary>테스트·에디터 설정용. 프레임 수·FPS·타격 번호를 한꺼번에 정한다.</summary>
        public void Configure(int frames, float framesPerSecond, int contactFrame)
        {
            frameCount = Mathf.Max(1, frames);
            fps = Mathf.Max(1f, framesPerSecond);
            hitFrame = Mathf.Clamp(contactFrame, 0, frameCount - 1);
        }

        private void Awake()
        {
            Resolve();
        }

        private void OnEnable()
        {
            Resolve();
            if (!subscribed)
            {
                brain.AttackRequested += OnAttackRequested;
                health.Died += OnDied;
                subscribed = true;
            }
        }

        private void OnDisable()
        {
            if (subscribed)
            {
                brain.AttackRequested -= OnAttackRequested;
                health.Died -= OnDied;
                subscribed = false;
            }

            Cancel();
        }

        private void Update()
        {
            if (!attacking)
            {
                return;
            }

            if (!health.IsAlive)
            {
                Cancel();
                return;
            }

            if (status == null) status = GetComponent<EnemyStatusEffects>();
            if (status != null && status.IsFrozen)
            {
                return;
            }

            elapsed += Time.deltaTime;
            if (!hitSent && BossAttackTiming.IsHitDue(elapsed, HitTime))
            {
                if (BossAttackTiming.CanDealHit(health.IsAlive, isActiveAndEnabled, Time.timeScale))
                {
                    hitSent = true;
                    HitReached?.Invoke(request);
                }
            }

            if (elapsed >= Duration)
            {
                Finish();
            }
        }

        private void OnAttackRequested(EnemyAttackRequest value)
        {
            if (value.Attacker != brain || attacking || !health.IsAlive)
            {
                return;
            }

            request = value;
            attacking = true;
            hitSent = false;
            elapsed = 0f;
            brain.ActionLocked = true;

            // 공격 방향은 시작 때 대상 쪽으로 고정한다. 모션 클립이 없으면(방향 상태 없음) 타이밍만 진행한다.
            var direction = 0;
            if (value.Target != null)
            {
                var toTarget = (Vector2)(value.Target.position - transform.position);
                direction = toTarget.sqrMagnitude > 0.0001f ? EnemyAnimator2D.DirectionFromVector(toTarget) : visual != null ? visual.DirectionIndex : 0;
            }
            else if (visual != null)
            {
                direction = visual.DirectionIndex;
            }

            if (visual != null)
            {
                visual.PlayOneShot(StatePrefix, direction, Duration);
            }

            AttackStarted?.Invoke(value);
        }

        private void OnDied(EnemyDeathInfo _) => Cancel();

        private void Finish()
        {
            // 애니메이터의 일회성 상태 종료 시각은 FixedUpdate 시각을 기준으로 잡혀 이 타이머와 한 칸 어긋날 수 있어,
            // 모션이 끝나는 순간은 이쪽에서 직접 알린다.
            if (visual != null)
            {
                visual.CancelOneShot();
            }

            var sent = hitSent;
            ClearAttackState();
            AttackEnded?.Invoke(sent);
        }

        /// <summary>진행 중인 공격을 피해 없이 끝낸다. 모션도 즉시 이동·대기로 돌린다(사망 중이면 사망 상태가 이어받는다).</summary>
        public void Cancel()
        {
            if (!attacking)
            {
                return;
            }

            var sent = hitSent;
            if (visual != null)
            {
                visual.CancelOneShot();
            }

            ClearAttackState();
            AttackEnded?.Invoke(sent);
        }

        private void ClearAttackState()
        {
            attacking = false;
            hitSent = false;
            elapsed = 0f;
            if (brain != null)
            {
                brain.ActionLocked = false;
            }
        }

        private void Resolve()
        {
            if (brain == null) brain = GetComponent<EnemyBrain2D>();
            if (health == null) health = GetComponent<EnemyHealth>();
            if (visual == null) visual = GetComponentInChildren<EnemyAnimator2D>(true);
        }
    }
}
