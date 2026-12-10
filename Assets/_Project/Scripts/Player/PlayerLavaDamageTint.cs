using SoulShift.Core;
using SoulShift.WardenLava;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SoulShift.Player
{
    /// <summary>실제 용암 HP 피해 알림마다 캐릭터 그림과 화면 전체에 짧은 반투명 빨간 필터를 겹친다.</summary>
    [DefaultExecutionOrder(12000)]
    [RequireComponent(typeof(PlayerStateController), typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class PlayerLavaDamageTint : MonoBehaviour
    {
        /// <summary>화면 필터 투명도 상한(빛 번쩍임 안전). Inspector에서 더 올릴 수 없다.</summary>
        public const float MaxScreenOpacity = 0.35f;

        [SerializeField] private bool tintEnabled = true;
        [SerializeField] private Color tintColor = new Color(1f, 0.06f, 0.04f, 0.65f);
        [SerializeField, Range(.05f, .5f)] private float tintSeconds = .25f;
        [SerializeField] private Material tintMaterial;
        [SerializeField, Min(1)] private int sortingInFront = 10;

        [Header("화면 전체 빨간 필터 (#787, 임시값)")]
        [SerializeField] private bool screenFilterEnabled = true;
        [SerializeField] private Color screenColor = new Color(0.9f, 0.06f, 0.04f, 1f);
        [SerializeField, Range(0f, MaxScreenOpacity)] private float screenOpacity = 0.22f;
        [SerializeField, Range(.05f, .8f)] private float screenSeconds = .35f;
        [SerializeField] private int screenSortingOrder = 48;

        [Header("화면 가장자리 불길 (#787, 임시값)")]
        [SerializeField] private bool screenFireEnabled = true;
        [SerializeField, Range(0f, 1f)] private float fireOpacity = .85f;
        [Tooltip("피해 주기(1초)에 가깝게 두면 용암에 서 있는 동안 계속 타오르는 것처럼 보인다.")]
        [SerializeField, Range(.1f, 1.5f)] private float fireSeconds = .9f;
        [Tooltip("불길 그림을 초당 몇 번 다시 그릴지. 낮을수록 가볍고 픽셀 애니메이션처럼 끊겨 보인다.")]
        [SerializeField, Range(8f, 60f)] private float fireFramesPerSecond = 15f;

        private PlayerStateController state;
        private SpriteRenderer source;
        private SpriteRenderer overlay;
        private WardenLavaMap map;
        private float remaining;
        private float screenRemaining;
        private Canvas screenCanvas;
        private Image screenImage;
        private float fireRemaining;
        private RawImage fireImage;
        private Texture2D fireTexture;
        private Color32[] firePixels;
        private float nextFirePaintTime;

        public bool IsTintShown => overlay != null && overlay.enabled;
        public float CurrentOpacity => IsTintShown ? overlay.color.a : 0f;
        public int FlashCount { get; private set; }
        public bool IsScreenFilterShown => screenCanvas != null && screenCanvas.enabled;
        public float ScreenOpacity => IsScreenFilterShown ? screenImage.color.a : 0f;
        public bool IsScreenFireShown => IsScreenFilterShown && fireImage.enabled;
        public int FirePaintCount { get; private set; }

        private void Awake()
        {
            state = GetComponent<PlayerStateController>();
            source = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            state.FormChanged += OnFormChanged;
            BindMap();
        }

        private void BindMap()
        {
            if (map != null && map.isActiveAndEnabled) return;
            // 맵이 꺼졌거나 다른 맵으로 바뀌면 옛 구독을 풀고 활성 맵을 다시 찾는다(표시기와 같은 기준).
            if (map != null) { map.PlayerDamagedByLava -= OnLavaDamage; map = null; }
            map = WardenLavaMap.Active;
            if (map != null) map.PlayerDamagedByLava += OnLavaDamage;
        }

        private void OnLavaDamage(PlayerStateController target)
        {
            if (target != state || !tintEnabled || !isActiveAndEnabled || state.Form != PlayerForm.Body ||
                state.IsGameOverRequested || state.IsShielded || IsStopped()) return;
            remaining = tintSeconds;
            screenRemaining = screenSeconds;
            fireRemaining = fireSeconds;
            FlashCount++;
            Draw();
            DrawScreen();
        }

        private void LateUpdate()
        {
            BindMap();
            if (!tintEnabled || state.Form != PlayerForm.Body || state.IsGameOverRequested ||
                state.IsShielded || IsStopped()) { ClearTint(); return; }
            Draw();
            DrawScreen();
            remaining = Mathf.Max(0f, remaining - Time.deltaTime);
            screenRemaining = Mathf.Max(0f, screenRemaining - Time.deltaTime);
            fireRemaining = Mathf.Max(0f, fireRemaining - Time.deltaTime);
        }

        // 피해 직후의 히트스톱(timeScale 0)은 정지로 보지 않는다. 그렇지 않으면 필터가 뜨자마자 지워진다.
        private static bool IsStopped()
        {
            var flow = GameFlow.Instance;
            if (flow != null && flow.IsPlaying && flow.IsHitStopActive) return false;
            return PlayerPauseRule.IsPresentationPaused();
        }

        private void DrawScreen()
        {
            var burning = screenFireEnabled && fireRemaining > 0f;
            if (!screenFilterEnabled || (screenRemaining <= 0f && !burning))
            {
                if (screenCanvas != null) screenCanvas.enabled = false;
                return;
            }
            if (screenCanvas == null) BuildScreen();
            var color = screenColor;
            color.a = Mathf.Min(screenOpacity, MaxScreenOpacity) *
                Mathf.Clamp01(screenRemaining / Mathf.Max(screenSeconds, .001f));
            screenImage.color = color;
            screenCanvas.enabled = true;
            fireImage.enabled = burning;
            if (!burning) { nextFirePaintTime = 0f; return; }
            // 160×90 노이즈 계산과 텍스처 업로드는 정해진 간격으로만 한다. 투명도는 매 프레임 갱신한다.
            if (Time.time >= nextFirePaintTime)
            {
                nextFirePaintTime = Time.time + 1f / Mathf.Max(1f, fireFramesPerSecond);
                LavaScreenFire.Paint(firePixels, Time.time);
                fireTexture.SetPixels32(firePixels);
                fireTexture.Apply(false);
                FirePaintCount++;
            }
            // 앞 절반은 진하게 타오르고 뒤 절반에서 사그라든다.
            fireImage.color = new Color(1f, 1f, 1f,
                fireOpacity * Mathf.Clamp01(fireRemaining / Mathf.Max(fireSeconds * .5f, .001f)));
        }

        // 플레이어 위치·크기에 끌려가지 않게 씬 루트에 만든다. 입력은 막지 않는다.
        private void BuildScreen()
        {
            var root = new GameObject("LavaDamageScreenFilter");
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            screenCanvas = root.AddComponent<Canvas>();
            screenCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            screenCanvas.sortingOrder = screenSortingOrder;
            screenImage = new GameObject("Fill").AddComponent<Image>();
            screenImage.transform.SetParent(root.transform, false);
            screenImage.raycastTarget = false;
            Stretch(screenImage.rectTransform);

            fireTexture = new Texture2D(LavaScreenFire.Width, LavaScreenFire.Height, TextureFormat.RGBA32, false)
            { name = "LavaScreenFire", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            firePixels = new Color32[LavaScreenFire.Width * LavaScreenFire.Height];
            fireImage = new GameObject("Fire").AddComponent<RawImage>();
            fireImage.transform.SetParent(root.transform, false);
            fireImage.raycastTarget = false;
            fireImage.texture = fireTexture;
            Stretch(fireImage.rectTransform);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void Draw()
        {
            if (remaining <= 0f || !source.enabled || source.sprite == null)
            {
                if (overlay != null) overlay.enabled = false;
                return;
            }
            if (overlay == null)
            {
                overlay = new GameObject("LavaDamageTint").AddComponent<SpriteRenderer>();
                overlay.transform.SetParent(transform, false);
                overlay.sharedMaterial = tintMaterial != null ? tintMaterial : Resources.Load<Material>("CombatImpact/ImpactSilhouette");
                if (overlay.sharedMaterial == null) overlay.sharedMaterial = source.sharedMaterial;
            }
            overlay.sprite = source.sprite;
            overlay.flipX = source.flipX;
            overlay.flipY = source.flipY;
            overlay.maskInteraction = source.maskInteraction;
            overlay.sortingLayerID = source.sortingLayerID;
            overlay.sortingOrder = source.sortingOrder + sortingInFront;
            var color = tintColor;
            color.a *= Mathf.Clamp01(remaining / Mathf.Max(tintSeconds, .001f)) * source.color.a;
            overlay.color = color;
            overlay.enabled = true;
        }

        private void OnFormChanged(PlayerForm _) => ClearTint();

        private void ClearTint()
        {
            remaining = screenRemaining = fireRemaining = 0f;
            nextFirePaintTime = 0f;
            if (overlay != null) overlay.enabled = false;
            if (screenCanvas != null) screenCanvas.enabled = false;
        }

        private void OnDestroy()
        {
            if (screenCanvas != null) Destroy(screenCanvas.gameObject);
            if (fireTexture != null) Destroy(fireTexture);
        }

        private void OnDisable()
        {
            state.FormChanged -= OnFormChanged;
            if (map != null) map.PlayerDamagedByLava -= OnLavaDamage;
            map = null;
            ClearTint();
        }
    }
}
