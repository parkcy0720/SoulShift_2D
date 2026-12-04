using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SoulShift.Player
{
    /// <summary>
    /// 죽을 때(영혼 시간 만료·최종 사망)와 죽일 때(보스 처치) 2초 슬로우(#705, AD4-21)에 맞춰 화면 효과를 낸다.
    /// 중앙은 투명하게 유지하고 색 비네트와 시작 순간 한 번의 가장자리 빛을 코드로 만든다. 새 아트 에셋은 쓰지 않는다.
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
        public const float MaxAllowedEdgeGlow = 0.3f;
        public const float MaxPulseSeconds = 1f;
        public const float MinPulseSeconds = 0.35f;
        public const float MinPulseInterval = 1f;
        public const float MinAllowedSlowPitch = 0.3f;
        public const float MaxAllowedSlowPitch = 1f;
        public const float DefaultSlowPitch = 0.5f;

        [Tooltip("끄면 슬로우 화면 효과가 나오지 않는다(설정 화면 연결용). 슬로우 자체는 그대로다.")]
        [SerializeField] private bool fxEnabled = true;
        [Tooltip("효과 길이(실제 초). 슬로우 길이와 같게 둔다.")]
        [SerializeField, Range(0.5f, GameFlow.MaxSlowMotionSeconds)] private float fxSeconds = 2f;
        [SerializeField, Range(0.05f, 0.5f)] private float fadeInSeconds = 0.15f;
        [Tooltip("끝에서 서서히 사라지는 시간. 슬로우가 1배로 돌아오는 마지막 0.3초와 맞춘다.")]
        [SerializeField, Range(0.1f, 1f)] private float fadeOutSeconds = 0.3f;
        [SerializeField, Range(0f, MaxAllowedVignette)] private float vignetteOpacity = 0.18f;
        [SerializeField, Range(0f, MaxAllowedEdgeGlow)] private float edgeGlowOpacity = 0.24f;
        [Tooltip("시작 때 한 번만 빛나는 시간(실제 초). 반복 점멸하지 않는다.")]
        [SerializeField, Range(MinPulseSeconds, MaxPulseSeconds)] private float edgePulseSeconds = 0.65f;
        [Tooltip("사망·보스 처치 공통 색. 화면 중앙은 텍스처에서 완전히 투명하다.")]
        [SerializeField] private Color edgeColor = Color.white;
        [SerializeField] private int canvasSortingOrder = 48;

        [Header("사운드(C 제작 예정, 비워 두면 소리 없음)")]
        [SerializeField] private AudioClip deathClip;
        [SerializeField] private AudioClip killClip;
        [SerializeField, Range(0f, 1f)] private float clipVolume = 1f;
        [SerializeField, Range(MinAllowedSlowPitch, MaxAllowedSlowPitch)] private float slowClipPitch = DefaultSlowPitch;

        private GameObject overlayRoot;
        private Canvas overlayCanvas;
        private Image vignetteImage;
        private Image edgeGlowImage;
        private AudioSource audioSource;
        private Texture2D vignetteTexture;
        private Sprite vignetteSprite;
        private Texture2D edgeGlowTexture;
        private Sprite edgeGlowSprite;
        private float nextPulseAt = -1f;
        private bool pulseAllowed;
        private GameFlow flow;
        private Kind kind;
        private float pendingUntil = -1f;
        private float startedAt = -1f;

        /// <summary>현재 씬의 효과(없으면 null). BossKillSlow가 부른다.</summary>
        public static SlowMotionFx Current { get; private set; }

        public int PlayCount { get; private set; }
        public bool IsPlaying => startedAt >= 0f;
        public float CurrentVignetteAlpha => vignetteImage != null && overlayCanvas != null && overlayCanvas.enabled ? vignetteImage.color.a : 0f;
        public float CurrentEdgeGlowAlpha => edgeGlowImage != null && overlayCanvas != null && overlayCanvas.enabled ? edgeGlowImage.color.a : 0f;

        /// <summary>시작 후 elapsed초의 효과 세기(0~1). 짧게 나타나고 유지한 뒤 끝에서 서서히 사라진다.</summary>
        public static float IntensityAt(float elapsed, float total, float fadeIn, float fadeOut)
        {
            if (elapsed < 0f || elapsed >= total || total <= 0f) return 0f;
            var rise = fadeIn <= 0f ? 1f : Mathf.Clamp01(elapsed / fadeIn);
            var fall = fadeOut <= 0f ? 1f : Mathf.Clamp01((total - elapsed) / fadeOut);
            return Mathf.Min(rise, fall);
        }

        /// <summary>한 번 부드럽게 밝아졌다 사라진다. 주기적 깜빡임은 없다.</summary>
        public static float EdgePulseAt(float elapsed, float seconds)
        {
            seconds = Mathf.Clamp(seconds, MinPulseSeconds, MaxPulseSeconds);
            if (elapsed <= 0f || elapsed >= seconds) return 0f;
            return Mathf.Sin(Mathf.PI * elapsed / seconds);
        }

        /// <summary>낮은 피치로 소리를 늘이고 마지막 fadeOut초에 원래 피치로 복귀한다.</summary>
        public static float SlowPitchAt(float elapsed, float total, float fadeOut, float lowPitch)
        {
            lowPitch = Mathf.Clamp(lowPitch, MinAllowedSlowPitch, MaxAllowedSlowPitch);
            if (elapsed < 0f || elapsed >= total) return 1f;
            var recovery = fadeOut <= 0f ? 0f : Mathf.Clamp01((elapsed - (total - fadeOut)) / fadeOut);
            return Mathf.Lerp(lowPitch, 1f, recovery);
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

            vignetteImage = AddFullScreenImage("Vignette", BuildVignette());
            edgeGlowImage = AddFullScreenImage("EdgeGlow", BuildEdgeGlow());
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
            BindFlow();
        }

        private void Start() => BindFlow();

        private void OnDisable()
        {
            UnbindFlow();
            if (Current == this) Current = null;
            Stop();
        }

        private void OnDestroy()
        {
            if (overlayRoot != null) Destroy(overlayRoot);
            if (vignetteSprite != null) Destroy(vignetteSprite);
            if (vignetteTexture != null) Destroy(vignetteTexture);
            if (edgeGlowSprite != null) Destroy(edgeGlowSprite);
            if (edgeGlowTexture != null) Destroy(edgeGlowTexture);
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
            if (!fxEnabled) { Stop(); return; }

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

            if (audioSource != null) audioSource.pitch = SlowPitchAt(elapsed, fxSeconds, fadeOutSeconds, slowClipPitch);
            Draw(IntensityAt(elapsed, fxSeconds, fadeInSeconds, fadeOutSeconds),
                pulseAllowed ? EdgePulseAt(elapsed, edgePulseSeconds) : 0f);
        }

        private void StartNow()
        {
            pendingUntil = -1f;
            startedAt = Time.unscaledTime;
            PlayCount++;
            pulseAllowed = startedAt >= nextPulseAt;
            if (pulseAllowed) nextPulseAt = startedAt + MinPulseInterval;
            var clip = kind == Kind.Kill ? killClip : deathClip;
            if (clip != null && audioSource != null)
            {
                audioSource.pitch = SlowPitchAt(0f, fxSeconds, fadeOutSeconds, slowClipPitch);
                audioSource.PlayOneShot(clip, clipVolume);
            }
            Draw(0f, 0f);
        }

        private void Draw(float intensity, float pulse)
        {
            if (intensity <= 0f || vignetteImage == null)
            {
                if (overlayCanvas != null) overlayCanvas.enabled = false;
                return;
            }

            var vignette = edgeColor;
            vignette.a = Mathf.Clamp(vignetteOpacity, 0f, MaxAllowedVignette) * intensity;
            vignetteImage.color = vignette;
            var edge = edgeColor;
            edge.a = Mathf.Clamp(edgeGlowOpacity, 0f, MaxAllowedEdgeGlow) * Mathf.Clamp01(pulse) * intensity;
            edgeGlowImage.color = edge;
            overlayCanvas.enabled = true;
        }

        /// <summary>효과를 즉시 끈다. 재시작·일시정지·씬 정리에서 잔존하지 않게 한다.</summary>
        public void Stop()
        {
            startedAt = -1f;
            pendingUntil = -1f;
            if (audioSource != null) { audioSource.Stop(); audioSource.pitch = 1f; }
            if (vignetteImage != null) vignetteImage.color = Color.clear;
            if (edgeGlowImage != null) edgeGlowImage.color = Color.clear;
            if (overlayCanvas != null) overlayCanvas.enabled = false;
        }

        // 화면 바깥 6%에만 빛을 둔다. 중앙의 원래 색과 밝기는 건드리지 않는다.
        private Sprite BuildEdgeGlow()
        {
            const int size = 128;
            edgeGlowTexture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "SlowMotionEdgeGlow",
            };
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var distance = Mathf.Min(Mathf.Min(x, size - 1 - x), Mathf.Min(y, size - 1 - y)) / (float)size;
                    var edge = Mathf.Clamp01(1f - distance / 0.06f);
                    edgeGlowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, edge * edge));
                }
            edgeGlowTexture.Apply();
            edgeGlowSprite = Sprite.Create(edgeGlowTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f);
            return edgeGlowSprite;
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
                    var edge = Mathf.Clamp01((Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) - 0.6f) / 0.4f);
                    vignetteTexture.SetPixel(x, y, new Color(1f, 1f, 1f, edge * edge));
                }
            }

            vignetteTexture.Apply();
            vignetteSprite = Sprite.Create(vignetteTexture, new Rect(0, 0, size, size), Vector2.one * 0.5f, 100f);
            return vignetteSprite;
        }
    }
}
