using SoulShift.Bosses;
using SoulShift.Combat;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 사냥꾼 패턴 — 영혼 흡수(#359, 제안, 팀 합의 대기). 보스 중심의 원형 구역 안에 있는 플레이어를 보스 쪽으로 끌어당기고,
    /// 육체는 일정 간격으로 지속 피해를 입는다. 영혼은 끌리기만 하고 피해는 없다(FR-P10의 유일한 예외).
    /// 끌림은 공용 끌어당김 수신(IPlayerPullReceiver, #362/#387)에 PullKind.SoulAbsorb로 요청한다. 수신 쪽 로직은 건드리지 않는다.
    /// 흐름: 예고(스케줄러 예고 단계, 보스 위치의 구역 원) → 흡수(구역 표시 유지, 끌림 + 피해 틱) → 마무리 → 끝.
    /// 단계·틱 계산은 BossSoulAbsorbSequence, 구역 판정은 BossSoulAbsorbZone(순수 C#)이 맡는다.
    /// 정지·사망·새 런·게임 오버·비활성에서는 컨트롤러가 Cancel을 불러 끌림·구역 표시·상태를 지운다. 수치는 모두 임시값(TBD)이다.
    /// 보스 프리팹에서 BossPatternController와 같은 GameObject에 붙이고 patternOrder에 SoulAbsorb를 넣으면 쓰인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossSoulAbsorbPattern : MonoBehaviour, IBossPatternModule
    {
        // 스케줄러 실행 시간은 프레임 오차로 마무리가 잘리지 않게 여유를 둔다(끝나는 시점은 Completed에서 host.EndPattern()으로 정한다).
        private const float ActiveGuardSeconds = 0.5f;

        // 끌림은 짧은 시간으로 매 물리 프레임 갱신한다(같은 source는 값만 바뀐다). 갱신이 끊기면(정지·구역 이탈) 곧 풀린다.
        private const float PullRefreshSeconds = 0.25f;

        [Header("영혼 흡수 (임시값, TBD, #359)")]
        [SerializeField, Min(0.5f), Tooltip("흡수 구역 반지름(유닛). 보스 위치가 중심이다.")] private float zoneRadius = 6f;
        [SerializeField, Min(0f), Tooltip("예고 시간(초). 스케줄러 예고 단계로 쓴다.")] private float telegraphSeconds = 1f;
        [SerializeField, Min(0.05f), Tooltip("흡수 지속 시간(초). 이 동안 구역이 유지된다.")] private float absorbSeconds = 3f;
        [SerializeField, Min(0f), Tooltip("흡수가 끝난 뒤 마무리 시간(초). 패턴 사이 숨 고르기.")] private float recoverSeconds = 0.4f;
        [SerializeField, Min(0.1f), Tooltip("끌림 속도(유닛/초). 육체·영혼 공통.")] private float pullSpeed = 2.5f;
        [SerializeField, Min(0f), Tooltip("보스에서 이 거리 이내면 더 끌지 않는다(유닛). 몸체에 붙어 떨리는 것을 막는다.")] private float stopDistance = 1.2f;
        [SerializeField, Min(0.05f), Tooltip("지속 피해 틱 간격(초). 첫 틱은 흡수 시작 후 한 간격 뒤.")] private float tickIntervalSeconds = 0.5f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 틱 한 번의 피해 배율. 육체만 받는다.")] private float tickDamageMultiplier = 0.25f;
        [SerializeField, Tooltip("구역 예고 프리팹(Telegraph_Area 규격). 비우면 예고·구역 표시 없이 실행한다.")] private GameObject zoneTelegraphPrefab;

        private BossPatternController host;
        private BossSoulAbsorbSequence sequence;
        private PlayerStateController playerState;
        private GameObject zoneMarker;
        private GameObject zoneVfx;
        private bool pulling;

        public BossPatternKind Kind => BossPatternKind.SoulAbsorb;

        public BossPatternTiming Timing =>
            new BossPatternTiming(Kind, telegraphSeconds, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossAbsorbStep Step => sequence != null ? sequence.Step : BossAbsorbStep.Idle;

        /// <summary>이번 패턴에서 지금까지 일어난 피해 틱 수(영혼이라 피해가 없었어도 센다).</summary>
        public int TicksFired => sequence != null ? sequence.TicksFired : 0;

        /// <summary>가장 최근 패턴에서 실제로 피해를 시도한 횟수(구역 안 육체에게만). 다음 실행 시작 때 0으로 돌아간다.</summary>
        public int DamageAttempts { get; private set; }

        /// <summary>지금 플레이어를 끌어당기는 요청을 걸어 두었는가(테스트·표시용).</summary>
        public bool IsPulling => pulling;

        public float ZoneRadius => zoneRadius;

        private BossSoulAbsorbSequence NewSequence() => new BossSoulAbsorbSequence(absorbSeconds, tickIntervalSeconds, recoverSeconds);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            if (sequence != null)
            {
                sequence.DamageTick -= OnDamageTick;
                sequence.AbsorbEnded -= OnAbsorbEnded;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.DamageTick += OnDamageTick;
            sequence.AbsorbEnded += OnAbsorbEnded;
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            ShowZoneTelegraph();
            host.PlayHeld(FinalBossMotion.ShockwaveWindup, host.DirectionToTarget());
        }

        public void BeginActive()
        {
            // 컨트롤러가 실행 시작 때 예고를 모두 지운 뒤라, 흡수 중에는 구역 표시를 새로 띄워 범위를 보여 준다(끝나면 컨트롤러가 지운다).
            ShowZoneMarker();
            DamageAttempts = 0;
            host.PlayTimed(FinalBossMotion.ShockwaveStrike, host.DirectionToTarget());
            sequence.Begin();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
        }

        public void FixedTick()
        {
            if (sequence.Step != BossAbsorbStep.Absorb)
            {
                return;
            }

            PullPlayerIfInZone();
        }

        public void Finished()
        {
            ResetState();
        }

        public void Cancel()
        {
            ResetState();
        }

        private void OnDisable()
        {
            // 컨트롤러가 먼저 꺼져도 끌림 요청이 남지 않게 한다.
            ReleasePull();
            RemoveZoneMarker();
        }

        private void ResetState()
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            ReleasePull();
            RemoveZoneMarker();
        }

        // ── 구역·끌림 ────────────────────────────────────────────

        private bool TryResolvePlayer()
        {
            if (playerState == null)
            {
                playerState = FindFirstObjectByType<PlayerStateController>();
            }

            return playerState != null;
        }

        private Vector2 BossCenter => host.Body != null ? host.Body.position : (Vector2)host.transform.position;

        /// <summary>구역 안 + 보스 몸체 밖이면 보스 쪽으로 끌어당긴다. 구역 밖이거나 몸체 앞이면 끌림 요청을 푼다.</summary>
        private void PullPlayerIfInZone()
        {
            if (!TryResolvePlayer())
            {
                return;
            }

            var center = BossCenter;
            var point = (Vector2)playerState.transform.position;
            if (!BossSoulAbsorbZone.ShouldPull(center, point, zoneRadius, stopDistance))
            {
                ReleasePull();
                return;
            }

            var receiver = playerState.GetComponentInParent<IPlayerPullReceiver>();
            if (receiver == null)
            {
                return;
            }

            var target = BossSoulAbsorbZone.PullTarget(center, point, stopDistance);
            // 육체·영혼 모두 SoulAbsorb를 받는다. 받을 수 없는 순간(빙의 연출 중 육체 등)은 false이며 다음 물리 프레임에 다시 시도한다.
            pulling = receiver.BeginPull(this, target, pullSpeed, PullRefreshSeconds, PullKind.SoulAbsorb);
        }

        private void ReleasePull()
        {
            if (!pulling)
            {
                return;
            }

            pulling = false;
            if (playerState == null)
            {
                return;
            }

            var receiver = playerState.GetComponentInParent<IPlayerPullReceiver>();
            if (receiver != null)
            {
                receiver.EndPull(this);
            }
        }

        // ── 피해 틱 ──────────────────────────────────────────────

        private void OnDamageTick(int tickNumber)
        {
            if (!TryResolvePlayer())
            {
                return;
            }

            // 구역 안의 육체만 피해를 받는다. 영혼은 끌리기만 한다(FR-P10 예외). TakeDamage도 영혼·무적을 걸러 주지만 호출 자체를 하지 않는다.
            var point = (Vector2)playerState.transform.position;
            if (!BossSoulAbsorbZone.Contains(BossCenter, point, zoneRadius) || playerState.Form != PlayerForm.Body)
            {
                return;
            }

            DealTickDamage(playerState, host.ScaledDamage(tickDamageMultiplier));
        }

        /// <summary>지속 피해를 주는 유일한 지점. 공격자(#381)는 보스이며 호출 시점에 지역 변수로 잡는다(콜백에서 gameObject를 읽지 않는다).</summary>
        private void DealTickDamage(PlayerStateController target, float damage)
        {
            DamageAttempts++;
            var attacker = gameObject;
            if (target.TakeDamage(damage, attacker))
            {
                SoulEnemySfx.PatternHit(BossPatternKind.SoulAbsorb); // 틱 피해: SoulEnemySfx가 간격을 제한한다
            }
        }

        private void OnAbsorbEnded()
        {
            ReleasePull();
            RemoveZoneMarker();
        }

        private void OnCompleted()
        {
            host.EndPattern();
        }

        // ── 예고·구역 표시 ───────────────────────────────────────

        /// <summary>예고 단계: 컨트롤러 슬롯 예고. 실행 시작 때 컨트롤러가 지운다.</summary>
        private void ShowZoneTelegraph()
        {
            var scale = BossTelegraphScale.Area(zoneRadius);
            if (zoneTelegraphPrefab == null || scale == Vector2.zero)
            {
                host.ClearTelegraph();
                return;
            }

            host.CreateAttachedTelegraph(zoneTelegraphPrefab, BossCenter, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
        }

        /// <summary>흡수 단계: 추가 예고 API로 구역 표시를 띄운다. 컨트롤러가 종료·사망·새 런·게임 오버·비활성에서도 지운다.</summary>
        private void ShowZoneMarker()
        {
            RemoveZoneMarker();
            zoneVfx = BossAttackVfx.StartAbsorbZone(host.gameObject, BossCenter, zoneRadius); // 구역 중심의 소용돌이(반복, 끝나면 Stop)
            var scale = BossTelegraphScale.Area(zoneRadius);
            if (zoneTelegraphPrefab == null || scale == Vector2.zero)
            {
                return;
            }

            zoneMarker = host.CreateExtraTelegraph(zoneTelegraphPrefab, BossCenter, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
        }

        private void RemoveZoneMarker()
        {
            BossAttackVfx.Stop(zoneVfx);
            zoneVfx = null;
            if (zoneMarker == null)
            {
                return;
            }

            if (host != null)
            {
                host.RemoveExtraTelegraph(zoneMarker);
            }

            zoneMarker = null;
        }
    }
}
