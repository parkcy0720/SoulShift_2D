using System;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// 웨이브 경고(#681). 정규 웨이브가 시작되면 화면 가운데에 붉은 반투명 띠와 "WARNING", 한글 한 줄을 깜빡이며 띄우고 잠시 뒤 사라진다.
    /// 2026-12-03 결정: 60초마다 오는 정규 웨이브(WaveEventController.WaveStarted)에만 띄우고, 감찰관 발판 5초 웨이브에는 띄우지 않는다.
    /// 사이렌(A)은 <see cref="Shown"/>을 구독해 같은 순간에 울린다. 웨이브 규칙은 읽기만 한다.
    /// 공용 Scene·Prefab을 바꾸지 않도록 WaveWarningBootstrap이 Resources 프리팹을 게임 Scene에 하나 만든다. 화면은 Awake에서 코드로 그린다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WaveWarningView : MonoBehaviour
    {
        /// <summary>정지 메뉴(정렬 100)보다 아래, HUD보다 위.</summary>
        public const int SortingOrder = 90;

        [Header("글꼴 (Resources 프리팹에 연결)")]
        [SerializeField] private Font titleFont;
        [SerializeField] private Font lineFont;

        [Header("문구")]
        [SerializeField] private string title = "WARNING";
        [SerializeField] private string line = "영혼들이 몰려온다!";

        [Header("시간 (실제 초, 시험값)")]
        [SerializeField, Min(0.1f)] private float durationSeconds = 2.5f;
        [SerializeField, Min(0f)] private float fadeInSeconds = 0.15f;
        [SerializeField, Min(0f)] private float fadeOutSeconds = 0.4f;
        [Tooltip("글자가 밝았다 어두워지는 한 주기(초). 0이면 깜빡이지 않는다.")]
        [SerializeField, Min(0f)] private float blinkPeriod = 0.5f;
        [SerializeField, Range(0f, 1f)] private float blinkDimAlpha = 0.35f;

        [Header("모양 (640x360 기준)")]
        [SerializeField] private Color bandColor = new Color(0.55f, 0.03f, 0.05f, 0.6f);
        [SerializeField, Min(8f)] private float bandHeight = 56f;
        [SerializeField] private Color titleColor = new Color(1f, 0.82f, 0.78f, 1f);
        [SerializeField] private Color lineColor = Color.white;
        [SerializeField, Min(1)] private int titleFontSize = 24;
        [SerializeField, Min(1)] private int lineFontSize = 12;

        private GameFlow flow;
        private WaveEventController wave;
        private float nextSearchAt;
        private Image band;
        private Text titleText, lineText;
        private float elapsed = -1f;

        /// <summary>경고가 나타나는 순간 한 번 부른다(사이렌 연결용).</summary>
        public event Action Shown;

        /// <summary>지금 경고가 화면에 떠 있는지.</summary>
        public bool IsVisible => elapsed >= 0f;

        /// <summary>떠 있는 동안 지난 시간(실제 초). 떠 있지 않으면 -1.</summary>
        public float Elapsed => elapsed;

        public string Title => title;
        public string Line => line;

        public Image Band => band;
        public Text TitleText => titleText;
        public Text LineText => lineText;

        private void Awake()
        {
            BuildUi();
            Apply();
        }

        private void OnDestroy()
        {
            Bind(null);
            BindFlow(null);
        }

        /// <summary>같은 Scene의 GameFlow와 웨이브 컨트롤러를 찾아 연결한다. 웨이브 컨트롤러는 늦게 생길 수 있어 Update에서도 찾는다.</summary>
        public void BindToScene()
        {
            BindFlow(Local<GameFlow>());
            Bind(Local<WaveEventController>());
        }

        /// <summary>시험·수동 연결용. 이미 연결된 대상은 풀고 새로 연결한다.</summary>
        public void Bind(WaveEventController target)
        {
            if (wave == target) return;
            if (wave != null) { wave.WaveStarted -= OnWaveStarted; wave.WaveEnded -= Hide; }
            wave = target;
            if (wave != null) { wave.WaveStarted += OnWaveStarted; wave.WaveEnded += Hide; } // 웨이브가 끝나면(주기 웨이브를 처치 시점에 끊는 경우 #738) 경고도 지운다
        }

        private void BindFlow(GameFlow target)
        {
            if (flow == target) return;
            if (flow != null)
            {
                flow.RunResetRequested -= Hide;
                flow.StateChanged -= OnStateChanged;
            }

            flow = target;
            if (flow != null)
            {
                flow.RunResetRequested += Hide;
                flow.StateChanged += OnStateChanged;
            }
        }

        /// <summary>경고를 처음부터 다시 띄운다. 이미 떠 있으면 시간을 처음으로 되돌린다.</summary>
        public void Show()
        {
            elapsed = 0f;
            Apply();
            Shown?.Invoke();
        }

        public void Hide()
        {
            elapsed = -1f;
            Apply();
        }

        private void OnWaveStarted()
        {
            // 웨이브는 PLAY 중에만 시작되지만, 결과 화면 등으로 넘어가는 같은 프레임에 겹치면 띄우지 않는다.
            if (flow != null && !flow.IsPlaying) return;
            Show();
        }

        // 정지 메뉴는 경고를 그대로 두고 멈춘다. 타이틀·상점·게임 오버·클리어로 가면 지운다.
        private void OnStateChanged(GameState before, GameState after)
        {
            if (after != GameState.Play && after != GameState.Pause) Hide();
        }

        private void Update()
        {
            if (wave == null && Time.unscaledTime >= nextSearchAt)
            {
                nextSearchAt = Time.unscaledTime + 0.5f;
                if (flow == null) BindFlow(Local<GameFlow>());
                Bind(Local<WaveEventController>());
            }

            if (elapsed < 0f) return;
            // 정지 중에는 멈추고, 슬로모션(보스 처치 등)과 상관없이 실제 시간으로 진행한다.
            if (flow == null || flow.IsPlaying) elapsed += Time.unscaledDeltaTime;
            if (elapsed >= durationSeconds) elapsed = -1f;
            Apply();
        }

        private void Apply()
        {
            if (band == null) return;
            var visible = elapsed >= 0f;
            band.enabled = titleText.enabled = lineText.enabled = visible;
            if (!visible) return;

            var bandAlpha = WaveWarningTimeline.BandAlpha(elapsed, durationSeconds, fadeInSeconds, fadeOutSeconds);
            var textAlpha = WaveWarningTimeline.TextAlpha(elapsed, durationSeconds, fadeInSeconds, fadeOutSeconds, blinkPeriod, blinkDimAlpha);
            band.color = new Color(bandColor.r, bandColor.g, bandColor.b, bandColor.a * bandAlpha);
            titleText.color = new Color(titleColor.r, titleColor.g, titleColor.b, titleColor.a * textAlpha);
            lineText.color = new Color(lineColor.r, lineColor.g, lineColor.b, lineColor.a * bandAlpha);
        }

        private T Local<T>() where T : Component
        {
            foreach (var item in FindObjectsByType<T>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (item.gameObject.scene == gameObject.scene) return item;
            return null;
        }

        private void BuildUi()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            canvas.pixelPerfect = true;
            var scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(640f, 360f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // 가로 화면 전체를 가로지르는 띠. 클릭을 막지 않는다.
            var bandRect = NewRect("Band", transform);
            bandRect.anchorMin = new Vector2(0f, 0.5f);
            bandRect.anchorMax = new Vector2(1f, 0.5f);
            bandRect.sizeDelta = new Vector2(0f, bandHeight);
            band = bandRect.gameObject.AddComponent<Image>();
            band.raycastTarget = false;

            titleText = NewText("Title", bandRect, title, titleFont, titleFontSize, new Vector2(0f, 8f), titleFontSize + 4f);
            lineText = NewText("Line", bandRect, line, lineFont, lineFontSize, new Vector2(0f, -17f), lineFontSize + 4f);
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static Text NewText(string name, RectTransform parent, string value, Font font, int size, Vector2 position, float height)
        {
            var rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(600f, height);
            var text = rect.gameObject.AddComponent<Text>();
            text.text = value;
            text.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(1f, -1f);
            return text;
        }
    }
}
