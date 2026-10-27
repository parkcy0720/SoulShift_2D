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
        [SerializeField] private Sprite projectileSprite;
        [SerializeField] private Color projectileColor = new Color(0.55f, 0.8f, 1f, 1f);
        [SerializeField, Min(0.01f)] private float visualSize = 0.25f;
        [SerializeField] private int sortingOrder = 50;

        private readonly List<Projectile> active = new List<Projectile>(8);
        private readonly Stack<Projectile> pooled = new Stack<Projectile>(8);
        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>(16);
        private readonly List<MonoBehaviour> parentBehaviours = new List<MonoBehaviour>(8);

        private Transform poolRoot;
        private GameFlow subscribedFlow;
        private bool mapBoundsSearched;

        public int ActiveCount => active.Count;

        /// <summary>지금까지 만든 투사체 오브젝트 수. 풀이 재사용되면 오래 플레이해도 늘지 않는다.</summary>
        public int CreatedCount { get; private set; }

        public Vector2 GetActivePosition(int index) => active[index].Transform.position;

        private void OnEnable()
        {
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
            if (active.Count == 0 || PlayerPauseRule.IsGamePaused())
            {
                return;
            }

            Step(Time.deltaTime);
        }

        /// <summary>투사체 한 발을 발사한다. 방향이나 피해가 유효하지 않으면 false.</summary>
        public bool Launch(Vector2 origin, Vector2 direction, DamageInfo damage)
        {
            if (!damage.IsValid || direction.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            var projectile = TakePooled() ?? CreateProjectile();
            projectile.Direction = direction.normalized;
            projectile.Damage = damage;
            projectile.RemainingLifetime = maxLifetime;
            projectile.Transform.position = origin;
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
                float travel = Mathf.Min(frameTravel, Mathf.Min(lifetimeTravel, boundaryTravel));

                if (travel > 0f && TryFindHit(from, projectile.Direction, travel, out var target))
                {
                    target.TryTakeDamage(projectile.Damage);
                    Release(i);
                    continue;
                }

                projectile.RemainingLifetime -= deltaTime;
                bool lifetimeEnded = projectile.RemainingLifetime <= 0f;
                bool reachedBoundary = boundaryTravel <= frameTravel;
                if (lifetimeEnded || reachedBoundary)
                {
                    Release(i);
                    continue;
                }

                projectile.Transform.position = from + projectile.Direction * travel;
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

        private bool TryFindHit(Vector2 from, Vector2 direction, float distance, out IDamageable target)
        {
            target = null;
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
            if (projectileSprite != null)
            {
                var renderer = instance.AddComponent<SpriteRenderer>();
                renderer.sprite = projectileSprite;
                renderer.color = projectileColor;
                renderer.sortingOrder = sortingOrder;
                float spriteWidth = projectileSprite.bounds.size.x;
                if (spriteWidth > 0f)
                {
                    instance.transform.localScale = Vector3.one * (visualSize / spriteWidth);
                }
            }

            CreatedCount++;
            return new Projectile(instance.transform);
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
        }

        private sealed class Projectile
        {
            public Projectile(Transform transform)
            {
                Transform = transform;
            }

            public Transform Transform { get; }
            public Vector2 Direction { get; set; }
            public DamageInfo Damage { get; set; }
            public float RemainingLifetime { get; set; }
        }
    }
}
