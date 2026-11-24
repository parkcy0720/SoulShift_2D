using SoulShift.Bosses;
using SoulShift.Combat;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 철쇄 집행관 패턴 — 사슬 당기기(#350, 제안, 팀 합의 대기). 예고선이 뜬 뒤 사슬을 던져, 맞은 육체 플레이어를 보스 쪽으로 끌어당긴다.
    /// 흐름: 예고(스케줄러 예고 단계, 방향은 예고 시작 때의 플레이어 위치로 고정) → 사슬 던지기 → 맞으면 피해 1회 + 끌어당김 → 사슬 회수 → 끝.
    /// 끌어당김은 공용 수신 지점(IPlayerPullReceiver, #362)이 처리한다: 이동·벽·장애물 충돌은 플레이어의 Rigidbody2D가 맡고, 기절·밀쳐내기·영혼 전환·재시작은 수신 쪽이 끝낸다.
    /// 영혼은 사슬을 통과해 피해도 끌림도 없다(Chain은 육체만 받는다). 빙의 연출 중 무적인 육체도 끌지 않는다(수신 쪽이 거절하면 맞지 않은 것으로 본다).
    /// 단계 계산은 BossChainPullSequence(순수 C#)가 맡고, 사슬 표현은 임시 BossChainVisual(LineRenderer)이다.
    /// 정지·사망·새 런·비활성에서는 컨트롤러가 Cancel을 불러 예고·사슬·끌어당김을 지운다. 수치는 모두 임시값(TBD)이다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 ChainPull을 넣으면 쓰인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossChainPullPattern : MonoBehaviour, IBossPatternModule
    {
        // 스케줄러 실행 시간은 프레임 오차로 회수가 잘리지 않게 여유를 둔다. 끝나는 시점은 Completed에서 host.EndPattern()으로 정한다.
        private const float ActiveGuardSeconds = 0.5f;

        [Header("사슬 당기기 (임시값, TBD, #350)")]
        [SerializeField, Min(0f), Tooltip("예고 시간(초). 스케줄러 예고 단계로 쓴다.")] private float telegraphSeconds = 1f;
        [SerializeField, Min(0.5f), Tooltip("사슬이 닿는 최대 거리(유닛).")] private float chainRange = 6f;
        [SerializeField, Min(0.05f), Tooltip("사슬 판정 반폭(유닛). 예고선 폭 = 반폭 × 2.")] private float chainHalfWidth = 0.35f;
        [SerializeField, Min(0.5f), Tooltip("사슬 끝이 날아가는 속도(유닛/초).")] private float throwSpeed = 18f;
        [SerializeField, Min(0.01f), Tooltip("사슬을 거두는 시간(초).")] private float retractSeconds = 0.25f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 피해 배율(맞은 순간 1회)")] private float damageMultiplier = 0.8f;
        [SerializeField, Min(0.5f), Tooltip("끌려오는 속도(유닛/초).")] private float pullSpeed = 10f;
        [SerializeField, Min(0f), Tooltip("끌려와서 멈추는, 보스 중심에서의 거리(유닛). 보스 몸 안으로 파고들지 않게 한다.")] private float pullStopDistance = 1.2f;
        [SerializeField, Min(0.1f), Tooltip("끌어당김 최대 시간(초). 벽·장애물에 걸려도 이 시간이 지나면 풀린다.")] private float pullMaxSeconds = 1.5f;
        [SerializeField, Min(0f), Tooltip("플레이어 판정 반지름(유닛). 사슬 반폭에 더해 맞음을 판정한다.")] private float playerRadius = 0.3f;
        [SerializeField, Tooltip("예고 프리팹. 비우면 컨트롤러의 돌진 예고 프리팹을 쓴다. 둘 다 비면 예고 없이 실행한다.")] private GameObject telegraphPrefab;
        [SerializeField, Tooltip("사슬 표현의 굵기(유닛).")] private float chainVisualWidth = 0.3f;

        [SerializeField, Min(0.1f), Tooltip("2026-11-22 사용자 승인 시험값: 사슬 최대 거리 배율. 기존 프리팹 수치에 곱하며 예고·판정·표현에 함께 적용한다.")] private float artRangeScale = 1.5f;
        private float EffectiveChainRange => chainRange * Mathf.Max(.1f, artRangeScale);

        [SerializeField, Min(0.1f), Tooltip("사용자 승인 시험값: 사슬 표시 굵기 배율. 판정 폭은 기존 값을 유지한다.")] private float artChainWidthScale = 2f;
        private BossPatternController host;
        private BossChainPullSequence sequence;
        private BossChainVisual visual;
        private Vector2 direction = Vector2.right;
        private bool aimed;
        private IPlayerPullReceiver pullingReceiver;
        private PlayerStateController pulledPlayer;

        public BossPatternKind Kind => BossPatternKind.ChainPull;

        public BossPatternTiming Timing =>
            new BossPatternTiming(Kind, telegraphSeconds, NewSequence().MaxSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossChainPullStep Step => sequence != null ? sequence.Step : BossChainPullStep.Idle;

        /// <summary>이번 패턴에서 사슬이 플레이어를 끌어당겼는지(테스트·표시용).</summary>
        public bool DidPull => sequence != null && sequence.DidHit;

        private BossChainPullSequence NewSequence() =>
            new BossChainPullSequence(EffectiveChainRange, throwSpeed, retractSeconds, pullMaxSeconds + 0.25f);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            if (sequence != null)
            {
                sequence.RetractStarted -= OnRetractStarted;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.RetractStarted += OnRetractStarted;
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

            host.ClearTelegraph();
            sequence.Begin();
            EnsureVisual();
            UpdateVisual(sequence.TipDistance);
        }

        public void Tick(float deltaTime)
        {
            switch (sequence.Step)
            {
                case BossChainPullStep.Throw:
                    sequence.Tick(deltaTime);
                    if (sequence.Step == BossChainPullStep.Throw)
                    {
                        TryHitPlayer();
                    }

                    UpdateVisual(sequence.Step == BossChainPullStep.Retract ? sequence.RetractTipDistance : sequence.TipDistance);
                    break;
                case BossChainPullStep.Pulling:
                    // 끌어당김이 끝났는지(도착·만료·기절·영혼 전환 등) 수신 쪽 상태로 확인한다.
                    if (pullingReceiver == null || !pullingReceiver.IsPulled)
                    {
                        sequence.PullEnded();
                    }
                    else
                    {
                        sequence.Tick(deltaTime);
                    }

                    UpdateVisualToPlayerOrTip();
                    break;
                case BossChainPullStep.Retract:
                    sequence.Tick(deltaTime);
                    UpdateVisual(sequence.RetractTipDistance);
                    break;
            }
        }

        public void FixedTick()
        {
            // 보스는 제자리에서 사슬만 던진다. 끌려온 플레이어가 보스 충돌체에 부딪혀도 밀려 미끄러지지 않게 속도를 계속 0으로 둔다.
            if (sequence.Step != BossChainPullStep.Idle && sequence.Step != BossChainPullStep.Done)
            {
                host.Body.linearVelocity = Vector2.zero;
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
            if (sequence != null)
            {
                sequence.Cancel();
            }

            ReleasePull();
            DisposeVisual();
            aimed = false;
        }

        private void Aim()
        {
            aimed = true;
            direction = host.DirectionToTarget();
            ShowTelegraph();
        }

        /// <summary>던지는 동안 사슬 선분이 육체 플레이어에 닿았는지 본다. 닿으면 끌어당김을 걸고 피해를 한 번 준다.</summary>
        private void TryHitPlayer()
        {
            var player = host.TargetPlayer;
            if (player == null || player.Form != PlayerForm.Body)
            {
                return;
            }

            var origin = (Vector2)host.transform.position;
            if (!BossChainPullMath.SegmentHits(origin, direction, sequence.TipDistance, chainHalfWidth, player.transform.position, playerRadius))
            {
                return;
            }

            var receiver = player.GetComponentInParent<IPlayerPullReceiver>(true) ?? player.GetComponentInChildren<IPlayerPullReceiver>(true);
            if (receiver == null)
            {
                return;
            }

            var target = BossChainPullMath.PullTarget(origin, player.transform.position, pullStopDistance);
            // 무적(빙의 연출 중) 등으로 수신 쪽이 거절하면 사슬이 맞지 않은 것으로 보고 계속 날아간다.
            if (!receiver.BeginPull(this, target, pullSpeed, pullMaxSeconds, PullKind.Chain))
            {
                return;
            }

            pullingReceiver = receiver;
            pulledPlayer = player;
            // 공격자는 호출 시점의 보스 오브젝트(방어·감소·반사 필터가 공격자를 안다, #381).
            var attacker = host.gameObject;
            if (player.TakeDamage(host.ScaledDamage(damageMultiplier), attacker))
            {
                SoulEnemySfx.PatternHit(BossPatternKind.ChainPull);
            }

            sequence.Hit();
        }

        private void ReleasePull()
        {
            if (pullingReceiver != null)
            {
                pullingReceiver.EndPull(this);
            }

            pullingReceiver = null;
            pulledPlayer = null;
        }

        private void OnRetractStarted()
        {
            // 놓쳤든 끌어당김이 끝났든 사슬을 거두는 시점에 남은 끌어당김을 끝낸다.
            ReleasePull();
        }

        private void OnCompleted()
        {
            host.EndPattern();
        }

        /// <summary>예고. 시작 시점에 정한 방향·사거리로 그린다. 판정 폭 = 예고 폭.</summary>
        private void ShowTelegraph()
        {
            var scale = BossTelegraphScale.Charge(chainHalfWidth * 2f, EffectiveChainRange);
            if (scale == Vector2.zero)
            {
                host.ClearTelegraph();
                return;
            }

            var prefab = telegraphPrefab != null ? telegraphPrefab : host.ChargeTelegraphPrefab;
            var position = (Vector2)host.transform.position + direction * (EffectiveChainRange * 0.5f);
            var rotation = Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(direction));
            host.CreateAttachedTelegraph(prefab, position, rotation, new Vector3(scale.x, scale.y, 1f));
        }

        private void EnsureVisual()
        {
            if (visual == null)
            {
                visual = BossChainVisual.Create(gameObject.scene, chainVisualWidth * Mathf.Max(.1f, artChainWidthScale));
            }

            visual.SetVisible(true);
        }

        private void UpdateVisual(float tipDistance)
        {
            if (visual == null)
            {
                return;
            }

            var origin = (Vector2)host.transform.position;
            visual.SetEndpoints(origin, origin + direction * tipDistance);
        }

        // 끌려오는 동안 사슬은 보스에서 플레이어까지 이어 보인다.
        private void UpdateVisualToPlayerOrTip()
        {
            if (visual == null)
            {
                return;
            }

            var origin = (Vector2)host.transform.position;
            var end = pulledPlayer != null ? (Vector2)pulledPlayer.transform.position : origin + direction * sequence.TipDistance;
            visual.SetEndpoints(origin, end);
        }

        private void DisposeVisual()
        {
            BossChainVisual.Dispose(visual);
            visual = null;
        }

        private void OnDisable()
        {
            // 컨트롤러가 먼저 꺼지면 Cancel이 오지 않을 수 있어 사슬과 끌어당김은 여기서도 지운다.
            ReleasePull();
            DisposeVisual();
        }
    }
}
