using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SoulShift.Player
{
    /// <summary>
    /// 죽을 때(플레이어 육체 사망·영혼 시간 만료)와 죽일 때(보스 처치) 2초 슬로우(#705, AD4-21)에 맞춰 화면 효과를 낸다.
    /// 어두운 가장자리(비네트)와 옅은 회색 막(채도 감소 느낌)을 코드로 만든 UI 오버레이로 깐다. 새 아트 에셋은 쓰지 않는다.
    /// 시간은 GameFlow의 슬로우(IsSlowMotionActive)에 맞추되 실제 시간(unscaled)으로 재므로 timeScale에 영향을 주지 않는다.
    /// 일시정지·재시작·결과 화면처럼 GameFlow가 슬로우를 끝내면 효과도 그 자리에서 사라진다.
    /// 사운드는 C가 만든다. 클립 슬롯만 비워 두고 재생 지점(Begin)만 둔다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SlowMotionFx : MonoBehaviour
    {
        public enum Kind { Death, Kill }

        /// <summary>안전 상한. Inspector에서 더 올릴 수 없다(PlayerHurtScreenFlash와 같은 기준).</summary>
        public const float MaxAllowedVignette = 0.6f;
        public const float MaxAllowedTint = 0.3f;

        [Tooltip("끄면 슬로우 화면 효과가 나오지 않는다(설정 화면 연결용). 슬로우 자체는 그대로다.")]
        [SerializeField] private bool fxEnabled = true;
        [Tooltip("효과 길이(실제 초). 슬로우 길이와 같게 둔다.")]
        [SerializeField, Range(0.5f, GameFlow.MaxSlowMotionSeconds)] private float fxSeconds = 2f;
        [SerializeField, Range(0.05f, 0.5f)] private float fadeInSeconds = 0.15f;
        [Tooltip("끝에서 서서히 사라지는 시간. 슬로우가 1배로 돌아오는 마지막 0.3초와 맞춘다.")]
        [SerializeField, Range(0.1f, 1f)] private float fadeOutSeconds = 0.3f;
        [SerializeField, Range(0f, MaxAllowedVignette)] private float vignetteOpacity = 0.5f;
        [SerializeField, Range(0f, MaxAllowedTint)] private float tintOpacity = 0.2f;
        [SerializeField] private Color deathVignetteColor = new Color(0.25f, 0.02f, 0.04f, 1f);
        [SerializeField] private Color killVignetteColor = new Color(0.1f, 0.07f, 0.0f, 1f);
        [SerializeField] private Color tintColor = new Color(0.55f, 0.57f, 0.62f, 1f);
        [SerializeField] private int canvasSortingOrder = 48;

        [Header("사운드(C 제작 예정, 비워 두면 소리 없음)")]
        [SerializeField] private AudioClip deathClip;
        [SerializeField] private AudioClip killClip;
        [SerializeField, Range(0f, 1f)] private float clipVolume = 1f;

        private GameObject overlayRoot;
        private Canvas overlayCanvas;
        private Image vignetteImage;
        private Image tintImage;
        private AudioSource audioSource;
        private Texture2D vignetteTexture;
        private Sprite vignetteSprite;
        private GameFlow flow;
        private PlayerStateController player;
        private Kind kind;
        private float pendingUntil = -1f;
        private float startedAt = -1f;

        /// <summary>현재 씬의 효과(없으면 null). BossKillSlow가 부른다.</summary>
        public static SlowMotionFx Current { get; private set; }

        public int PlayCount { get; private set; }
        public bool IsPlaying => startedAt >= 0f;
        public float CurrentVignetteAlpha => vignetteImage != null && overlayCanvas != null && overlayCanvas.enabled ? vignetteImage.color.a : 0f;
        public float CurrentTintAlpha => tintImage != null && overlayCanvas != null && overlayCanvas.enabled ? tintImage.color.a : 0f;

        /// <summary>시작 후 elapsed초의 효과 세기(0~1). 짧게 나타나고 유지한 뒤 끝에서 서서히 사라진다.</summary>
        public static float IntensityAt(float elapsed, float total, float fadeIn, float fadeOut)
        {
            if (elapsed < 0f || elapsed >= total || total <= 0f) return 0f;
            var rise = fadeIn <= 0f ? 1f : Mathf.Clamp01(elapsed / fadeIn);
            var fall = fadeOut <= 0f ? 1f : Mathf.Clamp01((total - elapsed) / fadeOut);
            return Mathf.Min(rise, fall);
        }

        // 공용 Scene·Player 프리팹을 고치지 않고, 씬이 열릴 때 플레이어에 붙인다(BodyDeathSlowMotion과 같은 방식).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var state in FindObjectsByType<PlayerStateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (state.gameObject.scene == scene && state.GetComponent<SlowMotionFx>() == null)
                    state.gameObject.AddComponent<SlowMotionFx>();
        }

        private void Awake()
        {
            overlayRoot = new GameObject("SlowMotionFx");
            SceneManager.MoveGameObjectToScene(overlayRoot, gameObject.scene);
            overlayCanvas = overlayRoot.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = canvasSortingOrder;
            overlayCanvas.enabled = false;

            tintImage = AddFullScreenImage("Tint", null);
            vignetteImage = AddFullScreenImage("Vignette", BuildVignette());
            audioSource = overlayRoot.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        private Image AddFullScreenImage(string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(overlayRoot.transform, false);
            var image = go.AddComponent<Image>();
            image.raycastTarget = false;
            image.sprite = sprite;
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return image;
        }

        private void OnEnable()
        {
            Current = this;
            player = GetComponent<PlayerStateController>();
            if (player != null) player.BodyDied += OnBodyDied;
            BindFlow();
        }

        private void Start() => BindFlow();

        private void OnDisable()
        {
            if (player != null) player.BodyDied -= OnBodyDied;
            UnbindFlow();
            if (Current == this) Current = null;
            Stop();
        }

        private void OnDestroy()
        {
            if (overlayRoot != null) Destroy(overlayRoot);
            if (vignetteSprite != null) Destroy(vignetteSprite);
            if (vignetteTexture != null) Destroy(vignetteTexture);
        }

        private void BindFlow()
        {
            if (flow != null || GameFlow.Instance == null) return;
            flow = GameFlow.Instance;
            flow.DefeatStarted += OnDefeatStarted;
            flow.RunResetRequested += Stop;
            flow.StateChanged += OnStateChanged;
        }

        private void UnbindFlow()
        {
            if (flow == null) return;
            flow.DefeatStarted -= OnDefeatStarted;
            flow.RunResetRequested -= Stop;
            flow.StateChanged -= OnStateChanged;
            flow = null;
        }

        private void OnBodyDied() => Begin(Kind.Death);

        private void OnDefeatStarted() => Begin(Kind.Death);

        private void OnStateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play) Stop();
        }

        /// <summary>
        /// 슬로우가 시작될 때 부른다. 호출한 프레임에 GameFlow 슬로우가 아직 안 걸렸을 수 있어, 곧(0.25초 안에) 슬로우가 확인되면 시작한다.
        /// 이미 재생 중이면 다시 시작하지 않는다(사망·영혼 만료가 겹쳐도 한 번만). 꺼져 있으면 false.
        /// </summary>
        public bool Begin(Kind which)
        {
            if (!fxEnabled || !isActiveAndEnabled || IsPlaying) return false;
            kind = which;
            pendingUntil = Time.unscaledTime + 0.25f;
            return true;
        }

        private void Update()
        {
            if (flow == null) BindFlow();

            if (pendingUntil >= 0f)
            {
                if (flow != null && flow.IsSlowMotionActive) StartNow();
                else if (Time.unscaledTime >= pendingUntil) pendingUntil = -1f;
                else return;
            }

            if (!IsPlaying) return;

            // GameFlow가 슬로우를 끝냈으면(일시정지·재시작·결과 화면 등) 효과도 끝낸다.
            if (flow == null || !flow.IsSlowMotionActive)
            {
                Stop();
                return;
            }

            var elapsed = Time.unscaledTime - startedAt;
            if (elapsed >= fxSeconds)
            {
                Stop();
                return;
            }

            Draw(IntensityAt(elapsed, fxSeconds, fadeInSeconds, fadeOutSeconds));
        }

        private void StartNow()
        {
            pendingUntil = -1f;
            startedAt = Time.unscaledTime;
            PlayCount++;
            var clip = kind == Kind.Kill ? killClip : deathClip;
            if (clip != null && audioSource != null) audioSource.PlayOneShot(clip, clipVolume);
            Draw(0f);
        }

        private void Draw(float intensity)
        {
            if (intensity <= 0f || vignetteImage == null)
            {
                if (overlayCanvas != null) overlayCanvas.enabled = false;
                return;
            }

            var vignette = kind == Kind.Kill ? killVignetteColor : deathVignetteColor;
            vignette.a = Mathf.Clamp(vignetteOpacity, 0f, MaxAllowedVignette) * intensity;
            vignetteImage.color = vignette;
            var tint = tintColor;
            tint.a = Mathf.Clamp(tintOpacity, 0f, MaxAllowedTint) * intensity;
            tintImage.color = tint;
            overlayCanvas.enabled = true;
        }

        /// <summary>효과를 즉시 끈다. 재시작·일시정지·씬 정리에서 잔존하지 않게 한다.</summary>
        public void Stop()
        {
            startedAt = -1f;
            pendingUntil = -1f;
            if (overlayCanvas != null) overlayCanvas.enabled = false;
        }

        // 가운데는 투명, 가장자리로 갈수록 진해지는 64x64 텍스처.
        private Sprite BuildVignette()
        {
            const int size = 64;
            vignetteTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "SlowMotionVignette",
            };

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = (x + 0.5f) / size * 2f - 1f;
                    var dy = (y + 0.5f) / size * 2f - 1f;
                    var edge = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.3f) / 0.9f);
                    vignetteTexture.SetPixel(x, y, new Color(1f, 1f, 1f, edge * edge));
                }
            }

            vignetteTexture.Apply();
            vignetteSprite = Sprite.Create(vignetteTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f);
            return vignetteSprite;
        }
    }
}
