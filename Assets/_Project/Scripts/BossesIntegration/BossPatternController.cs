using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 최종 보스의 기본 패턴 3개(돌진·방사형 투사체·범위 충격파)를 쿨다운마다 순서대로 시전한다.
    /// 패턴 순서와 시간은 BossPatternScheduler가 정하고, 이 컴포넌트는 이동·피해·투사체·예고 표시만 맡는다.
    /// 피해는 근접·원거리 어댑터와 같은 PlayerStateController.TakeDamage 경로에 난이도 배율(DamageMultiplier)을 곱해 보낸다.
    /// 패턴 시전 중에는 EnemyBrain2D(추적·접촉 공격)를 꺼서 멈춘다(EnemyBrain2D는 수정하지 않는다). 돌진만 이 컴포넌트가 직접 움직인다.
    /// 보스 사망·새 런 시작 때 패턴·예고·남은 투사체를 정리하고, 일시정지 중에는 시간이 흐르지 않는다(scaled time).
    /// 패턴 정의(이름·수치·예고)는 문서에 없어 모두 임시값(TBD-11)이다. Boss_Final 프리팹에만 붙인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyLifecycle2D), typeof(Rigidbody2D))]
    public sealed class BossPatternController : MonoBehaviour
    {
        [Header("예고 프리팹 (Art/CombatFeedback/v1). 비우면 그 패턴은 예고 없이 실행한다.")]
        [SerializeField, Tooltip("충격파 예고. 루트 스케일 = 충격파 반경 ÷ 1.375")] private GameObject shockwaveTelegraphPrefab;
        [SerializeField, Tooltip("돌진 예고. 기본 방향 +Y, X = 폭 ÷ 0.875, Y = 돌진 거리 ÷ 3.59")] private GameObject chargeTelegraphPrefab;

        [Header("몸체 모션 FX (Art/Characters/Generated/FinalBossPatterns_v1). 비우면 그 FX 없이 실행한다.")]
        [SerializeField, Tooltip("방사형 시전 FX(hunter_radial_cast_fx) 2~7번 프레임")] private Sprite[] radialCastFxFrames;
        [SerializeField, Tooltip("바닥 충격파 FX(hunter_shockwave_fx) 0~7번 프레임")] private Sprite[] shockwaveFxFrames;

        [Header("공통 (임시값, TBD-11)")]
        [SerializeField, Min(0.01f), Tooltip("패턴이 끝난 뒤 다음 패턴까지 기다리는 시간(초)")] private float cooldownSeconds = 2f;
        [SerializeField, Tooltip("패턴을 돌리는 순서(반복). 기본은 돌진 → 방사형 → 충격파.")]
        private BossPatternKind[] patternOrder = { BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave };

        [Header("1. 돌진")]
        [SerializeField, Min(0f)] private float chargeTelegraphSeconds = 1f;
        [SerializeField, Min(0.01f), Tooltip("돌진 최대 지속 시간(초). 이동 속도 × 시간이 최대 거리다.")] private float chargeSeconds = 1f;
        [SerializeField, Min(0.01f), Tooltip("EnemyDefinition.MoveSpeed에 곱하는 돌진 속도 배율")] private float chargeSpeedMultiplier = 3f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 돌진 피해 배율(돌진 한 번에 최대 1회)")] private float chargeDamageMultiplier = 1.5f;
        [SerializeField, Min(0.1f), Tooltip("돌진 예고 선의 폭(유닛)")] private float chargeTelegraphWidth = 2f;

        [Header("2. 방사형 투사체")]
        [SerializeField] private EnemyProjectile2D projectilePrefab;
        [SerializeField, Range(1, 32)] private int radialCount = 8;
        [SerializeField, Min(0.01f)] private float projectileSpeed = 8f;
        [SerializeField, Min(0.01f)] private float projectileLifetime = 2f;
        [SerializeField, Min(0.01f)] private float projectileHitRadius = 0.2f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 투사체 피해 배율")] private float radialDamageMultiplier = 1f;

        [Header("3. 범위 충격파")]
        [SerializeField, Min(0f)] private float shockwaveTelegraphSeconds = 1f;
        [SerializeField, Min(0.1f)] private float shockwaveRadius = 4f;
        [SerializeField, Min(0f), Tooltip("EnemyDefinition.AttackDamage에 곱하는 충격파 피해 배율")] private float shockwaveDamageMultiplier = 1.2f;

        private readonly List<EnemyProjectile2D> projectiles = new List<EnemyProjectile2D>(16);
        private readonly List<Collider2D> overlaps = new List<Collider2D>(8);

        private EnemyLifecycle2D lifecycle;
        private Rigidbody2D body;
        private EnemyStatusEffects statusEffects;
        private bool wasActionBlocked;
        private Collider2D bossCollider;
        private BossPatternScheduler scheduler;
        private IBossPatternModule[] modules = System.Array.Empty<IBossPatternModule>();
        private MapBounds mapBounds;
        private bool mapBoundsSearched;
        private GameFlow subscribedFlow;
        private EnemyHealth subscribedHealth;
        private GameObject telegraph;
        private readonly List<GameObject> extraTelegraphs = new List<GameObject>(4);
        private readonly List<FollowedTelegraph> followedTelegraphs = new List<FollowedTelegraph>(4);
        private EnemyAnimator2D visual;
        private SpriteRenderer visualRenderer;
        private BossAttackSequence attackSequence;
        private BossEntrance entrance;
        private BossMovementFx movementFx;
        private readonly List<BossSpriteFx> fxList = new List<BossSpriteFx>(4);
        private Vector2 chargeDirection;
        private bool chargeHit;
        private bool telegraphed;
        private bool stopped;
        private bool halted; // 시간 종료 연출(#686)이 패턴·추적을 멈춰 둔 상태. 사망(stopped)과 별개라 되돌릴 수 있다.

        /// <summary>
        /// 지금 진행 중인 패턴 단계(테스트·표시용). 시간 종료 연출이 멈춰 둔 동안은 '패턴 진행 중'(Active)으로 보인다
        /// (사냥꾼 맵 변경이 패턴 중에는 시작하지 않는 기존 규칙을 그대로 따르게 한다).
        /// </summary>
        public BossPatternPhase Phase => halted ? BossPatternPhase.Active : scheduler.Phase;

        public BossPatternKind CurrentPattern => scheduler.Current;

        /// <summary>패턴이 시작되거나(예고 포함) 끝날 때마다 호출된다.</summary>
        public event System.Action<BossPatternKind> PatternStarted;
        public event System.Action<BossPatternKind> PatternFinished;

        /// <summary>
        /// 실행(판정)이 시작될 때 패턴마다 한 번 호출된다(예고가 없으면 PatternStarted 직후). 효과음(#372) 등이 구독한다.
        /// 이벤트 규칙: PatternStarted(예고 시작) → PatternActivated(실행 시작) → PatternFinished(종료)를 패턴마다 이 순서로 한 번씩 낸다.
        /// 모듈 패턴도 컨트롤러가 같은 시점에 내므로 모듈이 직접 부르지 않는다. 사망·새 런·게임 오버로 취소되면 Finished는 오지 않는다.
        /// </summary>
        public event System.Action<BossPatternKind> PatternActivated;

        /// <summary>
        /// 실행 시작과 충격 순간이 떨어진 패턴(<see cref="IsImpactTimed"/>)이 실제 충격 순간에 한 번 낸다. 도약 착지는 실행 시작 뒤
        /// 0.8초 공중 구간이 있어, 화면 흔들림과 충격파 소리는 PatternActivated가 아니라 이 이벤트로 착지 때 낸다.
        /// 명중 여부와 무관하게 충격 표현용이며, 피해를 줬을 때의 타격음은 SoulEnemySfx.PatternHit이 따로 맡는다.
        /// </summary>
        public event System.Action<BossPatternKind> PatternImpact;

        /// <summary>충격 순간을 알린다. 충격 시점을 직접 아는 모듈 패턴(도약 착지)이 부른다.</summary>
        public void NotifyPatternImpact(BossPatternKind kind) => PatternImpact?.Invoke(kind);

        /// <summary>true면 이 종류의 충격 표현(흔들림·실행음)은 PatternActivated가 아니라 PatternImpact에서 낸다.</summary>
        public static bool IsImpactTimed(BossPatternKind kind) => kind == BossPatternKind.LeapLanding;

        public int ProjectileCount
        {
            get
            {
                projectiles.RemoveAll(p => p == null);
                return projectiles.Count;
            }
        }

        public bool HasTelegraph => telegraph != null;

        /// <summary>지금 살아 있는 패턴 FX 수(테스트·표시용).</summary>
        public int FxCount
        {
            get
            {
                // 읽기 전용: 목록은 바꾸지 않고 살아 있는 것만 센다(정리는 SpawnFx·ClearFx에서).
                var count = 0;
                for (int i = 0; i < fxList.Count; i++)
                {
                    if (fxList[i] != null) count++;
                }

                return count;
            }
        }

        private void Awake()
        {
            lifecycle = GetComponent<EnemyLifecycle2D>();
            body = GetComponent<Rigidbody2D>();
            statusEffects = GetComponent<EnemyStatusEffects>();
            bossCollider = GetComponent<Collider2D>();
            visual = GetComponentInChildren<EnemyAnimator2D>(true);
            visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
            attackSequence = GetComponent<BossAttackSequence>();
            entrance = GetComponent<BossEntrance>();
            movementFx = GetComponent<BossMovementFx>();
            if (GetComponent<BossObstacleSteering>() == null) gameObject.AddComponent<BossObstacleSteering>(); // #582: 막는 소품 앞 막힘 조향(프리팹 수정 없이 보스에만)
            if (GetComponent<BossMobShove>() == null) gameObject.AddComponent<BossMobShove>(); // #626: 앞을 막는 일반 몹을 옆으로 밀어내며 지나간다(보스에만)
            modules = GetComponents<IBossPatternModule>();
            for (int i = 0; i < modules.Length; i++)
            {
                modules[i].Bind(this);
            }

            scheduler = new BossPatternScheduler(cooldownSeconds, BuildTimings());
            scheduler.TelegraphStarted += OnTelegraphStarted;
            scheduler.ActiveStarted += OnActiveStarted;
            scheduler.Finished += OnFinished;
        }

        private BossPatternTiming[] BuildTimings()
        {
            var order = patternOrder != null && patternOrder.Length > 0
                ? patternOrder
                : new[] { BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave };
            var timings = new List<BossPatternTiming>(order.Length);
            for (int i = 0; i < order.Length; i++)
            {
                BossPatternTiming timing;
                switch (order[i])
                {
                    case BossPatternKind.Charge:
                        timing = new BossPatternTiming(order[i], chargeTelegraphSeconds, chargeSeconds);
                        break;
                    case BossPatternKind.Shockwave:
                        timing = new BossPatternTiming(order[i], shockwaveTelegraphSeconds, 0f);
                        break;
                    case BossPatternKind.Radial:
                        timing = new BossPatternTiming(order[i], 0f, 0f);
                        break;
                    default:
                        // 모듈 패턴: 모듈이 시간을 정한다. 모듈이 없는 종류는 건너뛴다.
                        var module = FindModule(order[i]);
                        if (module == null)
                        {
                            Debug.LogWarning("BossPatternController: " + order[i] + " 패턴 모듈이 없어 순서에서 건너뜁니다.", this);
                            continue;
                        }

                        timing = module.Timing;
                        break;
                }

                timings.Add(timing);
            }

            if (timings.Count == 0)
            {
                // 모듈 없는 종류만 있으면 기본 3패턴으로 돌린다(스케줄러는 빈 목록을 받지 않는다).
                timings.Add(new BossPatternTiming(BossPatternKind.Charge, chargeTelegraphSeconds, chargeSeconds));
                timings.Add(new BossPatternTiming(BossPatternKind.Radial, 0f, 0f));
                timings.Add(new BossPatternTiming(BossPatternKind.Shockwave, shockwaveTelegraphSeconds, 0f));
            }

            return timings.ToArray();
        }

        private void OnEnable()
        {
            SubscribeRunReset();
            SubscribeDeath();
        }

        private void Start()
        {
            SubscribeRunReset(); // GameFlow가 더 늦게 Awake된 Scene 대응
            SubscribeDeath();
        }

        private void OnDisable()
        {
            UnsubscribeRunReset();
            UnsubscribeDeath();
            // 꺼진 보스의 예고·FX가 화면에 남지 않게 한다.
            CancelModules();
            ClearTelegraph();
            ClearExtraTelegraphs();
            ClearFx();
            if (visual != null)
            {
                visual.CancelOneShot();
            }
        }

        private void OnDestroy()
        {
            // 투사체는 지우지 않는다. 사망은 OnBossDied가, 새 런은 투사체 자신(EnemyProjectileRunResetCleanup)이 정리한다.
            ClearExtraTelegraphs();
            ClearTelegraph();
            ClearFx();
        }

        private void Update()
        {
            // 기절·밀쳐내기 중에는 예고·시전 시간도 흐르지 않고 패턴이 멈춘다(끝나면 이어서 진행).
            // 등장 연출 중에는 패턴도 시작하지 않는다(무적·AI 정지 구간).
            if (stopped || halted || PlayerPauseRule.IsGamePaused() || IsActionBlocked || (entrance != null && entrance.IsPlaying))
            {
                return;
            }

            var health = lifecycle.Health;
            if (health == null || !health.IsAlive || lifecycle.Definition == null)
            {
                return;
            }

            var module = ActiveModule;
            if (module != null)
            {
                module.Tick(Time.deltaTime);
            }

            scheduler.Tick(Time.deltaTime);
        }

        private bool IsActionBlocked => statusEffects != null && statusEffects.IsActionBlocked;

        // 보스 부착 경고(#563): 보스 이동이 끝난 뒤(LateUpdate) 예고를 보스에 맞춘다. 발동하면 패턴이 예고를 지우므로
        // 그 순간의 위치가 곧 고정 위치이고, 판정은 발동 순간의 보스 위치를 쓰므로 경고와 판정이 일치한다.
        private void LateUpdate()
        {
            for (int i = followedTelegraphs.Count - 1; i >= 0; i--)
            {
                var item = followedTelegraphs[i];
                if (item.Object == null)
                {
                    followedTelegraphs.RemoveAt(i);
                    continue;
                }

                if (!item.Object.activeSelf)
                {
                    continue;
                }

                item.Object.transform.position = transform.position + item.Offset;
            }
        }

        private void FollowBoss(GameObject created)
        {
            followedTelegraphs.RemoveAll(item => item.Object == null || item.Object == created);
            followedTelegraphs.Add(new FollowedTelegraph(created, created.transform.position - transform.position));
        }

        private readonly struct FollowedTelegraph
        {
            public readonly GameObject Object;
            public readonly Vector3 Offset;

            public FollowedTelegraph(GameObject target, Vector3 offset)
            {
                Object = target;
                Offset = offset;
            }
        }

        private void FixedUpdate()
        {
            if (halted)
            {
                if (!stopped) body.linearVelocity = Vector2.zero;
                return;
            }

            if (!stopped && HandleStatusEffectsMovement())
            {
                return;
            }

            if (stopped || scheduler.Phase != BossPatternPhase.Active)
            {
                return;
            }

            var module = ActiveModule;
            if (module == null && scheduler.Current != BossPatternKind.Charge)
            {
                return;
            }

            if (PlayerPauseRule.IsGamePaused())
            {
                body.linearVelocity = Vector2.zero;
                return;
            }

            if (module != null)
            {
                module.FixedTick();
                return;
            }

            // 경계에 닿으면 그 자리에서 돌진을 끝낸다.
            ResolveMapBounds();
            // 다음 물리 이동 위치(+0.1 여유)로 충돌체 bounds를 옮겨 X·Y 양쪽 범위가 모두 PlayableArea 안인지 본다.
            // 앞쪽 점 하나만 보면 벽을 비스듬히 따라 돌진할 때 옆면이 경계를 넘는다(PR #253 리뷰).
            if (mapBounds != null && !IsChargeStepInsidePlayable())
            {
                scheduler.EndActive();
                return;
            }

            var slow = statusEffects != null ? statusEffects.SlowMultiplier : 1f;
            body.linearVelocity = chargeDirection * (lifecycle.Definition.MoveSpeed * chargeSpeedMultiplier * slow);
            TryChargeHit();
        }

        /// <summary>
        /// 기절·밀쳐내기 중이면 돌진을 포함한 직접 이동을 멈추고(밀려나는 중이면 그 속도로만 움직인다) true를 반환한다.
        /// 패턴 중에는 EnemyBrain2D가 꺼져 있어 밀쳐내기 속도를 대신 반영하고, 끝나는 프레임에는 남은 속도를 지운다.
        /// </summary>
        private bool HandleStatusEffectsMovement()
        {
            if (statusEffects == null)
            {
                return false;
            }

            if (statusEffects.IsActionBlocked)
            {
                wasActionBlocked = true;
                body.linearVelocity = statusEffects.KnockbackVelocity;
                return true;
            }

            if (wasActionBlocked)
            {
                wasActionBlocked = false;
                body.linearVelocity = Vector2.zero;
            }

            return false;
        }

        private void OnTelegraphStarted(BossPatternKind kind)
        {
            telegraphed = true;
            BeginPattern(kind);
            if (kind == BossPatternKind.Shockwave)
            {
                ShowShockwaveTelegraph();
            }
            else if (kind == BossPatternKind.Charge)
            {
                ShowChargeTelegraph();
            }
            else
            {
                FindModule(kind)?.BeginTelegraph();
            }
        }

        private void OnActiveStarted(BossPatternKind kind)
        {
            // 예고가 없는 설정이면 실행 순간에 처음 시작한다.
            if (!telegraphed)
            {
                BeginPattern(kind);
            }

            // 예고 표시는 실행과 함께 사라진다.
            ClearTelegraph();
            ClearExtraTelegraphs();
            PatternActivated?.Invoke(kind);
            switch (kind)
            {
                case BossPatternKind.Radial:
                    FireRadial();
                    PlayRadialVisuals();
                    break;
                case BossPatternKind.Shockwave:
                    ApplyShockwave();
                    PlayShockwaveVisuals();
                    break;
                case BossPatternKind.Charge:
                    PlayHeld(FinalBossMotion.ChargeRun, chargeDirection);
                    if (movementFx != null) movementFx.PlayDashLaunch(chargeDirection);
                    break;
                default:
                    FindModule(kind)?.BeginActive();
                    break;
            }
        }

        /// <summary>패턴 시작: 추적을 멈추고 돌진 방향·피해 기록을 정한다. 돌진 방향은 시작 시점의 플레이어 위치로 고정한다.</summary>
        private void BeginPattern(BossPatternKind kind)
        {
            SetBrainActive(false);
            // 패턴 시작은 진행 중인 일반 공격을 피해 없이 끊는다(공격·패턴 모션이 겹치지 않게, TBD).
            if (attackSequence != null)
            {
                attackSequence.Cancel();
            }

            if (kind == BossPatternKind.Charge)
            {
                chargeDirection = DirectionToTarget();
                chargeHit = false;
                PlayHeld(FinalBossMotion.ChargeWindup, chargeDirection);
            }
            else if (kind == BossPatternKind.Shockwave)
            {
                PlayHeld(FinalBossMotion.ShockwaveWindup, DirectionToTarget());
            }

            PatternStarted?.Invoke(kind);
        }

        private void OnFinished(BossPatternKind kind)
        {
            telegraphed = false;
            body.linearVelocity = Vector2.zero;
            ClearTelegraph();
            ClearExtraTelegraphs();
            SetBrainActive(true);
            FindModule(kind)?.Finished();
            if (kind == BossPatternKind.Charge && !stopped && lifecycle.Health != null && lifecycle.Health.IsAlive)
            {
                PlayTimed(FinalBossMotion.ChargeRecover, chargeDirection);
                if (movementFx != null) movementFx.PlayDashBrake(chargeDirection);
            }

            PatternFinished?.Invoke(kind);
        }

        private void TryChargeHit()
        {
            if (chargeHit || bossCollider == null)
            {
                return;
            }

            var filter = new ContactFilter2D { useTriggers = true };
            overlaps.Clear();
            bossCollider.Overlap(filter, overlaps);
            for (int i = 0; i < overlaps.Count; i++)
            {
                var player = overlaps[i] != null ? overlaps[i].GetComponentInParent<PlayerStateController>(true) : null;
                if (player == null)
                {
                    continue;
                }

                // 닿은 순간 이번 돌진의 피해는 끝난다(영혼·무적으로 피해가 무시돼도 다시 시도하지 않는다).
                chargeHit = true;
                if (player.TakeDamage(ScaledDamage(chargeDamageMultiplier), gameObject))
                    SoulSfx.Play("boss.charge_hit", .45f);
                break;
            }

            overlaps.Clear();
        }

        private void FireRadial()
        {
            if (projectilePrefab == null)
            {
                return;
            }

            ResolveMapBounds();
            float damage = ScaledDamage(radialDamageMultiplier);
            // 발사 컴포넌트가 먼저 파괴되어도 콜백은 발사 당시 공격자만 참조한다.
            var attacker = gameObject;
            var origin = (Vector2)transform.position;
            for (int i = 0; i < radialCount; i++)
            {
                float angle = i * 360f / radialCount * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var projectile = Instantiate(projectilePrefab, origin, Quaternion.identity);
                // 정리 책임은 투사체에 둔다(보스가 먼저 파괴돼도 새 런 시작에 사라진다).
                projectile.gameObject.AddComponent<EnemyProjectileRunResetCleanup>();
                if (mapBounds != null)
                {
                    projectile.SetBounds(mapBounds.PlayableArea);
                }

                if (!projectile.Launch(direction, projectileSpeed, projectileLifetime, projectileHitRadius,
                        collider => TryDamagePlayer(collider, damage, attacker), transform))
                {
                    Destroy(projectile.gameObject);
                    continue;
                }

                projectiles.Add(projectile);
            }
        }

        // ── 몸체 모션·FX ─────────────────────────────────────────────

        /// <summary>다음 PlayHeld/PlayTimed/취소까지 유지하는 몸체 상태. 방향은 시작 때 정한 방향으로 고정한다.</summary>
        internal void PlayHeld(FinalBossMotion.Clip clip, Vector2 direction)
        {
            if (visual != null)
            {
                visual.PlayOneShot(clip.StatePrefix, EnemyAnimator2D.DirectionFromVector(direction), float.PositiveInfinity);
            }
        }

        /// <summary>클립 길이만큼만 재생하는 몸체 상태(패턴 시간과 무관한 시각 전용).</summary>
        internal void PlayTimed(FinalBossMotion.Clip clip, Vector2 direction)
        {
            if (visual != null)
            {
                visual.PlayOneShot(clip.StatePrefix, EnemyAnimator2D.DirectionFromVector(direction), clip.Duration);
            }
        }

        private void PlayRadialVisuals()
        {
            PlayTimed(FinalBossMotion.RadialCast, DirectionToTarget());
            // cast FX는 몸체와 같은 셀 크기라 몸체(Visual)와 같은 월드 배율로 맞추고, 보스 transform 위치에 몸 위로 그린다.
            SpawnFx(radialCastFxFrames, VisualWorldScale(), 1);
        }

        private void PlayShockwaveVisuals()
        {
            PlayTimed(FinalBossMotion.ShockwaveStrike, DirectionToTarget());
            // 충격파 FX는 보이는 지름 224px이 실제 지름이 되도록 맞추고, 바닥이라 몸 아래에 그린다.
            SpawnFx(shockwaveFxFrames, BossFxMath.ShockwaveFxScale(shockwaveRadius), -1);
        }

        private float VisualWorldScale()
        {
            return visual != null ? Mathf.Abs(visual.transform.lossyScale.x) : 1f;
        }

        private void SpawnFx(Sprite[] frames, float scale, int orderOffset)
        {
            if (frames == null || frames.Length == 0 || scale <= 0f)
            {
                return;
            }

            var layerId = visualRenderer != null ? visualRenderer.sortingLayerID : 0;
            var order = (visualRenderer != null ? visualRenderer.sortingOrder : 0) + orderOffset;
            var fx = BossSpriteFx.Play(frames, FinalBossMotion.FxFps, transform.position, scale, layerId, order, gameObject.scene);
            if (fx != null)
            {
                fxList.RemoveAll(f => f == null);
                fxList.Add(fx);
            }
        }

        private void ClearFx()
        {
            for (int i = 0; i < fxList.Count; i++)
            {
                if (fxList[i] != null)
                {
                    fxList[i].Cancel();
                }
            }

            fxList.Clear();
        }

        private void ApplyShockwave()
        {
            var target = lifecycle.Brain != null ? lifecycle.Brain.Target : null;
            var player = target != null ? target.GetComponentInParent<PlayerStateController>(true) : null;
            if (player == null)
            {
                return;
            }

            var offset = (Vector2)player.transform.position - (Vector2)transform.position;
            if (offset.sqrMagnitude <= shockwaveRadius * shockwaveRadius)
            {
                if (player.TakeDamage(ScaledDamage(shockwaveDamageMultiplier), gameObject))
                {
                    SoulEnemySfx.PatternHit(BossPatternKind.Shockwave);
                }
            }
        }

        private static bool TryDamagePlayer(Collider2D collider, float damage, GameObject attacker)
        {
            var player = collider.GetComponentInParent<PlayerStateController>(true);
            if (player == null)
            {
                return false;
            }

            if (player.TakeDamage(damage, attacker))
            {
                SoulEnemySfx.PatternHit(BossPatternKind.Radial);
            }

            return true;
        }

        internal float ScaledDamage(float multiplier)
        {
            return BossPatternMath.ScaledDamage(lifecycle.Definition.AttackDamage, multiplier, lifecycle.DamageMultiplier);
        }

        internal Vector2 DirectionToTarget()
        {
            var target = lifecycle.Brain != null ? lifecycle.Brain.Target : null;
            var direction = target != null ? (Vector2)target.position - (Vector2)transform.position : Vector2.right;
            return direction.sqrMagnitude < 0.0001f ? Vector2.right : direction.normalized;
        }

        /// <summary>패턴 시전 중에는 추적·접촉 공격(EnemyBrain2D)을 멈춘다. 이미 죽은 보스는 다시 켜지 않는다.</summary>
        private void SetBrainActive(bool active)
        {
            var brain = lifecycle.Brain;
            if (brain == null)
            {
                return;
            }

            if (active && (stopped || lifecycle.Health == null || !lifecycle.Health.IsAlive))
            {
                return;
            }

            brain.enabled = active;
        }

        /// <summary>
        /// 돌진 방향에 수직인 충돌체 폭(월드 유닛). 돌진 접촉 판정이 충돌체 겹침이므로 예고 폭을 이 값으로 맞춘다(판정 폭 = 예고 폭).
        /// 충돌체가 없거나 꺼져 있으면 chargeTelegraphWidth를 쓴다.
        /// </summary>
        public float ChargeWidth() => ChargeWidthFor(chargeDirection);

        /// <summary>돌진 방향이 direction일 때의 충돌체 폭. 연속 돌진 같은 모듈 패턴이 방향마다 폭을 구할 때 쓴다.</summary>
        internal float ChargeWidthFor(Vector2 direction)
        {
            if (bossCollider == null || !bossCollider.enabled)
            {
                return chargeTelegraphWidth;
            }

            var size = bossCollider.bounds.size;
            var width = Mathf.Abs(direction.y) * size.x + Mathf.Abs(direction.x) * size.y;
            return width > 0.0001f ? width : chargeTelegraphWidth;
        }

        // 다음 FixedUpdate의 이동 위치(+0.1 여유)로 충돌체를 옮겼을 때 X·Y 양쪽이 모두 PlayableArea 안인지(BossBodyFit.IsInsideArea).
        // 충돌체가 없거나 꺼져 있으면 중심점만 본다.
        private bool IsChargeStepInsidePlayable() => IsStepInsidePlayable(chargeDirection, chargeSpeedMultiplier);

        private bool IsStepInsidePlayable(Vector2 direction, float speedMultiplier)
        {
            var hasCollider = bossCollider != null && bossCollider.enabled;
            var bounds = hasCollider ? bossCollider.bounds : default;
            return BossChargeStepMath.IsStepInside(mapBounds.PlayableArea, body.position, direction, lifecycle.Definition.MoveSpeed,
                speedMultiplier, Time.fixedDeltaTime, hasCollider, bounds.center, bounds.extents);
        }

        /// <summary>
        /// 돌진 예고. 시작 시점에 정한 경로(속도 × 지속 시간)로 그린다. 둔화로 실제 돌진이 짧아져도 예고는 바꾸지 않는다(임시, TBD).
        /// </summary>
        private void ShowChargeTelegraph()
        {
            float length = lifecycle.Definition.MoveSpeed * chargeSpeedMultiplier * chargeSeconds;
            var scale = BossTelegraphScale.Charge(ChargeWidth(), length);
            if (scale == Vector2.zero)
            {
                ClearTelegraph();
                return;
            }

            var position = (Vector2)transform.position + chargeDirection * (length * 0.5f);
            var rotation = Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(chargeDirection));
            CreateAttachedTelegraph(chargeTelegraphPrefab, position, rotation, new Vector3(scale.x, scale.y, 1f));
        }

        private void ShowShockwaveTelegraph()
        {
            var scale = BossTelegraphScale.Area(shockwaveRadius);
            if (scale == Vector2.zero)
            {
                ClearTelegraph();
                return;
            }

            CreateAttachedTelegraph(shockwaveTelegraphPrefab, transform.position, Quaternion.identity, new Vector3(scale.x, scale.y, 1f));
        }

        /// <summary>예고 프리팹을 하나만 만든다. 이미 있으면 먼저 지우고, 프리팹이 비어 있으면 예고 없이 넘어간다. 보스를 따라가지 않는다(지면 고정 경고).</summary>
        internal void CreateTelegraph(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            ClearTelegraph();
            if (prefab == null)
            {
                return;
            }

            telegraph = Instantiate(prefab, position, rotation);
            telegraph.name = "BossPatternTelegraph";
            telegraph.transform.localScale = scale;
            if (gameObject.scene.IsValid() && telegraph.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(telegraph, gameObject.scene);
            }
        }

        /// <summary>보스 부착 경고(#563): CreateTelegraph와 같지만 발동까지 보스를 따라 움직인다(회전·크기는 그대로). 지면 고정 경고는 CreateTelegraph를 쓴다.</summary>
        internal void CreateAttachedTelegraph(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            CreateTelegraph(prefab, position, rotation, scale);
            if (telegraph != null)
            {
                FollowBoss(telegraph);
            }
        }

        internal void ClearTelegraph()
        {
            if (telegraph == null)
            {
                return;
            }

            // Destroy는 프레임 끝에 일어나므로, 같은 프레임에 새 예고가 생겨도 겹쳐 보이지 않게 먼저 끈다.
            var old = telegraph;
            telegraph = null;
            old.SetActive(false);
            Destroy(old);
        }

        private void ClearProjectiles()
        {
            for (int i = 0; i < projectiles.Count; i++)
            {
                if (projectiles[i] != null)
                {
                    Destroy(projectiles[i].gameObject);
                }
            }

            projectiles.Clear();
        }

        private void ClearVisuals()
        {
            CancelModules();
            ClearTelegraph();
            ClearExtraTelegraphs();
            ClearProjectiles();
            ClearFx();
            if (movementFx != null) movementFx.ClearAll();
            if (visual != null)
            {
                visual.CancelOneShot();
            }
        }

        /// <summary>보스 사망: 패턴을 멈추고 예고·남은 투사체를 지운다. 이동 정지는 EnemyBrain2D(MarkDead)가 맡는다.</summary>
        private void OnBossDied(EnemyDeathInfo _)
        {
            stopped = true;
            // 패턴 중이면 꺼진 brain이 사망 구독을 풀어 둔 상태라, 사망 상태를 직접 알린다(MarkDead는 여러 번 불러도 안전하다).
            lifecycle.Brain?.MarkDead();
            body.linearVelocity = Vector2.zero;
            ClearVisuals();
        }

        /// <summary>
        /// 시간 종료 연출(#686)이 보스를 멈춘다: 진행 중인 패턴·공격·예고·투사체를 피해 없이 끊고, 추적·접촉 공격(EnemyBrain2D)을 끄고,
        /// 풀어 줄 때까지 새 패턴을 시작하지 않는다. 이미 죽었거나 멈춘 상태면 무시한다. 여러 번 불러도 안전하다.
        /// </summary>
        internal void HaltForTimeUp()
        {
            if (halted || stopped) return;
            halted = true;
            scheduler.Reset();
            telegraphed = false;
            ClearVisuals();
            if (attackSequence != null) attackSequence.Cancel();
            SetBrainActive(false);
            if (body != null) body.linearVelocity = Vector2.zero;
        }

        /// <summary>HaltForTimeUp을 풀고 패턴 시간을 처음부터 다시 센다(추적 재개). 멈춘 적이 없으면 무시한다.</summary>
        internal void ResumeFromTimeUp()
        {
            if (!halted) return;
            halted = false;
            scheduler.Reset();
            telegraphed = false;
            if (visual != null) visual.CancelOneShot(); // 연출이 유지해 둔 자세를 풀어 평소 모습으로 돌아온다.
            SetBrainActive(true);
        }

        /// <summary>새 런 시작: 진행 중인 패턴을 취소하고 처음부터 다시 센다.</summary>
        private void OnRunResetRequested()
        {
            halted = false;
            scheduler.Reset();
            telegraphed = false;
            ClearVisuals();
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
            }

            SetBrainActive(true);
        }

        /// <summary>
        /// 게임 오버·클리어·타이틀로 가면 모듈 패턴을 취소하고 예고·추가 예고·투사체·FX를 지운다(환경 공격 디렉터와 같은 기준).
        /// 이전에는 이 경로에서 정리하지 않아 정지한 화면에 예고·투사체가 남았다.
        /// 몸체 자세(PlayHeld)와 스케줄러 상태는 건드리지 않는다: 게임 오버 중 자세 유지(결과 화면 뒤)·새 런에서 해제라는 기존 정책을 지키고,
        /// 스케줄러 초기화·추적 재개는 새 런(OnRunResetRequested)이 맡는다.
        /// </summary>
        private void OnGameStateChanged(GameState from, GameState to)
        {
            if (to == GameState.GameOver || to == GameState.Clear || to == GameState.Start)
            {
                CancelModules();
                ClearTelegraph();
                ClearExtraTelegraphs();
                ClearProjectiles();
                ClearFx();
            }
        }

        private void SubscribeDeath()
        {
            var health = lifecycle != null ? lifecycle.Health : null;
            if (health == null || health == subscribedHealth)
            {
                return;
            }

            UnsubscribeDeath();
            subscribedHealth = health;
            subscribedHealth.Died += OnBossDied;
        }

        private void UnsubscribeDeath()
        {
            if (subscribedHealth == null)
            {
                return;
            }

            subscribedHealth.Died -= OnBossDied;
            subscribedHealth = null;
        }

        private void SubscribeRunReset()
        {
            var flow = GameFlow.Instance;
            if (flow == null || flow == subscribedFlow)
            {
                return;
            }

            UnsubscribeRunReset();
            flow.RunResetRequested += OnRunResetRequested;
            flow.StateChanged += OnGameStateChanged;
            subscribedFlow = flow;
        }

        private void UnsubscribeRunReset()
        {
            if (subscribedFlow == null)
            {
                return;
            }

            subscribedFlow.RunResetRequested -= OnRunResetRequested;
            subscribedFlow.StateChanged -= OnGameStateChanged;
            subscribedFlow = null;
        }

        // ── 모듈 패턴 연결 지점 (IBossPatternModule, #358) ─────────────

        internal Rigidbody2D Body => body;
        internal BossMovementFx MovementFx => movementFx;
        internal float MoveSpeed => lifecycle.Definition.MoveSpeed;
        internal GameObject ChargeTelegraphPrefab => chargeTelegraphPrefab;

        /// <summary>원형 예고 프리팹(충격파 예고와 같은 Telegraph_Area). 범위 패턴 모듈이 자기 프리팹이 비었을 때 쓴다.</summary>
        internal GameObject AreaTelegraphPrefab => shockwaveTelegraphPrefab;

        /// <summary>패턴이 노리는 플레이어(추적 대상에 붙은 PlayerStateController). 대상이 없으면 null. 범위·지속 판정 모듈이 쓴다.</summary>
        internal PlayerStateController TargetPlayer
        {
            get
            {
                var target = lifecycle != null && lifecycle.Brain != null ? lifecycle.Brain.Target : null;
                return target != null ? target.GetComponentInParent<PlayerStateController>(true) : null;
            }
        }

        /// <summary>지금 실행 중(예고 제외)인 모듈 패턴. 내장 패턴이거나 쿨다운이면 null.</summary>
        private IBossPatternModule ActiveModule =>
            scheduler.Phase == BossPatternPhase.Active ? FindModule(scheduler.Current) : null;

        private IBossPatternModule FindModule(BossPatternKind kind)
        {
            for (int i = 0; i < modules.Length; i++)
            {
                if (modules[i].Kind == kind)
                {
                    return modules[i];
                }
            }

            return null;
        }

        private void CancelModules()
        {
            for (int i = 0; i < modules.Length; i++)
            {
                modules[i].Cancel();
            }
        }

        /// <summary>지금 살아 있는 추가 예고 수(테스트·표시용).</summary>
        internal int ExtraTelegraphCount
        {
            get
            {
                extraTelegraphs.RemoveAll(t => t == null);
                return extraTelegraphs.Count;
            }
        }

        /// <summary>
        /// 슬롯(CreateTelegraph) 말고 예고를 더 만든다(감시안 여러 개·사슬 회전·창살 등 동시에 2개 이상일 때).
        /// 프리팹이 비면 null. 만든 예고는 호스트가 목록으로 추적해 RemoveExtraTelegraph·실행 시작·패턴 종료·사망·새 런·게임 오버·비활성에서 전부 지운다.
        /// 단일 슬롯 경로(CreateTelegraph/ClearTelegraph)와 서로 지우지 않는다.
        /// </summary>
        internal GameObject CreateExtraTelegraph(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            if (prefab == null)
            {
                return null;
            }

            var created = Instantiate(prefab, position, rotation);
            created.name = "BossPatternTelegraph";
            created.transform.localScale = scale;
            if (gameObject.scene.IsValid() && created.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(created, gameObject.scene);
            }

            extraTelegraphs.RemoveAll(t => t == null);
            extraTelegraphs.Add(created);
            return created;
        }

        /// <summary>보스 부착 경고(#563): CreateExtraTelegraph와 같지만 발동까지 보스를 따라 움직인다(회전·크기는 그대로).</summary>
        internal GameObject CreateAttachedExtraTelegraph(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var created = CreateExtraTelegraph(prefab, position, rotation, scale);
            if (created != null)
            {
                FollowBoss(created);
            }

            return created;
        }

        /// <summary>추가 예고 하나를 지운다(목록에 없으면 무시).</summary>
        internal void RemoveExtraTelegraph(GameObject created)
        {
            if (created == null || !extraTelegraphs.Remove(created))
            {
                return;
            }

            created.SetActive(false);
            Destroy(created);
        }

        private void ClearExtraTelegraphs()
        {
            for (int i = 0; i < extraTelegraphs.Count; i++)
            {
                var item = extraTelegraphs[i];
                if (item != null)
                {
                    item.SetActive(false);
                    Destroy(item);
                }
            }

            extraTelegraphs.Clear();
        }

        /// <summary>모듈이 실행 구간을 시간이 다 되기 전에 끝낸다(스케줄러 EndActive). 실행 중이 아니면 무시한다.</summary>
        internal void EndPattern()
        {
            scheduler.EndActive();
        }

        /// <summary>
        /// direction으로 돌진 한 걸음을 움직인다. 다음 물리 이동 위치가 PlayableArea 밖이면 움직이지 않고 false(돌진 종료).
        /// 둔화(slow)는 반영한다. 기존 돌진과 같은 규칙이다.
        /// </summary>
        internal bool StepCharge(Vector2 direction, float speedMultiplier)
        {
            ResolveMapBounds();
            if (mapBounds != null && !IsStepInsidePlayable(direction, speedMultiplier))
            {
                body.linearVelocity = Vector2.zero;
                return false;
            }

            var slow = statusEffects != null ? statusEffects.SlowMultiplier : 1f;
            body.linearVelocity = BossChargeStepMath.Velocity(direction, lifecycle.Definition.MoveSpeed, speedMultiplier, slow);
            return true;
        }

        /// <summary>
        /// 보스 충돌체가 플레이어와 겹치면 피해(공격력 × multiplier × 난이도)를 한 번 주고 true를 반환한다(겹치지 않으면 false, 피해 없음).
        /// 영혼·무적으로 피해가 무시돼도 닿은 것으로 본다(호출한 쪽이 한 번만 부르게 한다).
        /// </summary>
        internal bool TryDamagePlayerOnContact(float multiplier)
        {
            if (bossCollider == null)
            {
                return false;
            }

            var filter = new ContactFilter2D { useTriggers = true };
            overlaps.Clear();
            bossCollider.Overlap(filter, overlaps);
            for (int i = 0; i < overlaps.Count; i++)
            {
                var player = overlaps[i] != null ? overlaps[i].GetComponentInParent<PlayerStateController>(true) : null;
                if (player == null)
                {
                    continue;
                }

                overlaps.Clear();
                // 공격자는 호출 시점의 보스 오브젝트(방어·감소·반사 필터가 공격자를 안다).
                var attacker = gameObject;
                if (player.TakeDamage(ScaledDamage(multiplier), attacker))
                {
                    SoulEnemySfx.PatternHit(BossPatternKind.ChainCharge);
                }

                return true;
            }

            overlaps.Clear();
            return false;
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
    }
}
