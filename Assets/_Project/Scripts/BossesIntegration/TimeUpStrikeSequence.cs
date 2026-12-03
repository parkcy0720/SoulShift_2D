using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary><see cref="TimeUpStrikeSequence.Begin"/>의 결과(#686).</summary>
    public enum TimeUpStrikeBeginResult
    {
        /// <summary>시작했다. 이후 Completed까지 진행한다.</summary>
        Started,
        /// <summary>살아 있는 최종 보스(영혼 사냥꾼)가 없다(중간 보스·보스 없음·등장 연출 중 포함). 아무것도 바꾸지 않는다.</summary>
        NoHunter,
        /// <summary>이미 진행 중이거나 끝난 연출이 아직 정리되지 않았다. 무시한다.</summary>
        AlreadyRunning,
        /// <summary>플레이어를 찾지 못했다.</summary>
        NoPlayer,
        /// <summary>GameFlow가 PLAY·PAUSE가 아니다(타이틀·게임 오버·클리어).</summary>
        NotInRun,
    }

    /// <summary>
    /// 시간 종료 연출(#686, 결정 문서 2026-12-03): 영혼 사냥꾼(최종 보스)이 플레이어 옆으로 워프해 일격으로 처치한다. 사냥꾼에만 동작한다.
    /// 시작 신호(5분 타이머)는 #684(D)가 <see cref="Begin"/>(또는 정적 <see cref="TryBegin"/>)을 불러 준다. 사망 후 처리·낙하 이펙트·사운드는 #685(A)가
    /// <see cref="Warped"/>·<see cref="Struck"/>·<see cref="Completed"/>를 구독해 맞춘다.
    /// 흐름: 보스 패턴·공격·예고를 끊고 무적으로 → 사라지며 도착 위치에 예고(warpTelegraphSeconds) → <see cref="Warped"/>(플레이어 옆에 나타남)
    /// → 일격 대기(strikeDelaySeconds) → <see cref="Struck"/>(PlayerStateController.ApplyLethalStrike로 방어를 모두 우회해 사망·게임 오버 요청)
    /// → 마무리(completeHoldSeconds, 실제 시간) → <see cref="Completed"/>.
    /// 연출 중에는 일반 스폰(웨이브는 스포너가 꺼지면 같이 멈춘다)·플레이어 붕괴·보스 환경 공격·영혼 제한 시간을 멈추고, 맵 변경은 보스가 패턴 중으로 보여 시작하지 않는다.
    /// 일시정지 중에는 시간이 흐르지 않는다. <see cref="Cancel"/>·새 런·타이틀·클리어·비활성에서 모든 정지·무적·숨김을 원복한다(이벤트 없음).
    /// 게임 오버로 끝나면 일격 뒤에는 Completed를 한 번 내고 정리한다. 단계 계산은 TimeUpStrikeTimeline(순수 C#), 위치 계산은 BossTeleportMath를 재사용한다.
    /// 수치는 모두 임시값(TBD)이다. 새 에셋은 쓰지 않는다(기존 순간이동 연출·원형 예고 재사용).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TimeUpStrikeSequence : MonoBehaviour
    {
        [Header("시간 종료 일격 (임시값, TBD, #686)")]
        [SerializeField, Min(0f), Tooltip("워프 예고 시간(초). 보스가 사라지고 도착 위치에 예고가 뜬다.")] private float warpTelegraphSeconds = 0.8f;
        [SerializeField, Min(0f), Tooltip("워프로 나타난 뒤 일격까지의 시간(초).")] private float strikeDelaySeconds = 0.4f;
        [SerializeField, Min(0f), Tooltip("일격 뒤 마무리 시간(초, 실제 시간). 끝나면 Completed.")] private float completeHoldSeconds = 0.6f;
        [SerializeField, Min(0f), Tooltip("플레이어에서 도착 위치까지 최소 거리(유닛). 보스 몸체와 플레이어가 겹치지 않도록 몸 크기만큼 더 벌어진다.")] private float minWarpDistance = 1.6f;
        [SerializeField, Min(0f), Tooltip("플레이어에서 도착 위치까지 최대 거리(유닛).")] private float maxWarpDistance = 2.4f;
        [SerializeField, Min(0.1f), Tooltip("예고·일격 연출 반지름(유닛). 일격은 거리와 무관하게 반드시 치명이다.")] private float strikeRadius = 1.5f;
        [SerializeField, Tooltip("도착 위치가 겹치면 안 되는 레이어(장애물). 0이면 Obstacle 레이어를 쓴다.")] private LayerMask blockingLayers;
        [SerializeField, Tooltip("예고 프리팹(Telegraph_Area). 비우면 보스의 충격파 예고 프리팹을 쓴다.")] private GameObject telegraphPrefab;
        [SerializeField, Tooltip("0이 아니면 이 값으로 도착 위치를 고정한다(테스트·재현용). 0이면 매번 무작위.")] private int placementSeed;

        private readonly List<Collider2D> hiddenColliders = new List<Collider2D>(4);
        private readonly List<SpriteRenderer> hiddenRenderers = new List<SpriteRenderer>(4);
        private readonly List<Behaviour> suspended = new List<Behaviour>(4);

        private TimeUpStrikeTimeline timeline;
        private GameFlow subscribedFlow;
        private BossPatternController host;
        private EnemyLifecycle2D lifecycle;
        private PlayerStateController player;
        private MapBounds mapBounds;
        private GameObject telegraph;
        private Vector2 extents = new Vector2(0.5f, 0.5f);
        private Vector2 destination;
        private bool active;
        private bool invulnerableApplied;
        private bool previousInvulnerable;
        private bool soulTimerApplied;
        private bool completedRaised;
        private bool previousSoulTimerSuspension;

        /// <summary>보스가 플레이어 옆에 나타난 순간(예고 끝). 진행마다 한 번.</summary>
        public event Action Warped;

        /// <summary>치명 피해를 준 순간(플레이어 사망·게임 오버 요청과 같은 프레임). 진행마다 한 번.</summary>
        public event Action Struck;

        /// <summary>연출이 끝났다(일격 뒤 마무리 시간이 지났거나, 일격 뒤 게임 오버로 정리될 때). 진행마다 한 번. 취소되면 오지 않는다.</summary>
        public event Action Completed;

        /// <summary>시작한 연출이 아직 정리되지 않았다(진행 중이거나 일격 뒤 사망 처리를 기다리는 중).</summary>
        public bool IsActive => active;

        /// <summary>지금 단계(테스트·표시용).</summary>
        public TimeUpStrikeStep Step => timeline != null ? timeline.Step : TimeUpStrikeStep.Idle;

        /// <summary>이번 연출의 워프 도착 위치(테스트용).</summary>
        public Vector2 WarpPosition => destination;

        /// <summary>도착 위치를 찾았는지(못 찾으면 제자리에서 일격한다, 테스트용).</summary>
        public bool FoundDestination { get; private set; }

        /// <summary>이번 연출에서 치명 피해가 확정됐는지(일격 호출이 받아들여졌는지, 테스트용).</summary>
        public bool PlayerStruck { get; private set; }

        public int WarpCount { get; private set; }
        public int StrikeCount { get; private set; }

        /// <summary>
        /// Scene 안의 인스턴스(없으면 새로 만들어)로 <see cref="Begin"/>을 부른다. D의 시간 종료 신호가 한 줄로 연결할 수 있는 진입점이다.
        /// 사냥꾼이 없으면 인스턴스를 만들지 않는다.
        /// </summary>
        public static TimeUpStrikeBeginResult TryBegin()
        {
            var instance = FindFirstObjectByType<TimeUpStrikeSequence>(FindObjectsInactive.Include);
            if (instance == null)
            {
                var director = FindFirstObjectByType<BossDirector>();
                if (director == null || !director.TryGetAliveFinalBoss(out _))
                {
                    return TimeUpStrikeBeginResult.NoHunter;
                }

                instance = new GameObject("TimeUpStrikeSequence").AddComponent<TimeUpStrikeSequence>();
            }

            return instance.Begin();
        }

        /// <summary>
        /// 시간 종료 연출을 시작한다. 이미 진행 중이면 AlreadyRunning으로 무시한다(중복 호출 안전).
        /// PAUSE 중에 불러도 받아 두고 시간은 PLAY일 때만 흐른다. 실패하면 아무것도 바꾸지 않는다.
        /// </summary>
        public TimeUpStrikeBeginResult Begin()
        {
            if (active)
            {
                return TimeUpStrikeBeginResult.AlreadyRunning;
            }

            var flow = GameFlow.Instance;
            if (flow != null && flow.State != GameState.Play && flow.State != GameState.Pause)
            {
                return TimeUpStrikeBeginResult.NotInRun;
            }

            var director = FindFirstObjectByType<BossDirector>();
            if (director == null || !director.TryGetAliveFinalBoss(out var boss))
            {
                return TimeUpStrikeBeginResult.NoHunter;
            }

            var bossHost = boss.GetComponent<BossPatternController>();
            var bossLifecycle = boss.GetComponent<EnemyLifecycle2D>();
            var entrance = boss.GetComponent<BossEntrance>();
            if (bossHost == null || bossLifecycle == null || bossLifecycle.Health == null || (entrance != null && entrance.IsPlaying))
            {
                return TimeUpStrikeBeginResult.NoHunter;
            }

            var target = bossHost.TargetPlayer;
            if (target == null)
            {
                target = FindFirstObjectByType<PlayerStateController>();
            }

            if (target == null)
            {
                return TimeUpStrikeBeginResult.NoPlayer;
            }

            host = bossHost;
            lifecycle = bossLifecycle;
            player = target;
            StartSequence();
            return TimeUpStrikeBeginResult.Started;
        }

        /// <summary>진행 중인 연출을 이벤트 없이 끊고 모든 정지·무적·숨김을 원복한다. 여러 번 불러도 안전하다.</summary>
        public void Cancel()
        {
            if (timeline != null)
            {
                timeline.Cancel();
            }

            RemoveTelegraph();
            RestoreBoss();
            if (host != null)
            {
                host.ResumeFromTimeUp();
            }

            ReleaseHolds();
            active = false;
            completedRaised = false;
            PlayerStruck = false;
            host = null;
            lifecycle = null;
            player = null;
        }

        private void OnEnable() => SubscribeFlow();

        private void Start() => SubscribeFlow(); // GameFlow가 더 늦게 Awake된 Scene 대응

        private void OnDisable()
        {
            UnsubscribeFlow();
            Cancel();
        }

        private void Update()
        {
            if (!active)
            {
                return;
            }

            if (host == null || lifecycle == null || lifecycle.Health == null || !lifecycle.Health.IsAlive || player == null)
            {
                Cancel(); // 보스가 사라졌거나 죽었다(개발 도구 처치 등). 연출을 이어 갈 수 없다.
                return;
            }

            if (timeline.Step == TimeUpStrikeStep.Recover)
            {
                // 일격 뒤에는 사망 슬로우(#625) 중이라도 실제 시간으로 마무리한다.
                timeline.Tick(Time.unscaledDeltaTime);
                return;
            }

            if (PlayerPauseRule.IsGamePaused())
            {
                return;
            }

            timeline.Tick(Time.deltaTime);
        }

        // ── 시작·정리 ─────────────────────────────────────────

        private void StartSequence()
        {
            active = true;
            completedRaised = false;
            PlayerStruck = false;
            FoundDestination = false;
            WarpCount = 0;
            StrikeCount = 0;
            destination = host.transform.position;
            timeline = new TimeUpStrikeTimeline(warpTelegraphSeconds, strikeDelaySeconds, completeHoldSeconds);
            timeline.StepStarted += OnStepStarted;
            timeline.Warped += OnWarped;
            timeline.Struck += OnStruck;
            timeline.Completed += OnTimelineCompleted;

            host.HaltForTimeUp();
            SetBossInvulnerable(true);
            Suspend(FindFirstObjectByType<SpawnDirector>());
            Suspend(FindFirstObjectByType<CollapseSystem>());
            Suspend(FindFirstObjectByType<BossEnvironmentHazardDirector>());
            if (!player.IsSoulTimerSuspended)
            {
                player.IsSoulTimerSuspended = true;
                soulTimerApplied = true;
            }

            EnemyProjectile2D.DestroyAll();
            timeline.Begin();
        }

        private void Suspend(Behaviour item)
        {
            if (item == null || !item.enabled)
            {
                return;
            }

            suspended.Add(item);
            item.enabled = false;
        }

        private void ReleaseHolds()
        {
            for (int i = 0; i < suspended.Count; i++)
            {
                if (suspended[i] != null)
                {
                    suspended[i].enabled = true;
                }
            }

            suspended.Clear();
            if (soulTimerApplied && player != null)
            {
                player.IsSoulTimerSuspended = previousSoulTimerSuspension;
            }

            soulTimerApplied = false;
        }

        // ── 단계 ───────────────────────────────────────────────

        private void OnStepStarted(TimeUpStrikeStep step)
        {
            if (step != TimeUpStrikeStep.Telegraph || host == null)
            {
                return;
            }

            MeasureExtents();
            BossAttackVfx.TeleportOutAt(host.transform.position, host.gameObject);
            Hide();
            PickDestination();
            ShowTelegraph();
        }

        private void OnWarped()
        {
            WarpCount++;
            RemoveTelegraph();
            host.transform.position = destination;
            host.Body.position = destination;
            host.Body.linearVelocity = Vector2.zero;
            ShowBoss();
            BossAttackVfx.TeleportInAt(destination, host.gameObject);
            host.PlayHeld(FinalBossMotion.ShockwaveWindup, host.DirectionToTarget());
            Warped?.Invoke();
        }

        private void OnStruck()
        {
            StrikeCount++;
            var bossObject = host.gameObject;
            BossAttackVfx.TeleportStrikeAt(host.transform.position, bossObject, strikeRadius);
            host.PlayTimed(FinalBossMotion.ShockwaveStrike, host.DirectionToTarget());
            // 거리·무적·쉴드·피해 필터·영혼 상태와 무관하게 반드시 치명이다(PlayerStateController.ApplyLethalStrike).
            PlayerStruck = player.ApplyLethalStrike(bossObject);
            Struck?.Invoke();
        }

        private void OnTimelineCompleted() => FinishAfterStrike();

        // 일격 뒤 마무리가 끝났거나 게임 오버로 정리될 때 한 번만 알린다. 정지·무적은 새 런(RunResetRequested)·Cancel이 풀 때까지 유지한다.
        private void FinishAfterStrike()
        {
            if (StrikeCount == 0 || completedRaised)
            {
                return;
            }

            completedRaised = true;
            Completed?.Invoke();
        }

        // ── 위치 ───────────────────────────────────────────────

        private void MeasureExtents()
        {
            bool any = false;
            Bounds union = default;
            foreach (var collider in host.GetComponentsInChildren<Collider2D>(false))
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

        private float PlayerRadius()
        {
            var collider = player.GetComponentInChildren<Collider2D>();
            return collider != null ? Mathf.Max(collider.bounds.extents.x, collider.bounds.extents.y) : 0.5f;
        }

        private void PickDestination()
        {
            destination = host.transform.position;
            FoundDestination = false;
            if (mapBounds == null)
            {
                mapBounds = FindFirstObjectByType<MapBounds>();
            }

            // 보스 몸체가 플레이어와 겹쳐 밀지 않도록 몸 크기만큼 더 벌린다(보스는 플레이어를 밀지 않는다, #626).
            float clearance = Mathf.Max(extents.x, extents.y) + PlayerRadius() + 0.2f;
            float lo = Mathf.Max(minWarpDistance, clearance);
            float hi = Mathf.Max(maxWarpDistance, lo + 0.8f);
            int mask = blockingLayers.value != 0 ? blockingLayers.value : LayerMask.GetMask("Obstacle");
            float radius = Mathf.Max(extents.x, extents.y);
            var random = placementSeed != 0 ? new System.Random(placementSeed) : new System.Random(UnityEngine.Random.Range(int.MinValue, int.MaxValue));
            if (BossTeleportMath.TryPickDestination(mapBounds != null, mapBounds != null ? mapBounds.PlayableArea : default,
                    player.transform.position, lo, hi, extents,
                    point => mask != 0 && Physics2D.OverlapCircle(point, radius, mask) != null, random, out var picked))
            {
                destination = picked;
                FoundDestination = true;
            }
        }

        // ── 숨김·무적 (이 컴포넌트가 바꾼 것만 되돌린다) ────────

        private void SetBossInvulnerable(bool on)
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
            foreach (var collider in host.GetComponentsInChildren<Collider2D>(true))
            {
                if (collider.enabled)
                {
                    collider.enabled = false;
                    hiddenColliders.Add(collider);
                }
            }

            foreach (var renderer in host.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.enabled)
                {
                    renderer.enabled = false;
                    hiddenRenderers.Add(renderer);
                }
            }
        }

        // 숨긴 충돌체·스프라이트만 되돌린다. 죽은 보스는 켜지 않는다(사망 연출이 맡는다). 여러 번 불러도 안전하다.
        private void ShowBoss()
        {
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

        private void RestoreBoss()
        {
            ShowBoss();
            SetBossInvulnerable(false);
        }

        // ── 예고 ───────────────────────────────────────────────

        private void ShowTelegraph()
        {
            RemoveTelegraph();
            var prefab = telegraphPrefab != null ? telegraphPrefab : host.AreaTelegraphPrefab;
            var scale = BossTelegraphScale.Area(strikeRadius);
            if (prefab != null && scale != Vector2.zero)
            {
                telegraph = host.CreateExtraTelegraph(prefab, destination, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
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

        // ── GameFlow ───────────────────────────────────────────

        private void SubscribeFlow()
        {
            var flow = GameFlow.Instance;
            if (flow == null || flow == subscribedFlow)
            {
                return;
            }

            UnsubscribeFlow();
            flow.RunResetRequested += OnRunResetRequested;
            flow.StateChanged += OnStateChanged;
            subscribedFlow = flow;
        }

        private void UnsubscribeFlow()
        {
            if (subscribedFlow == null)
            {
                return;
            }

            subscribedFlow.RunResetRequested -= OnRunResetRequested;
            subscribedFlow.StateChanged -= OnStateChanged;
            subscribedFlow = null;
        }

        private void OnRunResetRequested() => Cancel();

        private void OnStateChanged(GameState from, GameState to)
        {
            if (to == GameState.GameOver)
            {
                // 일격으로 죽어 게임 오버가 되면 마무리를 기다리지 않고 Completed를 한 번 알린 뒤 정리한다. 다른 이유의 게임 오버는 이벤트 없이 정리한다.
                FinishAfterStrike();
                Cancel();
            }
            else if (to == GameState.Start || to == GameState.Clear)
            {
                Cancel();
            }
        }
    }
}
