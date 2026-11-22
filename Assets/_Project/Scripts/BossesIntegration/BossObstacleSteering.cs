using SoulShift.Bosses;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 큰 충돌체 보스가 막는 소품(숲 나무·쓰러진 통나무·이끼 기둥) 정면에서 멈추지 않게 한다(#582, 제안, 팀 합의 대기). 보스에만 붙는다(일반 적은 불변).
    /// ① 추적 중(브레인 켜짐·Chasing) 의도한 이동 대비 실제 이동이 blockedSeconds 이상 거의 없으면, 막힌 쪽의 접선 방향(목표에 가까운 쪽) 중 하나로 slideSeconds 동안 미끄러진다.
    /// ② 돌진(Charge·ChainCharge) 중 같은 방식으로 막힘을 감지하면 남은 시간을 기다리지 않고 EndPattern으로 끝낸다(종료 알림·쿨다운·다음 패턴은 컨트롤러 그대로).
    /// 실행 순서를 브레인·컨트롤러 뒤로 두어 그 물리 프레임에 정한 속도를 관찰하고, 필요할 때만 덮어쓴다. 길찾기는 하지 않는다.
    /// 일시정지·기절·넉백·사망·등장 연출·새 판·패턴 시작/종료·순간이동 같은 큰 위치 변화에서는 상태를 지우고 개입하지 않는다. 패턴이 위치를 정하는 구간(브레인 꺼짐)은 건너뛴다.
    /// BossPatternController가 Awake에서 없으면 기본값으로 붙인다(프리팹 수정 없음). 프리팹에 직접 붙이면 아래 값을 Inspector에서 바꿀 수 있다. 수치는 모두 임시값(TBD)이다.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class BossObstacleSteering : MonoBehaviour
    {
        [Header("추적 조향 (임시값, TBD, #582)")]
        [SerializeField, Tooltip("끄면 추적 조향을 하지 않는다.")] private bool steerWhileChasing = true;
        [SerializeField, Min(0.05f), Tooltip("의도한 방향 이동이 거의 없는 상태가 이만큼(초) 이어지면 막힌 것으로 본다. 정지 시간의 상한이 된다.")] private float blockedSeconds = BossBlockedSteering.DefaultBlockedSeconds;
        [SerializeField, Range(0f, 1f), Tooltip("의도 속도 대비 이 비율 미만으로만 나아가면 막힌 것으로 본다.")] private float progressRatio = BossBlockedSteering.DefaultProgressRatio;
        [SerializeField, Min(0.05f), Tooltip("막힌 뒤 옆으로 미끄러지는 시간(초). 이 동안은 방향을 바꾸지 않는다(떨림 방지).")] private float slideSeconds = BossBlockedSteering.DefaultSlideSeconds;
        [SerializeField, Min(0f), Tooltip("다시 막히면 같은 쪽을 우선하는 기억 시간(초).")] private float sideMemorySeconds = BossBlockedSteering.DefaultSideMemorySeconds;
        [SerializeField, Min(0.05f), Tooltip("접선 쪽이 비어 있는지 미리 확인하는 거리(월드 유닛).")] private float probeDistance = 0.4f;

        [Header("돌진 막힘 (임시값, TBD, #582)")]
        [SerializeField, Tooltip("끄면 돌진이 막혀도 타이머로만 끝난다.")] private bool endChargeWhenBlocked = true;
        [SerializeField, Min(0.05f), Tooltip("돌진 중 이만큼(초) 막혀 있으면 돌진을 끝낸다.")] private float chargeBlockedSeconds = 0.2f;

        private readonly RaycastHit2D[] probeHits = new RaycastHit2D[4];
        private Rigidbody2D body;
        private BossPatternController controller;
        private EnemyLifecycle2D lifecycle;
        private EnemyStatusEffects statusEffects;
        private BossEntrance entrance;
        private BossBlockedSteering chaseSteering;
        private BossBlockedSteering chargeDetector;
        private Vector2 lastPosition;
        private bool hasLastPosition;
        private bool chargeActive;
        private bool subscribed;

        /// <summary>지금 막혀서 옆으로 미끄러지는 중인가(시험·표시용).</summary>
        public bool IsSliding => chaseSteering != null && chaseSteering.IsSliding;

        /// <summary>막힘이 이어진 시간(초, 추적). 정지 시간 상한 시험용.</summary>
        public float BlockedTime => chaseSteering != null ? chaseSteering.BlockedTime : 0f;

        /// <summary>막힘으로 끝낸 돌진 수(시험·표시용).</summary>
        public int ChargesEndedByBlock { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            controller = GetComponent<BossPatternController>();
            lifecycle = GetComponent<EnemyLifecycle2D>();
            statusEffects = GetComponent<EnemyStatusEffects>();
            entrance = GetComponent<BossEntrance>();
            BuildLogic();
        }

        private void OnEnable()
        {
            if (chaseSteering == null) BuildLogic();
            ResetState();
            if (controller == null || subscribed) return;
            controller.PatternStarted += OnPatternStarted;
            controller.PatternActivated += OnPatternActivated;
            controller.PatternFinished += OnPatternFinished;
            subscribed = true;
        }

        private void OnDisable()
        {
            if (controller != null && subscribed)
            {
                controller.PatternStarted -= OnPatternStarted;
                controller.PatternActivated -= OnPatternActivated;
                controller.PatternFinished -= OnPatternFinished;
            }

            subscribed = false;
            ResetState();
        }

        private void BuildLogic()
        {
            chaseSteering = new BossBlockedSteering(blockedSeconds, progressRatio, slideSeconds, sideMemorySeconds);
            chargeDetector = new BossBlockedSteering(chargeBlockedSeconds, progressRatio);
        }

        private void ResetState()
        {
            chaseSteering?.Reset();
            chargeDetector?.Reset();
            chargeActive = false;
            hasLastPosition = false;
        }

        private void OnPatternStarted(BossPatternKind kind) => ResetState();

        private void OnPatternActivated(BossPatternKind kind)
        {
            ResetState();
            chargeActive = kind == BossPatternKind.Charge || kind == BossPatternKind.ChainCharge;
        }

        private void OnPatternFinished(BossPatternKind kind) => ResetState();

        private void FixedUpdate()
        {
            var dt = Time.fixedDeltaTime;
            if (!CanObserve())
            {
                // 개입하지 않는 구간. 돌진 중 잠깐(기절 등) 멈춘 경우를 위해 돌진 표시는 지우지 않는다.
                var keepCharge = chargeActive;
                ResetState();
                chargeActive = keepCharge && lifecycle != null && lifecycle.Brain != null && !lifecycle.Brain.enabled;
                return;
            }

            var position = body.position;
            var hadLast = hasLastPosition;
            var actualDelta = position - lastPosition;
            lastPosition = position;
            hasLastPosition = true;
            if (!hadLast)
            {
                return; // 첫 칸은 비교할 이전 위치가 없다.
            }

            var intended = body.linearVelocity;
            // 한 칸에 의도한 거리를 크게 넘게 움직였으면 순간이동·위치 재설정이므로 감지를 처음부터 다시 한다.
            if (actualDelta.magnitude > intended.magnitude * dt * 3f + 0.5f)
            {
                chaseSteering.Reset();
                chargeDetector.Reset();
                return;
            }

            var actual = actualDelta / dt;
            if (chargeActive)
            {
                TickCharge(dt, intended, actual);
            }
            else if (steerWhileChasing)
            {
                TickChase(dt, intended, actual);
            }
        }

        private void TickCharge(float dt, Vector2 intended, Vector2 actual)
        {
            if (!endChargeWhenBlocked || controller == null) return;
            if (!chargeDetector.TickDetect(dt, intended, actual)) return;

            chargeDetector.Reset();
            chargeActive = false;
            ChargesEndedByBlock++;
            controller.EndPattern();
        }

        private void TickChase(float dt, Vector2 intended, Vector2 actual)
        {
            var brain = lifecycle != null ? lifecycle.Brain : null;
            var target = brain != null ? brain.Target : null;
            var toTarget = target != null ? (Vector2)target.position - body.position : intended;
            var direction = intended.sqrMagnitude > 0.0001f ? intended.normalized : Vector2.right;
            var left = new Vector2(-direction.y, direction.x);
            var leftFree = IsFree(left);
            var rightFree = IsFree(-left);
            var forwardFree = !chaseSteering.IsSliding || IsFree(direction);
            if (chaseSteering.TickSteer(dt, intended, actual, toTarget, leftFree, rightFree, forwardFree, out var slide))
            {
                body.linearVelocity = slide;
            }
        }

        // 몸체가 direction으로 probeDistance만큼 움직일 때 막는 충돌체가 있는지(트리거 제외, 레이어 충돌 설정을 따른다).
        private bool IsFree(Vector2 direction)
        {
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = Physics2D.GetLayerCollisionMask(gameObject.layer) };
            return body.Cast(direction, filter, probeHits, probeDistance) == 0;
        }

        /// <summary>
        /// 개입해도 되는 상태인가. 돌진 감지는 브레인이 꺼진(패턴 중) 구간, 추적 조향은 브레인이 켜져 추적 중인 구간에서만 한다.
        /// 일시정지·사망·기절·넉백·행동 잠금·등장 연출 중에는 개입하지 않고 상태를 지운다(정지 중 시간 누적 금지).
        /// </summary>
        private bool CanObserve()
        {
            if (body == null || Time.timeScale <= 0f || PlayerPauseRule.IsGamePaused()) return false;
            if (lifecycle == null || lifecycle.Health == null || !lifecycle.Health.IsAlive) return false;
            if (statusEffects != null && statusEffects.IsActionBlocked) return false;
            if (entrance != null && entrance.IsPlaying) return false;
            var brain = lifecycle.Brain;
            if (chargeActive)
            {
                return brain == null || !brain.enabled;
            }

            return brain != null && brain.enabled && !brain.ActionLocked && brain.State == EnemyAiState.Chasing;
        }
    }
}
