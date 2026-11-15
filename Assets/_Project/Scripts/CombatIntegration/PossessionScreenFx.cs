using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SoulShift.Combat
{
    /// <summary>
    /// 빙의에 성공한 순간 카메라를 한 번 흔들고 화면을 한 번 짧게 밝힌다(AD-P01, #347 제안).
    /// 빙의 담당 코드와 카메라 코드는 고치지 않고 공개 이벤트(PossessionSystem.Possessed)와 공개 함수(CameraShake.Shake)만 쓴다.
    /// 흔들림의 중첩·복귀·정지 정리는 CameraShake가 맡는다(약한 요청은 무시, 강한 요청은 덮어쓰기, 비PLAY·새 런에서 원위치).
    /// 플래시는 이 컴포넌트가 맡는다: 비PLAY 전환·새 런·비활성에서 즉시 지우고, 일시정지·히트스톱 중에는 시간이 흐르지 않는다.
    /// 수치는 모두 임시값(TBD)이다. 씬은 수정하지 않고 플레이어의 PossessionSystem에 자동으로 붙는다(CombatImpactFeedback과 같은 방식).
    /// </summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(12000)]
    public sealed class PossessionScreenFx : MonoBehaviour
    {
        /// <summary>플래시 불투명도의 상한. 인스펙터에서 높여도 이 값을 넘기지 않는다(과한 번쩍임 방지).</summary>
        public const float MaxAllowedOpacity = 0.35f;

        [Header("공통 (TBD 임시값)")]
        [Tooltip("끄면 흔들림·플래시 모두 없다(설정 화면 연결용).")]
        [SerializeField] private bool fxEnabled = true;

        [Header("카메라 흔들림")]
        [SerializeField] private bool shakeEnabled = true;

        [Tooltip("빙의 흔들림의 단계. 지속 시간·세기는 CameraShake의 단계별 값을 따른다.")]
        [SerializeField] private ShakeLevel shakeLevel = ShakeLevel.Medium;

        [Header("화면 플래시")]
        [SerializeField] private bool flashEnabled = true;

        [Tooltip("플래시 색. 영혼(청록) 계열의 연한 색.")]
        [SerializeField] private Color flashColor = new Color(0.55f, 1f, 0.95f, 1f);

        [Tooltip("가장 밝을 때의 불투명도. 접근성상 0.35를 넘기지 않는다.")]
        [SerializeField, Range(0f, MaxAllowedOpacity)] private float flashOpacity = 0.22f;

        [Tooltip("사라지는 데 걸리는 시간(초). 서서히 줄어들며 깜빡이지 않는다.")]
        [SerializeField, Range(0.05f, 0.3f)] private float flashSeconds = 0.14f;

        [Tooltip("플래시가 다시 시작될 수 있는 최소 간격(초, 실제 시간). 연속 빙의에서 초당 3회를 넘기지 않게 한다.")]
        [SerializeField, Min(0.34f)] private float flashMinInterval = 0.34f;

        [Tooltip("화면 위에 그리는 순서. 일시정지·선택창이 열리면 플래시는 이미 지워진다.")]
        [SerializeField] private int canvasSortingOrder = 50;

        private PossessionSystem possession;
        private GameFlow flow;
        private CameraShake shake;
        private GameObject overlayRoot;
        private Canvas overlayCanvas;
        private Image overlayImage;
        private float flashRemaining;
        private float lastFlashAt = float.NegativeInfinity;

        /// <summary>지금까지 요청한 흔들림 횟수. 빙의 1회당 1회다.</summary>
        public int ShakeRequestCount { get; private set; }

        /// <summary>지금까지 시작한 플래시 횟수. 빙의 1회당 1회다(최소 간격 안의 연속 요청은 제외).</summary>
        public int FlashCount { get; private set; }

        public bool IsFlashing => flashRemaining > 0f;

        /// <summary>지금 화면에 그려지는 플래시의 불투명도(0이면 안 보인다).</summary>
        public float CurrentOpacity => overlayImage != null && overlayCanvas != null && overlayCanvas.enabled
            ? overlayImage.color.a : 0f;

        /// <summary>남은 시간 비율(0~1)에 따른 불투명도. 선형으로 줄어들고 상한을 넘지 않는다.</summary>
        public static float OpacityAt(float remaining, float seconds, float maxOpacity)
        {
            if (!(seconds > 0f) || !(remaining > 0f)) return 0f;
            var capped = Mathf.Clamp(maxOpacity, 0f, MaxAllowedOpacity);
            return capped * Mathf.Clamp01(remaining / seconds);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var system in FindObjectsByType<PossessionSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (system.gameObject.scene == scene && system.GetComponent<PossessionScreenFx>() == null)
                    system.gameObject.AddComponent<PossessionScreenFx>();
        }

        private void Awake()
        {
            possession = GetComponent<PossessionSystem>();

            overlayRoot = new GameObject("PossessionScreenFlash");
            SceneManager.MoveGameObjectToScene(overlayRoot, gameObject.scene);
            overlayCanvas = overlayRoot.AddComponent<Canvas>();
            overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            overlayCanvas.sortingOrder = canvasSortingOrder;
            overlayCanvas.enabled = false;

            var imageObject = new GameObject("Flash");
            imageObject.transform.SetParent(overlayRoot.transform, false);
            overlayImage = imageObject.AddComponent<Image>();
            overlayImage.raycastTarget = false;
            var rect = overlayImage.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void OnEnable()
        {
            if (possession != null) possession.Possessed += OnPossessed;
            BindFlow();
        }

        private void Start() => BindFlow();

        // GameFlow는 Awake에서 Instance를 정하므로 늦게 만들어진 경우를 위해 Start에서도 구독한다.
        private void BindFlow()
        {
            if (flow != null || GameFlow.Instance == null) return;
            flow = GameFlow.Instance;
            flow.StateChanged += OnStateChanged;
            flow.RunResetRequested += ClearFlash;
        }

        private void OnDisable()
        {
            if (possession != null) possession.Possessed -= OnPossessed;
            if (flow != null)
            {
                flow.StateChanged -= OnStateChanged;
                flow.RunResetRequested -= ClearFlash;
            }

            flow = null;
            ClearFlash();
        }

        private void OnDestroy()
        {
            if (overlayRoot != null) Destroy(overlayRoot);
        }

        private void OnPossessed(BodyDefinition body, PossessionKind kind) => Play();

        /// <summary>흔들림 1회와 플래시 1회를 요청한다. 정지 중이거나 꺼져 있으면 아무것도 하지 않는다.</summary>
        public void Play()
        {
            if (!fxEnabled || !isActiveAndEnabled) return;
            BindFlow();
            if (flow != null && !flow.IsPlaying) return;

            if (shakeEnabled)
            {
                if (shake == null) shake = FindFirstObjectByType<CameraShake>();
                if (shake != null)
                {
                    shake.Shake(shakeLevel);
                    ShakeRequestCount++;
                }
            }

            if (flashEnabled && flashOpacity > 0f && Time.unscaledTime - lastFlashAt >= flashMinInterval)
            {
                lastFlashAt = Time.unscaledTime;
                flashRemaining = flashSeconds;
                FlashCount++;
                Draw();
            }
        }

        private void LateUpdate()
        {
            if (flashRemaining <= 0f) return;

            // 시간은 게임 시간으로 센다. 일시정지·히트스톱 중에는 흐르지 않는다.
            flashRemaining -= Time.deltaTime;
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

        // 흔들림 쪽 정리(원위치 복귀)는 CameraShake가 같은 StateChanged·RunResetRequested로 처리한다.
        private void ClearFlash()
        {
            flashRemaining = 0f;
            lastFlashAt = float.NegativeInfinity;
            if (overlayCanvas != null) overlayCanvas.enabled = false;
        }
    }
}
