using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 적·보스가 기절·둔화·밀쳐내기에 걸려 있는 동안 #190의 상태이상 표시 프리팹을 켜고, 풀리면 끈다.
    /// PlayerStatusIndicator와 같은 방식이다: EnemyStatusEffects의 IsStunned·IsSlowed·IsKnockedBack을 매 프레임 따라가므로
    /// 발생·해제·연장이 그대로 반영되고, 면역으로 거절된 효과는 상태가 생기지 않아 표시도 없다(보스는 둔화만 보인다).
    /// 표시 인스턴스는 처음 필요할 때 한 번 만들어 자식으로 두고 켜고 끄기만 한다. 매 프레임 할당·씬 검색은 없다.
    /// 끄는 때: 사망(시체 포함), 컴포넌트 비활성·풀 반환(OnDisable), 새 런(GameFlow.RunResetRequested).
    /// 크기·높이는 몸(Collider2D 월드 크기) 비례다. 기준 몸 크기(0.85 = 플레이어·기사)에서 플레이어와 같은 값이고,
    /// 루트 배율이 2~3배인 보스는 그만큼 커지고 높아진다. 값은 임시(TBD)이며 아트 크기와 함께 조정될 수 있다.
    /// Enemy_Warrior에 붙이면 모든 변형(마법사·암살자·골렘·잡몹·보스)이 상속한다.
    /// </summary>
    [DefaultExecutionOrder(11000)]
    [RequireComponent(typeof(EnemyStatusEffects), typeof(EnemyHealth))]
    [DisallowMultipleComponent]
    public sealed class EnemyStatusIndicator : MonoBehaviour
    {
        [Header("표시 프리팹 (Art/CombatFeedback/v1/Prefabs)")]
        [SerializeField] private GameObject stunPrefab;
        [SerializeField] private GameObject slowPrefab;
        [SerializeField] private GameObject knockbackPrefab;
        [Tooltip("서리 지대 둔화 때만 머리 위에 천천히 움직이는 눈송이(#430).")]
        [SerializeField] private GameObject snowflakePrefab;

        [Header("기준 몸 크기에서의 위치 (몸 중심 기준, 월드 유닛)")]
        [Tooltip("이 크기(월드 유닛)의 몸에서 아래 값이 그대로 쓰인다. 몸이 커지면 비례해 커진다. 플레이어 충돌체와 같은 0.85.")]
        [SerializeField, Min(0.1f)] private float referenceBodySize = 0.85f;
        [Tooltip("기절 표시 높이(머리 위).")]
        [SerializeField] private float stunHeight = 1.9f;
        [Tooltip("둔화 표시 높이(발 주변이므로 음수).")]
        [SerializeField] private float slowHeight = -0.95f;
        [Tooltip("서리 둔화 눈송이 높이(머리 위). 기절 별보다 조금 낮다.")]
        [SerializeField] private float snowflakeHeight = 1.65f;
        [Tooltip("기절과 눈송이가 함께 보일 때 눈송이를 옆으로 비키는 거리.")]
        [SerializeField, Min(0f)] private float snowflakeSideOffsetWhenStunned = 0.55f;
        [Tooltip("밀쳐내기 표시를 밀려나는 반대쪽으로 얼마나 물려 둘지.")]
        [SerializeField, Min(0f)] private float knockbackTrailOffset = 0.6f;

        [Header("얼림 파란 필터 (#418, 자리 표시자)")]
        [Tooltip("얼려 있는 동안 몸 스프라이트에 곱하는 색조. 에셋(#431)으로 바꾸면 ApplyFreezeTint·ClearFreezeTint만 교체하면 된다. 서리 둔화 눈송이(slow)와 따로 표시되어 둘 다 보인다.")]
        [SerializeField] private Color freezeTint = new Color(0.45f, 0.7f, 1f, 1f);

        [Header("크기")]
        [Tooltip("기준 몸 크기에서 표시 프리팹 크기 배율. 1이면 PNG 그대로(64px = 2유닛).")]
        [SerializeField, Min(0.1f)] private float scale = 1f;
        [Tooltip("몸 Sorting Order보다 얼마나 뒤에 그릴지. 몸 외곽선과 겹치지 않게 2 이상.")]
        [SerializeField, Min(1)] private int sortingBehind = 2;

        private sealed class Marker
        {
            public GameObject Instance;
            public Animator[] Animators;
            public SpriteRenderer[] Renderers;
            public bool Shown;
        }

        private readonly Marker stun = new Marker();
        private readonly Marker slow = new Marker();
        private readonly Marker knockback = new Marker();
        private readonly Marker snowflake = new Marker();
        private EnemyStatusEffects effects;
        private EnemyHealth health;
        private Collider2D body;
        private SpriteRenderer mainRenderer;
        private GameFlow subscribedFlow;
        private int lastKnockbackSerial;
        private bool subscribedToDeath;
        private readonly System.Collections.Generic.List<SpriteRenderer> tinted = new System.Collections.Generic.List<SpriteRenderer>();
        private readonly System.Collections.Generic.List<Color> tintedOriginal = new System.Collections.Generic.List<Color>();
        private bool freezeShown;

        /// <summary>테스트와 점검용: 해당 표시가 지금 켜져 있는지.</summary>
        public bool IsStunShown => stun.Shown;
        public bool IsSlowShown => slow.Shown;
        public bool IsKnockbackShown => knockback.Shown;
        public bool IsSnowflakeShown => snowflake.Shown;

        /// <summary>얼림 파란 필터가 지금 적용 중인지.</summary>
        public bool IsFreezeShown => freezeShown;

        /// <summary>테스트와 점검용: 표시 인스턴스(아직 만들지 않았으면 null).</summary>
        public GameObject StunInstance => stun.Instance;
        public GameObject SlowInstance => slow.Instance;
        public GameObject KnockbackInstance => knockback.Instance;
        public GameObject SnowflakeInstance => snowflake.Instance;

        /// <summary>프리팹을 코드에서 지정한다(테스트·에디터 설치용).</summary>
        public void SetPrefabs(GameObject stunValue, GameObject slowValue, GameObject knockbackValue)
        {
            stunPrefab = stunValue;
            slowPrefab = slowValue;
            knockbackPrefab = knockbackValue;
        }

        /// <summary>서리 둔화 눈송이 프리팹을 코드에서 지정한다(테스트·에디터 설치용).</summary>
        public void SetSnowflakePrefab(GameObject value) => snowflakePrefab = value;

        private void Awake()
        {
            Resolve();
            lastKnockbackSerial = effects.KnockbackSerial;
        }

        private void OnEnable()
        {
            Resolve();
            if (!subscribedToDeath)
            {
                health.Died += OnDied;
                subscribedToDeath = true;
            }

            lastKnockbackSerial = effects.KnockbackSerial;
            SubscribeToFlow();
        }

        private void Start() => SubscribeToFlow(); // GameFlow가 더 늦게 Awake된 Scene 대응

        private void OnDisable()
        {
            if (subscribedToDeath && health != null)
            {
                health.Died -= OnDied;
                subscribedToDeath = false;
            }

            if (subscribedFlow != null)
            {
                subscribedFlow.RunResetRequested -= OnRunResetRequested;
                subscribedFlow = null;
            }

            HideAll();
            ClearFreezeTint();
        }

        private void Resolve()
        {
            if (effects == null) effects = GetComponent<EnemyStatusEffects>();
            if (health == null) health = GetComponent<EnemyHealth>();
            if (body == null) body = GetComponent<Collider2D>();
            // 표시 인스턴스를 만들기 전(Awake)에 찾으므로 표시 스프라이트가 잡히지 않는다.
            if (mainRenderer == null) mainRenderer = GetComponentInChildren<SpriteRenderer>(true);
        }

        private void LateUpdate()
        {
            bool alive = health.IsAlive;
            bool stunned = alive && effects.IsStunned;
            bool slowed = alive && effects.IsSlowed;
            bool knocked = alive && effects.IsKnockedBack;
            bool frosted = alive && effects.IsFrostSlowed;
            bool frozen = alive && effects.IsFrozen;
            if (frozen) ApplyFreezeTint();
            else ClearFreezeTint();
            if (!stunned && !slowed && !knocked && !frosted)
            {
                HideAll();
                lastKnockbackSerial = effects.KnockbackSerial;
                return;
            }

            bool paused = IsGamePaused();
            float factor = BodyFactor();
            var center = transform.position;

            Refresh(stun, stunPrefab, "StatusStun", stunned, center + Vector3.up * (stunHeight * factor), 0f, factor, paused);
            Refresh(slow, slowPrefab, "StatusSlow", slowed, center + Vector3.up * (slowHeight * factor), 0f, factor, paused);
            var snowflakePosition = center + Vector3.up * (snowflakeHeight * factor);
            if (stunned) snowflakePosition += Vector3.right * (snowflakeSideOffsetWhenStunned * factor);
            Refresh(snowflake, snowflakePrefab, "StatusSnowflake", frosted, snowflakePosition, 0f, factor, paused);

            float angle = 0f;
            var position = center;
            if (knocked)
            {
                var velocity = effects.KnockbackVelocity;
                var direction = velocity.sqrMagnitude > 0f ? velocity.normalized : Vector2.right;
                angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                position = center - (Vector3)(direction * (knockbackTrailOffset * factor));
                // 연속으로 밀려나면 처음부터 다시 재생한다.
                if (effects.KnockbackSerial != lastKnockbackSerial && knockback.Shown) Hide(knockback);
            }

            lastKnockbackSerial = effects.KnockbackSerial;
            Refresh(knockback, knockbackPrefab, "StatusKnockback", knocked, position, angle, factor, paused);
        }

        // 몸(충돌체) 월드 크기 ÷ 기준 몸 크기. 충돌체가 없거나 꺼져 있으면 루트 배율을 따른다.
        private float BodyFactor()
        {
            float size = 0f;
            if (body != null && body.enabled)
            {
                var extents = body.bounds.size;
                size = Mathf.Max(extents.x, extents.y);
            }

            if (size <= 0.0001f)
            {
                var lossy = transform.lossyScale;
                return Mathf.Max(Mathf.Abs(lossy.x), Mathf.Abs(lossy.y), 0.1f);
            }

            return size / referenceBodySize;
        }

        private void Refresh(Marker marker, GameObject prefab, string childName, bool visible, Vector3 position, float angle,
            float factor, bool paused)
        {
            if (!visible)
            {
                if (marker.Shown) Hide(marker);
                return;
            }

            if (prefab == null) return;
            if (marker.Instance == null) Create(marker, prefab, childName);
            if (!marker.Shown)
            {
                marker.Instance.SetActive(true);
                marker.Shown = true;
            }

            var instance = marker.Instance.transform;
            instance.position = position;
            instance.rotation = Quaternion.Euler(0f, 0f, angle);
            // 부모(적 루트) 배율을 상쇄해 표시는 몸 크기에만 비례한 월드 크기를 갖는다.
            var lossy = transform.lossyScale;
            float world = scale * factor;
            instance.localScale = new Vector3(world / Mathf.Max(Mathf.Abs(lossy.x), 0.001f),
                world / Mathf.Max(Mathf.Abs(lossy.y), 0.001f), 1f);

            if (mainRenderer != null)
            {
                foreach (var renderer in marker.Renderers)
                {
                    renderer.sortingLayerID = mainRenderer.sortingLayerID;
                    renderer.sortingOrder = mainRenderer.sortingOrder - sortingBehind;
                }
            }

            foreach (var animator in marker.Animators) animator.speed = paused ? 0f : 1f;
        }

        private void Create(Marker marker, GameObject prefab, string childName)
        {
            marker.Instance = Instantiate(prefab, transform);
            marker.Instance.name = childName;
            marker.Animators = marker.Instance.GetComponentsInChildren<Animator>(true);
            marker.Renderers = marker.Instance.GetComponentsInChildren<SpriteRenderer>(true);
            marker.Instance.SetActive(false);
        }

        private static bool IsGamePaused()
        {
            var flow = GameFlow.Instance;
            if (flow != null && !flow.IsPlaying) return true;

            return Time.timeScale <= 0f;
        }

        private static void Hide(Marker marker)
        {
            if (!marker.Shown) return;

            if (marker.Instance != null) marker.Instance.SetActive(false);
            marker.Shown = false;
        }

        // 몸 스프라이트(표시 프리팹 제외)에 색조를 곱한다. 피격 번쩍임 등이 색을 바꿔도 매 프레임 다시 덮는다. 처음 켤 때의 색을 저장해 해제 때 되돌린다.
        private void ApplyFreezeTint()
        {
            if (!freezeShown)
            {
                tinted.Clear();
                tintedOriginal.Clear();
                tintedMaterials.Clear();
                foreach (var renderer in GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (IsMarkerRenderer(renderer)) continue;
                    tinted.Add(renderer);
                    tintedOriginal.Add(renderer.color);
                    tintedMaterials.Add(renderer.sharedMaterial);
                }

                freezeShown = true;
            }

            // 얼리기 필터 에셋(#431, Resources/FrozenSprite)이 있으면 그 머티리얼로 바꾸고 색은 건드리지 않는다(피격 번쩍임 색이 그대로 보임).
            // 없거나 셰이더를 쓸 수 없으면 예전처럼 색조를 곱한다.
            var material = FreezeMaterial;
            for (int i = 0; i < tinted.Count; i++)
            {
                if (tinted[i] == null) continue;
                if (material != null) tinted[i].sharedMaterial = material;
                else tinted[i].color = tintedOriginal[i] * freezeTint;
            }
        }

        public const string FreezeMaterialResource = "FrozenSprite";
        private readonly System.Collections.Generic.List<Material> tintedMaterials = new System.Collections.Generic.List<Material>();
        private static Material freezeMaterial;
        private static bool freezeMaterialLoaded;

        private static Material FreezeMaterial
        {
            get
            {
                if (!freezeMaterialLoaded)
                {
                    freezeMaterialLoaded = true;
                    var loaded = Resources.Load<Material>(FreezeMaterialResource);
                    freezeMaterial = loaded != null && loaded.shader != null && loaded.shader.isSupported ? loaded : null;
                }

                return freezeMaterial;
            }
        }

        // keepForeignColor: 사망 때는 다른 구독자(EnemyLifecycle2D의 사망 회색)가 이미 색을 바꿨을 수 있으니,
        // 지금 색이 우리가 입힌 색조 그대로일 때만 원래 색으로 되돌린다(구독 순서와 상관없이 사망색 유지).
        private void ClearFreezeTint(bool keepForeignColor = false)
        {
            if (!freezeShown) return;

            for (int i = 0; i < tinted.Count; i++)
            {
                if (tinted[i] == null) continue;
                if (i < tintedMaterials.Count && freezeMaterial != null && tinted[i].sharedMaterial == freezeMaterial)
                {
                    // 공포 맵 필터가 남긴 원본이 있으면 저장한 머티리얼의 null 여부와 무관하게 그것을 먼저 쓴다(#659 리뷰).
                    // 같은 프레임에 맵을 나가면 회색 머티리얼이 아직 null이 아니어도 프레임 끝에 삭제 예정이기 때문이다.
                    tinted[i].sharedMaterial = SoulShift.HunterCemetery.FearGrayscaleFilter.TakeRetiredOriginal(tinted[i]) ?? tintedMaterials[i];
                    continue;
                }

                if (keepForeignColor && tinted[i].color != tintedOriginal[i] * freezeTint) continue;
                tinted[i].color = tintedOriginal[i];
            }

            tinted.Clear();
            tintedOriginal.Clear();
            tintedMaterials.Clear();
            freezeShown = false;
        }

        private bool IsMarkerRenderer(SpriteRenderer renderer)
        {
            return IsUnder(stun, renderer) || IsUnder(slow, renderer) || IsUnder(knockback, renderer) || IsUnder(snowflake, renderer);
        }

        private static bool IsUnder(Marker marker, SpriteRenderer renderer)
        {
            return marker.Instance != null && renderer.transform.IsChildOf(marker.Instance.transform);
        }

        private void HideAll()
        {
            Hide(stun);
            Hide(slow);
            Hide(knockback);
            Hide(snowflake);
        }

        private void SubscribeToFlow()
        {
            var flow = GameFlow.Instance;
            if (flow == null || flow == subscribedFlow) return;

            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= OnRunResetRequested;
            subscribedFlow = flow;
            subscribedFlow.RunResetRequested += OnRunResetRequested;
        }

        private void OnDied(EnemyDeathInfo _)
        {
            HideAll();
            ClearFreezeTint(keepForeignColor: true);
        }

        private void OnRunResetRequested()
        {
            effects.ClearAll();
            HideAll();
            ClearFreezeTint();
        }
    }
}
