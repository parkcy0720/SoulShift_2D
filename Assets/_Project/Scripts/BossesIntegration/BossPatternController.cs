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
        private static Sprite squareSprite;
        private static Sprite circleSprite;

        [Header("공통 (임시값, TBD-11)")]
        [SerializeField, Min(0.01f), Tooltip("패턴이 끝난 뒤 다음 패턴까지 기다리는 시간(초)")] private float cooldownSeconds = 4f;
        [SerializeField, Tooltip("패턴을 돌리는 순서(반복). 기본은 돌진 → 방사형 → 충격파.")]
        private BossPatternKind[] patternOrder = { BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave };
        [SerializeField] private Color telegraphColor = new Color(1f, 0.2f, 0.2f, 0.4f);
        [SerializeField] private int telegraphSortingOrder = 40;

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
        private MapBounds mapBounds;
        private bool mapBoundsSearched;
        private GameFlow subscribedFlow;
        private EnemyHealth subscribedHealth;
        private GameObject telegraph;
        private Vector2 chargeDirection;
        private bool chargeHit;
        private bool telegraphed;
        private bool stopped;

        /// <summary>지금 진행 중인 패턴 단계(테스트·표시용).</summary>
        public BossPatternPhase Phase => scheduler.Phase;

        public BossPatternKind CurrentPattern => scheduler.Current;

        /// <summary>패턴이 시작되거나(예고 포함) 끝날 때마다 호출된다.</summary>
        public event System.Action<BossPatternKind> PatternStarted;
        public event System.Action<BossPatternKind> PatternFinished;

        public int ProjectileCount
        {
            get
            {
                projectiles.RemoveAll(p => p == null);
                return projectiles.Count;
            }
        }

        public bool HasTelegraph => telegraph != null;

        private void Awake()
        {
            lifecycle = GetComponent<EnemyLifecycle2D>();
            body = GetComponent<Rigidbody2D>();
            statusEffects = GetComponent<EnemyStatusEffects>();
            bossCollider = GetComponent<Collider2D>();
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
            var timings = new BossPatternTiming[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                switch (order[i])
                {
                    case BossPatternKind.Charge:
                        timings[i] = new BossPatternTiming(order[i], chargeTelegraphSeconds, chargeSeconds);
                        break;
                    case BossPatternKind.Shockwave:
                        timings[i] = new BossPatternTiming(order[i], shockwaveTelegraphSeconds, 0f);
                        break;
                    default:
                        timings[i] = new BossPatternTiming(order[i], 0f, 0f);
                        break;
                }
            }

            return timings;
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
        }

        private void OnDestroy()
        {
            // 투사체는 지우지 않는다. 사망은 OnBossDied가, 새 런은 투사체 자신(EnemyProjectileRunResetCleanup)이 정리한다.
            ClearTelegraph();
        }

        private void Update()
        {
            // 기절·밀쳐내기 중에는 예고·시전 시간도 흐르지 않고 패턴이 멈춘다(끝나면 이어서 진행).
            if (stopped || PlayerPauseRule.IsGamePaused() || IsActionBlocked)
            {
                return;
            }

            var health = lifecycle.Health;
            if (health == null || !health.IsAlive || lifecycle.Definition == null)
            {
                return;
            }

            scheduler.Tick(Time.deltaTime);
        }

        private bool IsActionBlocked => statusEffects != null && statusEffects.IsActionBlocked;

        private void FixedUpdate()
        {
            if (!stopped && HandleStatusEffectsMovement())
            {
                return;
            }

            if (stopped || scheduler.Phase != BossPatternPhase.Active || scheduler.Current != BossPatternKind.Charge)
            {
                return;
            }

            if (PlayerPauseRule.IsGamePaused())
            {
                body.linearVelocity = Vector2.zero;
                return;
            }

            // 경계에 닿으면 그 자리에서 돌진을 끝낸다.
            ResolveMapBounds();
            if (mapBounds != null && !mapBounds.IsInsidePlayable(body.position + chargeDirection * 0.1f))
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
            switch (kind)
            {
                case BossPatternKind.Radial:
                    FireRadial();
                    break;
                case BossPatternKind.Shockwave:
                    ApplyShockwave();
                    break;
            }
        }

        /// <summary>패턴 시작: 추적을 멈추고 돌진 방향·피해 기록을 정한다. 돌진 방향은 시작 시점의 플레이어 위치로 고정한다.</summary>
        private void BeginPattern(BossPatternKind kind)
        {
            SetBrainActive(false);
            if (kind == BossPatternKind.Charge)
            {
                chargeDirection = DirectionToTarget();
                chargeHit = false;
            }

            PatternStarted?.Invoke(kind);
        }

        private void OnFinished(BossPatternKind kind)
        {
            telegraphed = false;
            body.linearVelocity = Vector2.zero;
            ClearTelegraph();
            SetBrainActive(true);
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
                player.TakeDamage(ScaledDamage(chargeDamageMultiplier));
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
                        collider => TryDamagePlayer(collider, damage), transform))
                {
                    Destroy(projectile.gameObject);
                    continue;
                }

                projectiles.Add(projectile);
            }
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
                player.TakeDamage(ScaledDamage(shockwaveDamageMultiplier));
            }
        }

        private static bool TryDamagePlayer(Collider2D collider, float damage)
        {
            var player = collider.GetComponentInParent<PlayerStateController>(true);
            if (player == null)
            {
                return false;
            }

            player.TakeDamage(damage);
            return true;
        }

        private float ScaledDamage(float multiplier)
        {
            return lifecycle.Definition.AttackDamage * multiplier * lifecycle.DamageMultiplier;
        }

        private Vector2 DirectionToTarget()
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

        private void ShowChargeTelegraph()
        {
            float length = lifecycle.Definition.MoveSpeed * chargeSpeedMultiplier * chargeSeconds;
            telegraph = CreateTelegraph(SquareSprite());
            float angle = Mathf.Atan2(chargeDirection.y, chargeDirection.x) * Mathf.Rad2Deg;
            telegraph.transform.SetPositionAndRotation(
                (Vector2)transform.position + chargeDirection * (length * 0.5f), Quaternion.Euler(0f, 0f, angle));
            telegraph.transform.localScale = new Vector3(length, chargeTelegraphWidth, 1f);
        }

        private void ShowShockwaveTelegraph()
        {
            telegraph = CreateTelegraph(CircleSprite());
            telegraph.transform.position = transform.position;
            telegraph.transform.localScale = new Vector3(shockwaveRadius * 2f, shockwaveRadius * 2f, 1f);
        }

        private GameObject CreateTelegraph(Sprite sprite)
        {
            ClearTelegraph();
            var instance = new GameObject("BossPatternTelegraph");
            if (gameObject.scene.IsValid())
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(instance, gameObject.scene);
            }

            var renderer = instance.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = telegraphColor;
            renderer.sortingOrder = telegraphSortingOrder;
            return instance;
        }

        private void ClearTelegraph()
        {
            if (telegraph == null)
            {
                return;
            }

            Destroy(telegraph);
            telegraph = null;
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
            ClearTelegraph();
            ClearProjectiles();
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

        /// <summary>새 런 시작: 진행 중인 패턴을 취소하고 처음부터 다시 센다.</summary>
        private void OnRunResetRequested()
        {
            scheduler.Reset();
            telegraphed = false;
            ClearVisuals();
            if (body != null)
            {
                body.linearVelocity = Vector2.zero;
            }

            SetBrainActive(true);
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
            subscribedFlow = flow;
        }

        private void UnsubscribeRunReset()
        {
            if (subscribedFlow == null)
            {
                return;
            }

            subscribedFlow.RunResetRequested -= OnRunResetRequested;
            subscribedFlow = null;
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

        private static Sprite SquareSprite()
        {
            if (squareSprite == null)
            {
                var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                texture.SetPixel(0, 0, Color.white);
                texture.Apply();
                squareSprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
                squareSprite.hideFlags = HideFlags.HideAndDontSave;
            }

            return squareSprite;
        }

        private static Sprite CircleSprite()
        {
            if (circleSprite == null)
            {
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                float radius = size * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x + 0.5f - radius;
                        float dy = y + 0.5f - radius;
                        texture.SetPixel(x, y, dx * dx + dy * dy <= radius * radius ? Color.white : Color.clear);
                    }
                }

                texture.Apply();
                circleSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                circleSprite.hideFlags = HideFlags.HideAndDontSave;
            }

            return circleSprite;
        }
    }
}
