using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Combat;
using SoulShift.Enemies;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace SoulShift.EnvironmentAttacks
{
    /// <summary>
    /// 플레이어가 쓰는 일회용 환경 공격 실행기(#423). <see cref="Use"/>를 부르면 화면 안 적 위치에 보스와 같은 모양(BossHazardShape)을
    /// 예고하고, 예고 시간이 지나면 같은 범위 안의 적·보스에게 보스 버전과 같은 피해를 준다(범위 하나마다 각각, 겹치면 중복).
    /// 영혼 균열은 예고 순간 플레이어에서 가장 가까운 적 방향을 가운데로 부채꼴 갈래를 뻗는다.
    /// 대상은 EnemyHealth를 가진 일반 적 4종·잡몹·보스이며, 정신 지배로 아군이 된 잡몹과 플레이어는 피해를 받지 않는다.
    /// 플레이어 상태(육체·영혼)를 읽지 않으므로 양쪽에서 쓸 수 있다. 화면 안에 대상이 없으면 아무것도 하지 않고 false를 돌려준다(슬롯을 소비하지 않게).
    /// 시간은 scaled deltaTime이며 timeScale 0(일시정지·선택창·상점)이면 예고·폭발이 모두 멈춘다.
    /// 범위·피해·개수는 EnvironmentAttackSpec(Inspector)이며 모두 시험값(TBD)이다. 슬롯·입력(C #414)은 <see cref="Use"/>나 <see cref="TryUseHeld"/>만 부르면 된다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerEnvironmentAttack : MonoBehaviour
    {
        /// <summary>예고 오브젝트 이름(테스트·디버그 식별용).</summary>
        public const string TelegraphName = "PlayerEnvAttackTelegraph";

        [Header("종류별 수치 (시험값, TBD)")]
        [SerializeField] private EnvironmentAttackSpec brazierFlame = EnvironmentAttackSpec.Proposal(EnvironmentAttackKind.BrazierFlame);
        [SerializeField] private EnvironmentAttackSpec watcherBeam = EnvironmentAttackSpec.Proposal(EnvironmentAttackKind.WatcherBeam);
        [SerializeField] private EnvironmentAttackSpec soulRift = EnvironmentAttackSpec.Proposal(EnvironmentAttackKind.SoulRift);

        [Header("예고 프리팹 (Art/CombatFeedback/v1/Prefabs). 비우면 자리 표시자 도형을 쓴다.")]
        [SerializeField, Tooltip("원형. 루트 스케일 = 반경 ÷ 1.375")] private GameObject areaTelegraphPrefab;
        [SerializeField, Tooltip("광선·균열. 기본 방향 +Y, X = 폭 ÷ 0.875, Y = 길이 ÷ 3.59")] private GameObject lineTelegraphPrefab;
        [SerializeField] private Color placeholderColor = new Color(1f, 0.25f, 0.1f, 0.35f);
        [SerializeField] private int sortingOrder = 55;

        [Header("대상")]
        [SerializeField, Tooltip("폭발 판정에 쓰는 레이어. 적이 아닌 대상은 EnemyHealth가 없어 어차피 맞지 않는다")] private LayerMask targetLayers = ~0;
        [SerializeField, Tooltip("비우면 Camera.main의 정사영 범위를 읽는다(읽기 전용)")] private Camera viewCamera;
        [SerializeField, Tooltip("영혼 균열이 뻗는 출발점. 비우면 Player 태그 오브젝트, 없으면 화면 중앙")] private Transform origin;

        private sealed class Cast
        {
            public EnvironmentAttackKind Kind;
            public EnvironmentAttackSpec Spec;
            public float Remaining;
            public readonly List<BossHazardShape> Shapes = new List<BossHazardShape>(8);
            public readonly List<GameObject> Telegraphs = new List<GameObject>(8);
        }

        private readonly List<Cast> casts = new List<Cast>(2);
        private readonly List<Vector2> enemyPositions = new List<Vector2>(32);
        private readonly List<Collider2D> overlaps = new List<Collider2D>(32);
        private readonly List<EnemyHealth> victims = new List<EnemyHealth>(16);
        private readonly HashSet<EnemyHealth> seen = new HashSet<EnemyHealth>();
        private Func<float> random01 = DefaultRandom;

        /// <summary>범위 하나가 폭발할 때마다 (종류, 범위, 피해를 준 대상 수)로 불린다.</summary>
        public event Action<EnvironmentAttackKind, BossHazardShape, int> Detonated;

        /// <summary>같은 Component에 둔 보유 규칙 객체. C(#414)가 슬롯과 연결할 때 읽고 쓴다.</summary>
        public EnvironmentAttackHoldings Holdings { get; } = new EnvironmentAttackHoldings();

        /// <summary>아직 폭발하지 않은 사용 횟수(예고 중).</summary>
        public int ActiveCastCount => casts.Count;

        /// <summary>예고 중인 범위 수.</summary>
        public int PendingShapeCount
        {
            get
            {
                var total = 0;
                foreach (var cast in casts) total += cast.Shapes.Count;
                return total;
            }
        }

        public EnvironmentAttackSpec SpecOf(EnvironmentAttackKind kind)
        {
            switch (kind)
            {
                case EnvironmentAttackKind.WatcherBeam: return watcherBeam;
                case EnvironmentAttackKind.SoulRift: return soulRift;
                default: return brazierFlame;
            }
        }

        /// <summary>난수(0 이상 1 이하). 시험에서 고정값을 넣는다. null이면 기본 난수로 되돌린다.</summary>
        public void SetRandomSource(Func<float> source) => random01 = source ?? DefaultRandom;

        public void SetOrigin(Transform value) => origin = value;

        public void SetTelegraphPrefabs(GameObject area, GameObject line)
        {
            areaTelegraphPrefab = area;
            lineTelegraphPrefab = line;
        }

        /// <summary>
        /// 환경 공격을 쓴다. 지금 화면 안 적 위치로 범위를 정해 고정하고 예고를 띄운다. 이미 진행 중이어도 겹쳐 시작한다.
        /// 꺼져 있거나 수치·카메라가 잘못됐거나 화면 안에 대상이 없으면 false(아무것도 만들지 않음).
        /// </summary>
        public bool Use(EnvironmentAttackKind kind)
        {
            if (!isActiveAndEnabled || !EnvironmentAttackRules.IsValidKind(kind)) return false;
            var spec = SpecOf(kind);
            if (spec == null || !spec.IsValid || !EnvironmentAttackRules.TryGetVisibleArea(ResolveCamera(), out var area)) return false;

            CollectOnScreenTargets(area);
            var cast = new Cast { Kind = kind, Spec = spec, Remaining = spec.TelegraphSeconds };
            if (!EnvironmentAttackRules.TryBuildShapes(kind, spec, ResolveOrigin(area), area, enemyPositions, random01, cast.Shapes))
            {
                enemyPositions.Clear();
                return false;
            }

            enemyPositions.Clear();
            foreach (var shape in cast.Shapes) cast.Telegraphs.Add(CreateTelegraph(shape));
            casts.Add(cast);
            return true;
        }

        /// <summary>보유 수량이 있을 때만 쓰고 1개 소비한다. 쓰지 못하면(수량 0·대상 없음 등) 소비하지 않고 false.</summary>
        public bool TryUseHeld(EnvironmentAttackHoldings holdings, EnvironmentAttackKind kind)
        {
            if (holdings == null || holdings.Count(kind) <= 0) return false;
            if (!Use(kind)) return false;
            holdings.TryUse(kind);
            return true;
        }

        /// <summary>진행 중인 모든 예고를 폭발 없이 지운다(새 런·비활성).</summary>
        public void CancelAll()
        {
            foreach (var cast in casts) DestroyTelegraphs(cast);
            casts.Clear();
        }

        /// <summary>시간을 dt초 진행한다. Update가 scaled deltaTime으로 부른다(시험은 직접 불러 결정적으로 확인한다).</summary>
        public void Advance(float dt)
        {
            if (!(dt > 0f) || float.IsInfinity(dt)) return;
            for (var i = casts.Count - 1; i >= 0; i--)
            {
                var cast = casts[i];
                cast.Remaining -= dt;
                if (cast.Remaining > 0f) continue;
                casts.RemoveAt(i);
                DestroyTelegraphs(cast);
                foreach (var shape in cast.Shapes)
                {
                    var hits = Detonate(shape, cast.Spec.Damage);
                    Detonated?.Invoke(cast.Kind, shape, hits);
                }
            }
        }

        private void Update()
        {
            if (casts.Count == 0 || Time.timeScale <= 0f) return;
            Advance(Time.deltaTime);
        }

        private void OnDisable() => CancelAll();

        // ── 대상 ────────────────────────────────────────────────────

        private void CollectOnScreenTargets(Rect area)
        {
            enemyPositions.Clear();
            foreach (var health in Object.FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            {
                if (health == null || !IsEligible(health)) continue;
                Vector2 position = health.transform.position;
                if (area.Contains(position)) enemyPositions.Add(position);
            }
        }

        private static bool IsEligible(EnemyHealth health)
        {
            var status = health.GetComponent<EnemyStatusEffects>();
            return EnvironmentAttackRules.IsEligibleTarget(health.IsAlive, status != null && status.IsAlly);
        }

        private int Detonate(BossHazardShape shape, float damage)
        {
            Physics2D.SyncTransforms();
            var filter = new ContactFilter2D { useTriggers = true, useLayerMask = true, layerMask = targetLayers };
            overlaps.Clear();
            victims.Clear();
            seen.Clear();
            if (shape.Kind == BossHazardKind.Circle)
            {
                Physics2D.OverlapCircle(shape.Center, shape.Radius, filter, overlaps);
            }
            else
            {
                var angle = Mathf.Atan2(shape.Direction.y, shape.Direction.x) * Mathf.Rad2Deg;
                Physics2D.OverlapBox(shape.Center, new Vector2(shape.Length, shape.Width), angle, filter, overlaps);
            }

            foreach (var collider in overlaps)
            {
                if (collider == null) continue;
                var health = collider.GetComponentInParent<EnemyHealth>();
                if (health == null || !seen.Add(health) || !IsEligible(health)) continue;
                victims.Add(health);
            }

            // 피해로 사망·파괴가 일어나도 순회가 깨지지 않게 먼저 모은 뒤 적용한다.
            var info = new DamageInfo(damage, gameObject, ImpactStyle.Heavy);
            var applied = 0;
            foreach (var health in victims)
            {
                if (health != null && health.TryTakeDamage(info)) applied++;
            }

            overlaps.Clear();
            victims.Clear();
            seen.Clear();
            return applied;
        }

        private Camera ResolveCamera() => viewCamera != null ? viewCamera : Camera.main;

        private Vector2 ResolveOrigin(Rect area)
        {
            if (origin != null) return origin.position;
            try
            {
                var player = GameObject.FindWithTag("Player");
                if (player != null) return player.transform.position;
            }
            catch (UnityException)
            {
                // Player 태그가 없는 Scene(시험 등)은 화면 중앙을 쓴다.
            }

            return area.center;
        }

        // ── 예고 ────────────────────────────────────────────────────

        private GameObject CreateTelegraph(BossHazardShape shape)
        {
            var circle = shape.Kind == BossHazardKind.Circle;
            var prefab = circle ? areaTelegraphPrefab : lineTelegraphPrefab;
            GameObject telegraph;
            if (prefab != null)
            {
                // 보스와 같은 프리팹·스케일 계산(BossTelegraphScale)을 쓴다.
                var scale = circle ? BossTelegraphScale.Area(shape.Radius) : BossTelegraphScale.Charge(shape.Width, shape.Length);
                if (scale == Vector2.zero) return null;
                var rotation = circle ? Quaternion.identity : Quaternion.Euler(0f, 0f, BossTelegraphScale.ChargeRotationDegrees(shape.Direction));
                telegraph = Instantiate(prefab, shape.Center, rotation);
                telegraph.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            }
            else
            {
                telegraph = new GameObject();
                telegraph.transform.position = shape.Center;
                var renderer = telegraph.AddComponent<SpriteRenderer>();
                renderer.sprite = EnvironmentAttackPlaceholder.GetSprite(circle);
                renderer.color = placeholderColor;
                renderer.sortingOrder = sortingOrder;
                if (circle)
                {
                    telegraph.transform.localScale = new Vector3(shape.Radius * 2f, shape.Radius * 2f, 1f);
                }
                else
                {
                    telegraph.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(shape.Direction.y, shape.Direction.x) * Mathf.Rad2Deg);
                    telegraph.transform.localScale = new Vector3(shape.Length, shape.Width, 1f);
                }
            }

            telegraph.name = TelegraphName;
            if (gameObject.scene.IsValid() && telegraph.scene != gameObject.scene)
            {
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(telegraph, gameObject.scene);
            }

            return telegraph;
        }

        private static void DestroyTelegraphs(Cast cast)
        {
            foreach (var telegraph in cast.Telegraphs)
            {
                if (telegraph == null) continue;
                telegraph.SetActive(false); // Destroy는 프레임 끝이므로 먼저 꺼서 겹쳐 보이지 않게 한다.
                Object.Destroy(telegraph);
            }

            cast.Telegraphs.Clear();
        }

        private static float DefaultRandom() => Random.value;
    }

    /// <summary>예고 자리 표시자 스프라이트(흰 원·흰 사각형). 아트 예고 프리팹을 연결하면 쓰이지 않는다.</summary>
    internal static class EnvironmentAttackPlaceholder
    {
        private static Sprite circle;
        private static Sprite square;

        internal static Sprite GetSprite(bool round)
        {
            if (round)
            {
                if (circle == null) circle = Build(true);
                return circle;
            }

            if (square == null) square = Build(false);
            return square;
        }

        private static Sprite Build(bool round)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            var center = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var alpha = 1f;
                    if (round)
                    {
                        var distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                        alpha = Mathf.Clamp01(center + 0.5f - distance);
                    }

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
