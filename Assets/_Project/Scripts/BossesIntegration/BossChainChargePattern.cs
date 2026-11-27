using SoulShift.Bosses;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 사냥꾼 패턴 — 연속 돌진(#358, 제안, 팀 합의 대기). 돌진을 방향을 바꿔 2~3회 이어서 하고, 돌진마다 예고를 띄운다.
    /// 기존 돌진(BossPatternKind.Charge)은 건드리지 않고 별도 패턴으로 두며, 이동·경계 검사·접촉 피해는 컨트롤러의 공용 메서드를 쓴다.
    /// 흐름: 첫 예고(스케줄러 예고 단계) → 돌진 1 → 예고 → 돌진 2 → … → 끝. 방향은 예고가 시작될 때의 플레이어 위치로 고정한다.
    /// 돌진 한 번에 피해는 최대 1회(PlayerStateController.TakeDamage 경로). 단계 계산은 BossChainChargeSequence(순수 C#)가 맡는다.
    /// 정지·사망·새 런·비활성에서는 컨트롤러가 Cancel을 불러 예고·속도를 지운다. 수치는 모두 임시값(TBD)이다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 ChainCharge를 넣으면 쓰인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossChainChargePattern : MonoBehaviour, IBossPatternModule
    {
        // 모듈이 끝나는 시점은 Completed에서 host.EndPattern()으로 정한다. 스케줄러 실행 시간은 프레임 오차로 마지막 돌진이 잘리지 않게 여유를 둔다.
        private const float ActiveGuardSeconds = 0.5f;
        [SerializeField, Min(1f), Tooltip("사용자 승인 사거리 보정. 시간·폭 유지, 속도와 예고 길이에 함께 적용.")] private float artRangeScale = 1.25f;

        [Header("연속 돌진 (임시값, TBD, #358)")]
        [SerializeField, Range(2, 5), Tooltip("이어서 돌진하는 횟수. 이슈 기준 2~3회.")] private int chargeCount = 3;
        [SerializeField, Min(0f), Tooltip("첫 돌진 예고 시간(초). 스케줄러 예고 단계로 쓴다.")] private float firstTelegraphSeconds = 0.8f;
        [SerializeField, Min(0.05f), Tooltip("두 번째 돌진부터 돌진 사이에 다시 띄우는 예고 시간(초).")] private float retelegraphSeconds = 0.5f;
        [SerializeField, Min(0.05f), Tooltip("돌진 한 번의 최대 지속 시간(초). 속도 × 시간이 최대 거리다.")] private float dashSeconds = 0.6f;
        [SerializeField, Min(0.01f), Tooltip("EnemyDefinition.MoveSpeed에 곱하는 돌진 속도 배율")] private float speedMultiplier = 3f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 피해 배율(돌진 한 번에 최대 1회)")] private float damageMultiplier = 1f;
        [SerializeField, Tooltip("돌진 예고 프리팹. 비우면 컨트롤러의 돌진 예고 프리팹을 쓴다. 둘 다 비면 예고 없이 실행한다.")] private GameObject telegraphPrefab;

        private BossPatternController host;
        private BossChainChargeSequence sequence;
        private Vector2 direction = Vector2.right;
        private bool aimed;
        private bool dashHit;

        public BossPatternKind Kind => BossPatternKind.ChainCharge;

        public BossPatternTiming Timing =>
            new BossPatternTiming(Kind, firstTelegraphSeconds, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossChainStep Step => sequence != null ? sequence.Step : BossChainStep.Idle;

        /// <summary>이번 패턴에서 지금까지 시작한 돌진 수(테스트·표시용).</summary>
        public int DashesStarted { get; private set; }

        public int ChargeCount => chargeCount;

        private BossChainChargeSequence NewSequence() => new BossChainChargeSequence(chargeCount, retelegraphSeconds, dashSeconds);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            if (sequence != null)
            {
                sequence.TelegraphStarted -= OnTelegraphStarted;
                sequence.DashStarted -= OnDashStarted;
                sequence.DashEnded -= OnDashEnded;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.TelegraphStarted += OnTelegraphStarted;
            sequence.DashStarted += OnDashStarted;
            sequence.DashEnded += OnDashEnded;
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            Aim();
        }

        public void BeginActive()
        {
            // 예고 시간이 0이면 BeginTelegraph 없이 오므로 여기서 방향을 정한다.
            if (!aimed)
            {
                Aim();
            }

            DashesStarted = 0;
            sequence.Begin();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
        }

        public void FixedTick()
        {
            if (sequence.Step != BossChainStep.Dash)
            {
                return;
            }

            // 경계에 닿으면 그 자리에서 이번 돌진을 끝낸다(다음 돌진은 예고부터 이어진다).
            if (!host.StepCharge(direction, speedMultiplier * artRangeScale))
            {
                sequence.EndDash();
                return;
            }

            // 닿은 순간 이번 돌진의 피해는 끝난다(영혼·무적으로 피해가 무시돼도 다시 시도하지 않는다).
            if (!dashHit)
            {
                dashHit = host.TryDamagePlayerOnContact(damageMultiplier);
            }
        }

        public void Finished()
        {
            ResetState();
        }

        public void Cancel()
        {
            ResetState();
        }

        private void ResetState()
        {
            // 컨트롤러가 꺼질 때 이미 파괴된 모듈도 Cancel을 받는다. 파괴된 컴포넌트의 gameObject에는 접근하지 않는다.
            if (this != null) SoulShift.Player.BossHunterDashTrailFx.End(gameObject);
            if (sequence != null)
            {
                sequence.Cancel();
            }

            aimed = false;
            dashHit = false;
        }

        private void Aim()
        {
            aimed = true;
            direction = host.DirectionToTarget();
            ShowTelegraph();
            host.PlayHeld(FinalBossMotion.ChargeWindup, direction);
        }

        private void OnTelegraphStarted(int dashIndex)
        {
            Aim();
        }

        private void OnDashStarted(int dashIndex)
        {
            DashesStarted++;
            dashHit = false;
            host.ClearTelegraph();
            host.PlayHeld(FinalBossMotion.ChargeRun, direction);
            SoulShift.Player.BossHunterDashTrailFx.Begin(host.gameObject);
            if (host.MovementFx != null)
            {
                host.MovementFx.PlayDashLaunch(direction);
            }
        }

        private void OnDashEnded(int dashIndex)
        {
            host.Body.linearVelocity = Vector2.zero;
            SoulShift.Player.BossHunterDashTrailFx.End(host.gameObject);
            host.PlayTimed(FinalBossMotion.ChargeRecover, direction);
            if (host.MovementFx != null)
            {
                host.MovementFx.PlayDashBrake(direction);
            }
        }

        private void OnCompleted()
        {
            host.EndPattern();
        }

        /// <summary>돌진 예고. 시작 시점에 정한 경로(속도 × 지속 시간)로 그린다. 판정 폭 = 예고 폭(보스 충돌체 폭).</summary>
        private void ShowTelegraph()
        {
            float length = host.MoveSpeed * speedMultiplier * artRangeScale * dashSeconds;
            var scale = BossTelegraphScale.Charge(host.ChargeWidthFor(direction), length);
            if (scale == Vector2.zero)
            {
                host.ClearTelegraph();
                return;
            }

            var prefab = telegraphPrefab != null ? telegraphPrefab : host.ChargeTelegraphPrefab;
            var position = (Vector2)host.transform.position + direction * (length * 0.5f);
            var rotation = Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(direction));
            host.CreateAttachedTelegraph(prefab, position, rotation, new Vector3(scale.x, scale.y, 1f));
        }
    }
}
