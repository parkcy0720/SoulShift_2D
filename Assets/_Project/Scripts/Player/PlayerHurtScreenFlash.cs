using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SoulShift.Player
{
    /// <summary>
    /// 플레이어(육체)가 피해를 받을 때 화면 가장자리를 짧게 붉게 물들인다(비네팅). 연출만 하고 HP·게임 시간에는 관여하지 않는다.
    /// 화면 전체를 덮지 않고 가장자리만 칠하며, 빛 번쩍임 안전을 위해 투명도 상한과 최소 간격을 둔다
    /// (PossessionScreenFx와 같은 기준). 히트스톱 중에도 줄어들도록 실제 시간(unscaled)을 쓴다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerHurtScreenFlash : MonoBehaviour
    {
        /// <summary>안전 상한. Inspector에서 더 올릴 수 없다.</summary>
        public const float MaxAllowedOpacity = 0.35f;

        [Tooltip("끄면 붉은 화면 플래시가 나오지 않는다(설정 화면 연결용).")]
        [SerializeField] private bool flashEnabled = true;
        [SerializeField] private Color flashColor = new Color(0.9f, 0.08f, 0.08f, 1f);
        [SerializeField, Range(0f, MaxAllowedOpacity)] private float flashOpacity = 0.3f;
        [SerializeField, Range(0.05f, 0.4f)] private float flashSeconds = 0.18f;
        [Tooltip("연속 피격에서도 이 간격(초)보다 자주 번쩍이지 않는다. 초당 3회를 넘지 않는 값.")]
        [SerializeField, Min(0.34f)] private float flashMinInterval = 0.34f;
        [SerializeField] private int canvasSortingOrder = 49;

        private GameObject overlayRoot;
        private Canvas overlayCanvas;
        private Image overlayImage;
        private Texture2D vignetteTexture;
        private Sprite vignetteSprite;
        private GameFlow flow;
        private float flashRemaining;
        private float lastFlashAt = float.NegativeInfinity;

        public int FlashCount { get; private set; }
        public bool IsFlashing => flashRemaining > 0f;

        public float CurrentOpacity => overlayImage != null && overlayCanvas != null && overlayCanvas.enabled
            ? overlayImage.color.a : 0f;

        /// <summary>남은 시간 비율에 따른 투명도(처음 가장 진하고 선형으로 사라진다). 상한을 넘지 않는다.</summary>
        public static float OpacityAt(float remaining, float duration, float maxOpacity)
        {
            if (remaining <= 0f || duration <= 0f) return 0f;
            var capped = Mathf.Clamp(maxOpacity, 0f, MaxAllowedOpacity);
            return capped * Mathf.Clamp01(remaining / duration);
        }

        private void Awake()
        {
            overlayRoot = new GameObject("PlayerHurtScreenFlash");
            SceneManager.MoveGameObjectToScene(overlayRoot, gameObject.scene);
            overlayCanvas = overlayRoot.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = canvasSortingOrder;
            overlayCanvas.enabled = false;

            var imageObject = new GameObject("Vignette");
            imageObject.transform.SetParent(overlayRoot.transform, false);
            overlayImage = imageObject.AddComponent<Image>();
            overlayImage.raycastTarget = false;
            overlayImage.sprite = BuildVignette();
            var rect = overlayImage.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void OnEnable() => BindFlow();

        private void Start() => BindFlow();

        private void BindFlow()
        {
            if (flow != null || GameFlow.Instance == null) return;
            flow = GameFlow.Instance;
            flow.StateChanged += OnStateChanged;
            flow.RunResetRequested += ClearFlash;
        }

        private void OnDisable() => ClearFlash();

        private void OnDestroy()
        {
            if (flow != null)
            {
                flow.StateChanged -= OnStateChanged;
                flow.RunResetRequested -= ClearFlash;
            }

            if (overlayRoot != null) Destroy(overlayRoot);
            if (vignetteSprite != null) Destroy(vignetteSprite);
            if (vignetteTexture != null) Destroy(vignetteTexture);
        }

        /// <summary>피해를 받았을 때 호출한다. 꺼져 있거나 너무 자주 불리면 무시하고, 번쩍였으면 true.</summary>
        public bool Flash()
        {
            if (!flashEnabled || flashOpacity <= 0f || !isActiveAndEnabled) return false;
            if (flow != null && !flow.IsPlaying) return false;
            if (Time.unscaledTime - lastFlashAt < flashMinInterval) return false;

            lastFlashAt = Time.unscaledTime;
            flashRemaining = flashSeconds;
            FlashCount++;
            Draw();
            return true;
        }

        private void LateUpdate()
        {
            if (flashRemaining <= 0f) return;
            flashRemaining -= Time.unscaledDeltaTime;
            if (flashRemaining <= 0f)
            {
                ClearFlash();
                return;
            }

            Draw();
        }

        private void Draw()
        {
            var opacity = OpacityAt(flashRemaining, flashSeconds, flashOpacity);
            if (opacity <= 0f || overlayImage == null)
            {
                if (overlayCanvas != null) overlayCanvas.enabled = false;
                return;
            }

            var color = flashColor;
            color.a = opacity;
            overlayImage.color = color;
            overlayCanvas.enabled = true;
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play) ClearFlash();
        }

        private void ClearFlash()
        {
            flashRemaining = 0f;
            if (overlayCanvas != null) overlayCanvas.enabled = false;
        }

        // 가운데는 투명, 가장자리로 갈수록 진해지는 64x64 텍스처. 화면에 늘려 그린다.
        private Sprite BuildVignette()
        {
            const int size = 64;
            vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "HurtVignette",
            };

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x + 0.5f) / size * 2f - 1f;
                    var dy = (y + 0.5f) / size * 2f - 1f;
                    var edge = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.45f) / 0.85f);
                    vignetteTexture.SetPixel(x, y, new Color(1f, 1f, 1f, edge * edge));
                }
            }

            vignetteTexture.Apply();
            vignetteSprite = Sprite.Create(vignetteTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f);
            return vignetteSprite;
        }
    }
}
