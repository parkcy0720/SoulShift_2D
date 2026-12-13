using System;
using System.Collections.Generic;
using SoulShift.Combat;
using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 플레이어 기본 공격 투사체를 발사하고 이동·명중·제거를 처리한다.
    /// 투사체는 풀에서 재사용하며, 일반 장애물은 무시하고 맵 경계 밖으로 나가면 제거한다(01_GAME_SPEC §5).
    /// 일시정지 중에는 움직이지 않고, 새 런 시작(GameFlow.RunResetRequested) 때 남은 투사체를 모두 정리한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerProjectileLauncher : MonoBehaviour
    {
        [Header("투사체 (기획서 수치 없음: 팀 합의 전 임시값)")]
        [Tooltip("초당 이동 거리(유닛)")]
        [SerializeField, Min(0.01f)] private float projectileSpeed = 8f;

        [Tooltip("발사 후 이 시간(초)이 지나면 명중하지 않아도 제거한다")]
        [SerializeField, Min(0.01f)] private float maxLifetime = 1f;

        [Tooltip("명중 판정 반지름(유닛)")]
        [SerializeField, Min(0.01f)] private float hitRadius = 0.15f;

        [SerializeField] private LayerMask targetLayers = ~0;

        [Tooltip("비우면 Scene에서 찾는다. 없으면 경계 검사 없이 수명으로만 제거한다.")]
        [SerializeField] private MapBounds mapBounds;

        [Header("표시")]
        [Tooltip("방향 시트를 쓰지 않을 때(비어 있거나 칸 수가 맞지 않을 때) 쓰는 한 장짜리 스프라이트")]
        [SerializeField] private Sprite projectileSprite;

        [Tooltip("이동 방향별 스프라이트(행 우선: 행 0~7 = S,SW,W,NW,N,NE,E,SE, 행마다 directionFrameCount칸). 비우면 projectileSprite 한 장을 쓴다.")]
        [SerializeField] private Sprite[] directionalSprites;
        [SerializeField, Min(1)] private int directionFrameCount = 4;

        [Tooltip("방향 시트의 프레임 순환 속도(프레임/초). 임시값(TBD)")]
        [SerializeField, Min(0.01f)] private float frameRate = 12f;
        [SerializeField] private Color projectileColor = new Color(0.55f, 0.8f, 1f, 1f);
        [SerializeField, Min(0.01f)] private float visualSize = 0.25f;
        [Tooltip("암살자 표창의 표시 너비(유닛). 명중 판정에는 영향을 주지 않는다. 필드 이름을 바꿔 씬에 저장된 예전 값(0.5)을 쓰지 않는다.")]
        [SerializeField, Min(0.01f)] private float shurikenDisplaySize = 0.8f;
        [SerializeField] private int sortingOrder = 50;

        private readonly List<Projectile> active = new List<Projectile>(8);
        private readonly Stack<Projectile> pooled = new Stack<Projectile>(8);
        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(16);
        private readonly List<MonoBehaviour> parentBehaviours = new List<MonoBehaviour>(8);
        private readonly List<Vector2> endedPositions = new List<Vector2>(8);
        private bool dispatching;

        private Transform poolRoot;
        private GameFlow subscribedFlow;
        private bool mapBoundsSearched;
        private PlayerStateController player;
        private Sprite shurikenSprite;

        /// <summary>
        /// 투사체가 사라진 위치를 알린다. 적중, 수명 종료, 맵 경계 제거 세 경우 모두 투사체당 1회 발행한다.
        /// 런 초기화·비활성화로 정리될 때는 발행하지 않는다. 구독자가 없어도 안전하다.
        /// 한 번의 Step에서 끝난 투사체의 이벤트는 순회가 모두 끝난 뒤 이어서 발행하므로,
        /// 구독자가 콜백 안에서 ClearAll·Launch·구독 해제를 해도 안전하다(그 Step에서 끝난 투사체의 이벤트는 ClearAll 뒤에도 전달된다).
        /// </summary>
        public event Action<Vector2> ProjectileHit;

        public const int DirectionRowCount = 8;

        private float sheetScale;

        public int ActiveCount => active.Count;

        /// <summary>
        /// 이동 방향에 맞는 시트 행(0~7 = S,SW,W,NW,N,NE,E,SE)을 고른다.
        /// 각 방향은 중심각 ±22.5도를 맡고, 경계각은 시계 방향(S→SW→W) 쪽 행에 속한다.
        /// </summary>
        public static int DirectionRow(Vector2 direction)
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            int row = Mathf.FloorToInt((-90f - angle) / 45f + 0.5f + 1e-4f) % DirectionRowCount;
            return row < 0 ? row + DirectionRowCount : row;
        }

        private bool UsesDirectionalSheet =>
            directionalSprites != null && directionFrameCount > 0
            && directionalSprites.Length == DirectionRowCount * directionFrameCount;

        private Sprite SheetSprite(int row, int frame)
        {
            var sprite = directionalSprites[row * directionFrameCount + frame % directionFrameCount];
            return sprite != null ? sprite : projectileSprite;
        }

        /// <summary>지금까지 만든 투사체 오브젝트 수. 풀이 재사용되면 오래 플레이해도 늘지 않는다.</summary>
        public int CreatedCount { get; private set; }

        public Vector2 GetActivePosition(int index) => active[index].Transform.position;

        private void OnEnable()
        {
            player = GetComponentInParent<PlayerStateController>();
            SubscribeRunReset();
        }

        private void Start()
        {
            SubscribeRunReset();
        }

        private void OnDisable()
        {
            UnsubscribeRunReset();
            ClearAll();
        }

        private void OnDestroy()
        {
            UnsubscribeRunReset();
            if (poolRoot == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(poolRoot.gameObject);
            }
            else
            {
                DestroyImmediate(poolRoot.gameObject);
            }
        }

        private void Update()
        {
            if (active.Count == 0 || (player != null && player.IsAttackSuspended) || PlayerPauseRule.IsPlayerControlLocked())
            {
                return;
            }

            Step(Time.deltaTime);
        }

        /// <summary>투사체 한 발을 발사한다. 방향이나 피해가 유효하지 않으면 false.</summary>
        public bool Launch(Vector2 origin, Vector2 direction, DamageInfo damage) =>
            Launch(origin, direction, damage, null, 0f);

        /// <summary>maxDistance(유닛) 만큼 날아가면 명중하지 않아도 그 자리에서 사라진다(소멸 이펙트 없음). 0 이하면 거리 제한 없음(수명·경계만).</summary>
        public bool Launch(Vector2 origin, Vector2 direction, DamageInfo damage, float maxDistance) =>
            Launch(origin, direction, damage, null, maxDistance);

        internal bool LaunchShuriken(Vector2 origin, Vector2 direction, DamageInfo damage, float maxDistance = 0f)
        {
            if (shurikenSprite == null)
                shurikenSprite = Resources.Load<Sprite>("Assassin_Shuriken");

            return Launch(origin, direction, damage, shurikenSprite, maxDistance);
        }

        private bool Launch(Vector2 origin, Vector2 direction, DamageInfo damage, Sprite spinningSprite, float maxDistance)
        {
            if ((player != null && player.IsAttackSuspended) ||
                !damage.IsValid || direction.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            var projectile = TakePooled() ?? CreateProjectile();
            projectile.Direction = direction.normalized;
            projectile.Damage = damage;
            projectile.RemainingLifetime = maxLifetime;
            projectile.RemainingDistance = maxDistance > 0f ? maxDistance : float.PositiveInfinity;
            projectile.Transform.position = origin;
            projectile.Age = 0f;
            projectile.SpinningSprite = spinningSprite;
            ConfigureVisual(projectile);
            ApplySprite(projectile);
            projectile.Transform.gameObject.SetActive(true);
            active.Add(projectile);
            return true;
        }

        /// <summary>날아가는 투사체를 모두 풀로 돌린다.</summary>
        public void ClearAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Release(i);
            }
        }

        /// <summary>모든 투사체를 deltaTime만큼 진행한다. 정지 판정은 호출하는 쪽(Update)이 한다.</summary>
        public void Step(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            ResolveMapBounds();
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var projectile = active[i];
                var from = (Vector2)projectile.Transform.position;

                // 이번 프레임에 실제로 날아갈 수 있는 구간만 명중을 검사한다.
                // 수명이 다하거나 경계에 닿는 지점 너머의 대상은 맞히지 않고, 그 구간 안의 대상은 그대로 맞힌다.
                float frameTravel = projectileSpeed * deltaTime;
                float lifetimeTravel = Mathf.Max(0f, projectile.RemainingLifetime) * projectileSpeed;
                float boundaryTravel = DistanceToBoundary(from, projectile.Direction);
                float travel = Mathf.Min(frameTravel, Mathf.Min(lifetimeTravel, Mathf.Min(boundaryTravel, projectile.RemainingDistance)));

                if (travel > 0f && TryFindHit(from, projectile.Direction, travel, out var target, out float hitDistance))
                {
                    target.TryTakeDamage(projectile.Damage);
                    // 피해 처리 중 ClearAll 등으로 목록이 바뀌었으면 이 투사체는 이미 정리된 것이다.
                    if (i < active.Count && active[i] == projectile)
                    {
                        Release(i);
                        endedPositions.Add(from + projectile.Direction * hitDistance);
                    }

                    continue;
                }

                projectile.RemainingLifetime -= deltaTime;
                bool lifetimeEnded = projectile.RemainingLifetime <= 0f;
                bool reachedBoundary = boundaryTravel <= frameTravel;
                if (lifetimeEnded || reachedBoundary)
                {
                    Release(i);
                    endedPositions.Add(from + projectile.Direction * travel);
                    continue;
                }

                projectile.Transform.position = from + projectile.Direction * travel;
                projectile.RemainingDistance -= travel;
                // 사거리를 다 날았으면 명중 없이 그 자리에서 사라진다(소멸 이펙트 없음).
                if (projectile.RemainingDistance <= 0.0001f)
                {
                    Release(i);
                    continue;
                }

                projectile.Age += deltaTime;
                ApplySprite(projectile);
            }

            DispatchEnded();
        }

        /// <summary>
        /// 순회가 끝난 뒤 모아 둔 소멸 위치를 알린다. 구독자가 ClearAll·Launch·구독 해제를 해도 순회 중인 목록은 건드리지 않는다.
        /// 콜백 안에서 Step이 다시 불려도 이 목록은 바깥 호출이 이어서 처리한다.
        /// </summary>
        private void DispatchEnded()
        {
            if (dispatching)
            {
                return;
            }

            dispatching = true;
            try
            {
                for (int i = 0; i < endedPositions.Count; i++)
                {
                    ProjectileHit?.Invoke(endedPositions[i]);
                }
            }
            finally
            {
                endedPositions.Clear();
                dispatching = false;
            }
        }

        /// <summary>이동 방향으로 이동 가능 범위 끝까지 남은 거리. 경계 정보가 없으면 제한이 없다.</summary>
        private float DistanceToBoundary(Vector2 from, Vector2 direction)
        {
            if (mapBounds == null)
            {
                return float.MaxValue;
            }

            var area = mapBounds.PlayableArea;
            if (from.x < area.xMin || from.x > area.xMax || from.y < area.yMin || from.y > area.yMax)
            {
                return 0f;
            }

            float distanceX = AxisDistance(from.x, direction.x, area.xMin, area.xMax);
            float distanceY = AxisDistance(from.y, direction.y, area.yMin, area.yMax);
            return Mathf.Min(distanceX, distanceY);
        }

        private static float AxisDistance(float position, float direction, float min, float max)
        {
            if (direction > 0f)
            {
                return (max - position) / direction;
            }

            return direction < 0f ? (min - position) / direction : float.MaxValue;
        }

        private bool TryFindHit(Vector2 from, Vector2 direction, float distance, out IDamageable target, out float distanceToTarget)
        {
            target = null;
            distanceToTarget = 0f;
            var filter = new ContactFilter2D
            {
                useTriggers = true,
                useLayerMask = true,
                layerMask = targetLayers
            };

            Physics2D.CircleCast(from, hitRadius, direction, filter, hits, distance);
            float nearest = float.MaxValue;
            for (int i = 0; i < hits.Count; i++)
            {
                var collider = hits[i].collider;
                if (collider == null || collider.transform == transform || collider.transform.IsChildOf(transform)
                    || hits[i].distance >= nearest
                    || !TryResolveDamageable(collider, out var damageable) || !damageable.IsAlive)
                {
                    continue;
                }

                nearest = hits[i].distance;
                distanceToTarget = nearest;
                target = damageable;
            }

            hits.Clear();
            return target != null;
        }

        private bool TryResolveDamageable(Collider2D collider, out IDamageable damageable)
        {
            if (collider.TryGetComponent(out damageable))
            {
                return true;
            }

            parentBehaviours.Clear();
            collider.GetComponentsInParent(true, parentBehaviours);
            for (int i = 0; i < parentBehaviours.Count; i++)
            {
                if (parentBehaviours[i] is IDamageable parentDamageable)
                {
                    damageable = parentDamageable;
                    parentBehaviours.Clear();
                    return true;
                }
            }

            parentBehaviours.Clear();
            damageable = null;
            return false;
        }

        private void Release(int activeIndex)
        {
            var projectile = active[activeIndex];
            active.RemoveAt(activeIndex);
            if (projectile.Transform == null)
            {
                return;
            }

            projectile.Transform.gameObject.SetActive(false);
            pooled.Push(projectile);
        }

        private void ApplySprite(Projectile projectile)
        {
            if (projectile.SpinningSprite != null)
            {
                projectile.Transform.localRotation = Quaternion.Euler(0f, 0f, -720f * projectile.Age);
                return;
            }

            if (!UsesDirectionalSheet)
                return;

            int frame = Mathf.FloorToInt(projectile.Age * frameRate);
            projectile.Renderer.sprite = SheetSprite(DirectionRow(projectile.Direction), frame);
        }

        private void ConfigureVisual(Projectile projectile)
        {
            // 풀에서 다른 육체가 쓰던 투사체를 꺼내도 이전 색·배율·회전이 남지 않는다.
            var sprite = projectile.SpinningSprite;
            bool useSheet = sprite == null && UsesDirectionalSheet;
            projectile.Renderer.sprite = sprite != null ? sprite : projectileSprite;
            projectile.Renderer.color = sprite != null || useSheet ? Color.white : projectileColor;
            projectile.Transform.localRotation = Quaternion.identity;

            float width = projectile.Renderer.sprite != null ? projectile.Renderer.sprite.bounds.size.x : 0f;
            float displayWidth = sprite != null ? shurikenDisplaySize : visualSize;
            float scale = useSheet ? ResolveSheetScale() : width > 0f ? displayWidth / width : 1f;
            projectile.Transform.localScale = Vector3.one * scale;
        }

        /// <summary>시트 전체에서 가장 긴 변이 visualSize가 되도록 배율을 정한다(칸마다 크기가 달라도 방향이 바뀔 때 크기가 튀지 않는다).</summary>
        private float ResolveSheetScale()
        {
            if (sheetScale > 0f)
            {
                return sheetScale;
            }

            float extent = 0f;
            for (int i = 0; i < directionalSprites.Length; i++)
            {
                if (directionalSprites[i] != null)
                {
                    var size = directionalSprites[i].bounds.size;
                    extent = Mathf.Max(extent, size.x, size.y);
                }
            }

            sheetScale = extent > 0f ? visualSize / extent : 1f;
            return sheetScale;
        }

        private Projectile TakePooled()
        {
            // Scene 전환 등으로 파괴된 오브젝트는 버리고 살아 있는 것만 재사용한다.
            while (pooled.Count > 0)
            {
                var projectile = pooled.Pop();
                if (projectile.Transform != null)
                {
                    return projectile;
                }
            }

            return null;
        }

        private Projectile CreateProjectile()
        {
            if (poolRoot == null)
            {
                // 플레이어를 따라 움직이지 않도록 Scene 최상위에 둔다.
                var root = new GameObject("PlayerProjectiles");
                if (gameObject.scene.IsValid())
                {
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
                }

                poolRoot = root.transform;
            }

            var instance = new GameObject("PlayerProjectile");
            instance.SetActive(false);
            instance.transform.SetParent(poolRoot, false);
            var renderer = instance.AddComponent<SpriteRenderer>();
            renderer.sortingOrder = sortingOrder;

            CreatedCount++;
            return new Projectile(instance.transform, renderer);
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

        private void SubscribeRunReset()
        {
            var flow = GameFlow.Instance;
            if (flow == null || flow == subscribedFlow)
            {
                return;
            }

            UnsubscribeRunReset();
            flow.RunResetRequested += ClearAll;
            subscribedFlow = flow;
        }

        private void UnsubscribeRunReset()
        {
            if (subscribedFlow == null)
            {
                return;
            }

            subscribedFlow.RunResetRequested -= ClearAll;
            subscribedFlow = null;
        }

        private void OnValidate()
        {
            projectileSpeed = Mathf.Max(0.01f, projectileSpeed);
            maxLifetime = Mathf.Max(0.01f, maxLifetime);
            hitRadius = Mathf.Max(0.01f, hitRadius);
            visualSize = Mathf.Max(0.01f, visualSize);
            shurikenDisplaySize = Mathf.Max(0.01f, shurikenDisplaySize);
            directionFrameCount = Mathf.Max(1, directionFrameCount);
            frameRate = Mathf.Max(0.01f, frameRate);
            sheetScale = 0f;
        }

        private sealed class Projectile
        {
            public Projectile(Transform transform, SpriteRenderer renderer)
            {
                Transform = transform;
                Renderer = renderer;
            }

            public SpriteRenderer Renderer { get; }
            public Sprite SpinningSprite { get; set; }
            public float Age { get; set; }

            public Transform Transform { get; }
            public Vector2 Direction { get; set; }
            public DamageInfo Damage { get; set; }
            public float RemainingLifetime { get; set; }
            public float RemainingDistance { get; set; } = float.PositiveInfinity;
        }
    }
}
