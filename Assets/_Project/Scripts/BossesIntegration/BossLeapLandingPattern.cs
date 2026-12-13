using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 철쇄 집행관 패턴 — 도약 착지(#554, AD-BS03). 준비(스케줄러 예고 단계) → 도약 시작 순간 플레이어 위치로 착지 지점을 확정하고 원형으로 표시
    /// → 공중(위치 보간, 보스 무적·충돌체 끔) → 착지(무적 해제 후 반경 안 육체에게 피해, 추가 상태이상 없음) → 회복 → 종료(host.EndPattern).
    /// 착지 지점은 도약 시작 때 한 번만 정하고 이후 플레이어가 움직여도 바뀌지 않는다(지면 고정 표시).
    /// 보정 규칙: 몸체가 PlayableArea(MapBounds) 안에 들어가게 당기고, 그 자리가 막는 소품(blockingLayers, 기본 Obstacle 레이어) 안이면
    /// 가장 가까운 비어 있는 지점으로 옮긴다(BossLeapLandingMath.TryResolveLanding). 못 찾으면 제자리에 착지한다.
    /// 무적(EnemyHealth.IsInvulnerable)·충돌체는 이 모듈이 바꾼 것만 기록해 두었다가 착지·종료·Cancel(사망·새 런·게임 오버·비활성)에서 반드시 원복한다.
    /// 일시정지·기절 중에는 컨트롤러가 Tick을 부르지 않아 시간이 멈춘다. 대사는 구현하지 않는다(미승인). 수치는 모두 임시값(TBD, AD-Q24)이다.
    /// 단계 계산은 BossLeapLandingSequence, 위치 계산은 BossLeapLandingMath(순수 C#)가 맡는다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossLeapLandingPattern : MonoBehaviour, IBossPatternModule
    {
        // 모듈이 끝나는 시점은 Completed에서 host.EndPattern()으로 정한다. 스케줄러 실행 시간은 프레임 오차로 회복이 잘리지 않게 여유를 둔다.
        private const float ActiveGuardSeconds = 0.5f;

        // 착지 뒤 물리가 소품에서 밀어내지 않도록 몸체 상자에 더하는 여유(유닛).
        private const float BlockPadding = 0.25f;

        [Header("도약 착지 (임시값, TBD, #554 AD-Q24)")]
        [SerializeField, Min(0f), Tooltip("준비 시간(초). 보스가 멈춰 웅크리는 구간(스케줄러 예고 단계).")] private float prepareSeconds = 0.4f;
        [SerializeField, Min(0.01f), Tooltip("공중 시간(초). 이 동안 보스는 무적이다.")] private float airSeconds = 0.8f;
        [SerializeField, Min(0.01f), Tooltip("착지 뒤 회복 시간(초)")] private float recoverySeconds = 0.5f;
        [SerializeField, Min(0.1f), Tooltip("착지 피해 반지름(유닛). 표시 원 = 판정 원")] private float landingRadius = 2f;
        [SerializeField, Min(0f), Tooltip("착지 피해(고정 20, 난이도 배율만 곱한다). 기절 등 상태이상은 없다.")] private float landingDamage = 20f;
        [SerializeField, Tooltip("착지 지점이 겹치면 안 되는 레이어(막는 소품). 0이면 Obstacle 레이어를 쓴다.")] private LayerMask blockingLayers;
        [SerializeField, Tooltip("착지 지점 표시 프리팹. 비우면 컨트롤러의 원형 예고 프리팹을 쓴다. 둘 다 비면 표시 없이 실행한다.")] private GameObject telegraphPrefab;

        private readonly List<Collider2D> hiddenColliders = new List<Collider2D>(4);

        private BossPatternController host;
        private EnemyLifecycle2D lifecycle;
        private BossLeapLandingSequence sequence;
        private MapBounds mapBounds;
        private bool mapBoundsSearched;
        private GameObject marker;
        private Vector2 extents = new Vector2(0.5f, 0.5f);
        private Vector2 colliderOffset;
        private Vector2 startPosition;
        private Vector2 landingPosition;
        private bool invulnerableApplied;
        private bool previousInvulnerable;

        public BossPatternKind Kind => BossPatternKind.LeapLanding;

        public BossPatternTiming Timing => new BossPatternTiming(Kind, prepareSeconds, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossLeapStep Step => sequence != null ? sequence.Step : BossLeapStep.Idle;

        /// <summary>이 모듈이 무적을 켜 둔 상태인지(테스트·표시용).</summary>
        public bool IsInvulnerableByPattern => invulnerableApplied;

        /// <summary>이번 도약의 확정된 착지 지점(보정 뒤, 테스트용).</summary>
        public Vector2 LandingPosition => landingPosition;

        /// <summary>도약 시작 때 플레이어가 서 있던 위치(보정 전, 테스트용).</summary>
        public Vector2 RequestedPosition { get; private set; }

        /// <summary>착지 지점이 막는 소품·맵 경계 때문에 옮겨졌는지(테스트용).</summary>
        public bool LandingCorrected { get; private set; }

        public bool HasMarker => marker != null;
        public int LeapCount { get; private set; }
        public int LandCount { get; private set; }

        /// <summary>마지막 착지가 플레이어에게 피해를 입혔는가(영혼·범위 밖·무적이면 false, 테스트·표시용).</summary>
        public bool LastLandingHit { get; private set; }

        public float LandingRadius => landingRadius;

        private BossLeapLandingSequence NewSequence() => new BossLeapLandingSequence(airSeconds, recoverySeconds);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            lifecycle = GetComponent<EnemyLifecycle2D>();
            if (sequence != null)
            {
                sequence.LeapStarted -= OnLeapStarted;
                sequence.Landed -= OnLanded;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.LeapStarted += OnLeapStarted;
            sequence.Landed += OnLanded;
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            // 준비: 보스는 제자리에 선다. 착지 지점은 아직 정하지 않는다(도약 시작 때 확정).
            host.Body.linearVelocity = Vector2.zero;
        }

        public void BeginActive()
        {
            ResetState();
            LeapCount = 0;
            LandCount = 0;
            LastLandingHit = false;
            host.Body.linearVelocity = Vector2.zero;
            sequence.Begin();
        }

        public void Tick(float deltaTime)
        {
            sequence.Tick(deltaTime);
            ApplyAirPosition();
        }

        public void FixedTick()
        {
            host.Body.linearVelocity = Vector2.zero;
            ApplyAirPosition();
        }

        public void Finished() => ResetState();

        public void Cancel() => ResetState();

        private void ResetState()
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            RemoveMarker();
            Restore();
        }

        // ── 단계 ───────────────────────────────────────────────

        private void OnLeapStarted()
        {
            LeapCount++;
            startPosition = host.transform.position;
            MeasureExtents();

            // 착지 지점은 지금(도약 시작) 플레이어 위치로 한 번만 정한다.
            var player = host.TargetPlayer;
            RequestedPosition = player != null ? (Vector2)player.transform.position : startPosition;
            ResolveMapBounds();
            bool found = BossLeapLandingMath.TryResolveLanding(RequestedPosition, mapBounds != null,
                mapBounds != null ? mapBounds.PlayableArea : default, extents, IsBlocked, out var resolved);
            landingPosition = found ? resolved : startPosition;
            LandingCorrected = (landingPosition - RequestedPosition).sqrMagnitude > 0.0001f;

            ShowMarker();
            SetInvulnerable(true);
            HideColliders(); // 공중에서는 소품·플레이어와 부딪히지 않는다.
        }

        private void OnLanded()
        {
            LandCount++;
            SetPosition(landingPosition);
            Restore(); // 착지하면 무적을 풀고 충돌체를 되살린 뒤 피해를 판정한다.
            RemoveMarker();
            host.NotifyPatternImpact(BossPatternKind.LeapLanding); // 착지 충격(흔들림·충격파음)은 빗나가도 한 번 낸다. 타격음은 아래에서 따로.

            LastLandingHit = false;
            var player = host.TargetPlayer;
            if (player == null || !BossLeapLandingMath.IsInside(landingPosition, landingRadius, player.transform.position))
            {
                return;
            }

            float damage = BossPatternMath.ScaledDamage(landingDamage, 1f, lifecycle != null ? lifecycle.DamageMultiplier : 1f);
            GameObject attacker = host.gameObject;
            LastLandingHit = player.TakeDamage(damage, attacker); // 추가 상태이상 없음
            if (LastLandingHit)
            {
                SoulEnemySfx.PatternHit(BossPatternKind.LeapLanding); // 타격음(#566 체계)
            }
        }

        private void OnCompleted()
        {
            Restore();
            host.EndPattern();
        }

        // ── 위치 ───────────────────────────────────────────────

        private void ApplyAirPosition()
        {
            if (sequence != null && sequence.Step == BossLeapStep.Air)
            {
                SetPosition(BossLeapLandingMath.AirPosition(startPosition, landingPosition, sequence.AirProgress));
            }
        }

        private void SetPosition(Vector2 position)
        {
            host.transform.position = position;
            host.Body.position = position;
            host.Body.linearVelocity = Vector2.zero;
        }

        private bool IsBlocked(Vector2 point)
        {
            int mask = blockingLayers.value != 0 ? blockingLayers.value : LayerMask.GetMask("Obstacle");
            return mask != 0 && Physics2D.OverlapBox(point + colliderOffset, (extents + Vector2.one * BlockPadding) * 2f, 0f, mask) != null;
        }

        private void MeasureExtents()
        {
            bool any = false;
            Bounds union = default;
            foreach (var collider in GetComponentsInChildren<Collider2D>(false))
            {
                if (!collider.enabled || collider.isTrigger)
                {
                    continue;
                }

                if (!any)
                {
                    union = collider.bounds;
                    any = true;
                }
                else
                {
                    union.Encapsulate(collider.bounds);
                }
            }

            extents = any ? new Vector2(union.extents.x, union.extents.y) : new Vector2(0.5f, 0.5f);
            colliderOffset = any ? (Vector2)union.center - (Vector2)transform.position : Vector2.zero;
        }

        private void ResolveMapBounds()
        {
            if (mapBounds != null || mapBoundsSearched)
            {
                return;
            }

            mapBoundsSearched = true;
            mapBounds = FindFirstObjectByType<MapBounds>();
        }

        // ── 무적·충돌체 (이 모듈이 바꾼 것만 되돌린다) ─────────────

        private void SetInvulnerable(bool on)
        {
            var health = lifecycle != null ? lifecycle.Health : null;
            if (health == null)
            {
                return;
            }

            if (on && !invulnerableApplied)
            {
                previousInvulnerable = health.IsInvulnerable;
                health.IsInvulnerable = true;
                invulnerableApplied = true;
            }
            else if (!on && invulnerableApplied)
            {
                health.IsInvulnerable = previousInvulnerable;
                invulnerableApplied = false;
            }
        }

        private void HideColliders()
        {
            foreach (var collider in GetComponentsInChildren<Collider2D>(true))
            {
                if (collider.enabled && !collider.isTrigger)
                {
                    collider.enabled = false;
                    hiddenColliders.Add(collider);
                }
            }
        }

        /// <summary>무적과 끈 충돌체를 되돌린다. 여러 번 불러도 안전하다. 죽은 보스의 충돌체는 켜지 않는다(사망 연출이 맡는다).</summary>
        private void Restore()
        {
            SetInvulnerable(false);
            var health = lifecycle != null ? lifecycle.Health : null;
            bool alive = health == null || health.IsAlive;
            for (int i = 0; i < hiddenColliders.Count; i++)
            {
                if (alive && hiddenColliders[i] != null)
                {
                    hiddenColliders[i].enabled = true;
                }
            }

            hiddenColliders.Clear();
        }

        // ── 착지 지점 표시 ─────────────────────────────────────

        private void ShowMarker()
        {
            RemoveMarker();
            var scale = BossTelegraphScale.Area(landingRadius);
            var prefab = telegraphPrefab != null ? telegraphPrefab : host.AreaTelegraphPrefab;
            if (scale != Vector2.zero)
            {
                marker = host.CreateExtraTelegraph(prefab, landingPosition, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
            }
        }

        private void RemoveMarker()
        {
            if (marker != null && host != null)
            {
                host.RemoveExtraTelegraph(marker);
            }

            marker = null;
        }
    }
}
