using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 영혼 감찰관 패턴 — 순간이동(#356, 제안, 팀 합의 대기). 보스가 사라졌다가(무적·충돌체·스프라이트 끔) 플레이어 근처에 정한 도착 위치에
    /// 예고(원)가 뜨고, 그 자리에 다시 나타난 뒤 예고가 끝나면 원형으로 한 번 타격한다.
    /// 도착 위치는 플레이어 둘레(minDistance~maxDistance)에서 몸체가 맵 안에 완전히 들어가고 blockingLayers(장애물)와 겹치지 않는 곳만 쓴다.
    /// 그런 곳을 못 찾으면 제자리에 나타난다(맵 밖·장애물 안에는 놓지 않는다). 장애물 레이어에 충돌체가 없는 현재 맵(GAME_SPEC §68)에서는 맵 경계만 보장한다.
    /// 무적(EnemyHealth.IsInvulnerable)·충돌체·스프라이트는 이 모듈이 바꾼 것만 기록해 두었다가 다시 나타날 때·종료·Cancel(보스 사망·새 런·게임 오버·비활성)에서
    /// 반드시 원복한다(중간에 끊겨도 영구 무적이 되지 않는다). 이미 죽은 보스의 충돌체·스프라이트는 다시 켜지 않는다(사망 연출이 맡는다).
    /// 예고(숨은 동안·나타난 뒤)와 타격이 모두 실행 구간 안에서 일어난다(컨트롤러가 예고 단계에서 Tick을 부르지 않으므로 스케줄러 예고 시간은 0, #354와 같은 이유).
    /// 단계 계산은 BossTeleportSequence, 위치 계산은 BossTeleportMath(순수 C#)가 맡는다. 수치는 모두 임시값(TBD)이다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BossPatternController))]
    public sealed class BossTeleportPattern : MonoBehaviour, IBossPatternModule
    {
        private const float ActiveGuardSeconds = 0.5f;

        [Header("순간이동 (임시값, TBD, #356)")]
        [SerializeField, Min(0f), Tooltip("사라지는 시간(초). 이 동안 이미 무적이다.")] private float vanishSeconds = 0.4f;
        [SerializeField, Min(0f), Tooltip("보이지 않는 시간(초). 이 동안 도착 위치에 예고가 뜬다.")] private float hiddenSeconds = 0.6f;
        [SerializeField, Min(0.01f), Tooltip("도착해 다시 나타난 뒤 타격까지의 예고 시간(초)")] private float warnSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("타격 뒤 마무리 시간(초)")] private float recoverSeconds = 0.3f;
        [SerializeField, Min(0f), Tooltip("플레이어에서 도착 위치까지 최소 거리(유닛)")] private float minDistance = 2.5f;
        [SerializeField, Min(0f), Tooltip("플레이어에서 도착 위치까지 최대 거리(유닛)")] private float maxDistance = 5f;
        [SerializeField, Min(0.1f), Tooltip("타격 반지름(유닛). 예고 원 = 판정 원")] private float strikeRadius = 3f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 타격 피해 배율(패턴당 최대 1회)")] private float damageMultiplier = 1f;
        [SerializeField, Tooltip("도착 위치가 겹치면 안 되는 레이어(장애물). 0이면 검사하지 않는다.")] private LayerMask blockingLayers;
        [SerializeField, Tooltip("예고 프리팹(Telegraph_Area). 비우면 예고 없이 실행한다.")] private GameObject telegraphPrefab;
        [SerializeField, Tooltip("0이 아니면 이 값으로 도착 위치를 고정한다(테스트·재현용). 0이면 매번 무작위.")] private int placementSeed;

        private readonly List<Collider2D> hiddenColliders = new List<Collider2D>(4);
        private readonly List<SpriteRenderer> hiddenRenderers = new List<SpriteRenderer>(4);

        private BossPatternController host;
        private EnemyLifecycle2D lifecycle;
        private BossTeleportSequence sequence;
        private MapBounds mapBounds;
        private bool mapBoundsSearched;
        private GameObject telegraph;
        private Vector2 extents = new Vector2(0.5f, 0.5f);
        private Vector2 destination;
        private bool invulnerableApplied;
        private bool previousInvulnerable;

        public BossPatternKind Kind => BossPatternKind.Teleport;

        public BossPatternTiming Timing => new BossPatternTiming(Kind, 0f, NewSequence().TotalSeconds + ActiveGuardSeconds);

        /// <summary>지금 단계(테스트·표시용).</summary>
        public BossTeleportStep Step => sequence != null ? sequence.Step : BossTeleportStep.Idle;

        /// <summary>충돌체·스프라이트를 숨긴 상태인지(테스트·표시용).</summary>
        public bool IsHidden => hiddenColliders.Count > 0 || hiddenRenderers.Count > 0;

        /// <summary>이 모듈이 무적을 켜 둔 상태인지(테스트·표시용).</summary>
        public bool IsInvulnerableByPattern => invulnerableApplied;

        /// <summary>이번 패턴의 도착 위치(테스트용).</summary>
        public Vector2 Destination => destination;

        /// <summary>도착 위치를 찾았는지(못 찾으면 제자리에 나타난다, 테스트용).</summary>
        public bool FoundDestination { get; private set; }

        public int Strikes { get; private set; }

        /// <summary>타격 때 플레이어가 원 안에 있어 피해를 시도한 횟수(영혼·무적으로 무시돼도 센다).</summary>
        public int StrikeHits { get; private set; }

        public bool HasTelegraph => telegraph != null;

        private BossTeleportSequence NewSequence() => new BossTeleportSequence(vanishSeconds, hiddenSeconds, warnSeconds, recoverSeconds);

        public void Bind(BossPatternController owner)
        {
            host = owner;
            lifecycle = GetComponent<EnemyLifecycle2D>();
            if (sequence != null)
            {
                sequence.StepStarted -= OnStepStarted;
                sequence.Struck -= OnStruck;
                sequence.Completed -= OnCompleted;
            }

            sequence = NewSequence();
            sequence.StepStarted += OnStepStarted;
            sequence.Struck += OnStruck;
            sequence.Completed += OnCompleted;
            ResetState();
        }

        public void BeginTelegraph()
        {
            // 예고 시간이 0이라 보통 오지 않는다.
        }

        public void BeginActive()
        {
            ResetState();
            Strikes = 0;
            StrikeHits = 0;
            FoundDestination = false;
            host.Body.linearVelocity = Vector2.zero;
            sequence.Begin();
        }

        public void Tick(float deltaTime) => sequence.Tick(deltaTime);

        public void FixedTick()
        {
            // 순간이동 중 보스는 제자리에 선다(추적이 꺼져 있어 속도는 0이다).
        }

        public void Finished() => ResetState();

        public void Cancel() => ResetState();

        private void ResetState()
        {
            if (sequence != null)
            {
                sequence.Cancel();
            }

            RemoveTelegraph();
            Restore();
        }

        // ── 단계 ───────────────────────────────────────────────

        private Transform Target => lifecycle != null && lifecycle.Brain != null ? lifecycle.Brain.Target : null;

        private void OnStepStarted(BossTeleportStep step)
        {
            switch (step)
            {
                case BossTeleportStep.Vanish:
                    MeasureExtents();
                    SetInvulnerable(true);
                    BossAttackVfx.TeleportOutAt(host.transform.position, host.gameObject); // 출발 좌표
                    break;
                case BossTeleportStep.Hidden:
                    Hide();
                    PickDestination();
                    ShowTelegraph();
                    break;
                case BossTeleportStep.Warn:
                    MoveToDestination();
                    Restore();
                    BossAttackVfx.TeleportInAt(destination, host.gameObject); // 도착 좌표
                    break;
            }
        }

        private void OnStruck()
        {
            Strikes++;
            RemoveTelegraph();
            BossAttackVfx.TeleportStrikeAt(host.transform.position, host.gameObject, strikeRadius);
            var target = Target;
            var player = target != null ? target.GetComponentInParent<PlayerStateController>(true) : null;
            if (player == null)
            {
                return;
            }

            var offset = (Vector2)player.transform.position - (Vector2)host.transform.position;
            if (offset.sqrMagnitude <= strikeRadius * strikeRadius)
            {
                StrikeHits++;
                GameObject attacker = host.gameObject;
                if (player.TakeDamage(host.ScaledDamage(damageMultiplier), attacker))
                {
                    SoulEnemySfx.PatternHit(BossPatternKind.Teleport);
                }
            }
        }

        private void OnCompleted()
        {
            Restore();
            host.EndPattern();
        }

        // ── 위치 ───────────────────────────────────────────────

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
        }

        private void PickDestination()
        {
            destination = host.transform.position;
            FoundDestination = false;
            var target = Target;
            if (target == null)
            {
                return;
            }

            ResolveMapBounds();
            var random = placementSeed != 0 ? new System.Random(placementSeed) : new System.Random(Random.Range(int.MinValue, int.MaxValue));
            float radius = Mathf.Max(extents.x, extents.y);
            if (BossTeleportMath.TryPickDestination(mapBounds != null, mapBounds != null ? mapBounds.PlayableArea : default,
                    target.position, minDistance, maxDistance, extents, point => IsBlocked(point, radius), random, out var picked))
            {
                destination = picked;
                FoundDestination = true;
            }
        }

        private bool IsBlocked(Vector2 point, float radius)
        {
            return blockingLayers.value != 0 && Physics2D.OverlapCircle(point, radius, blockingLayers) != null;
        }

        private void MoveToDestination()
        {
            host.transform.position = destination;
            host.Body.position = destination;
            host.Body.linearVelocity = Vector2.zero;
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

        // ── 숨김·무적 (이 모듈이 바꾼 것만 되돌린다) ─────────────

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

        private void Hide()
        {
            foreach (var collider in GetComponentsInChildren<Collider2D>(true))
            {
                if (collider.enabled)
                {
                    collider.enabled = false;
                    hiddenColliders.Add(collider);
                }
            }

            foreach (var renderer in GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.enabled)
                {
                    renderer.enabled = false;
                    hiddenRenderers.Add(renderer);
                }
            }
        }

        /// <summary>무적과 숨긴 충돌체·스프라이트를 되돌린다. 여러 번 불러도 안전하다. 죽은 보스의 충돌체·스프라이트는 켜지 않는다.</summary>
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

            for (int i = 0; i < hiddenRenderers.Count; i++)
            {
                if (alive && hiddenRenderers[i] != null)
                {
                    hiddenRenderers[i].enabled = true;
                }
            }

            hiddenColliders.Clear();
            hiddenRenderers.Clear();
        }

        // ── 예고 ───────────────────────────────────────────────

        private void ShowTelegraph()
        {
            RemoveTelegraph();
            var scale = BossTelegraphScale.Area(strikeRadius);
            if (scale != Vector2.zero)
            {
                telegraph = host.CreateExtraTelegraph(telegraphPrefab, destination, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
            }
        }

        private void RemoveTelegraph()
        {
            if (telegraph != null && host != null)
            {
                host.RemoveExtraTelegraph(telegraph);
            }

            telegraph = null;
        }
    }
}
