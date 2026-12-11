using System;
using SoulShift.Core;
using SoulShift.Player.Monologue;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>글자 크기에 맞춰 패널을 조절한다. 상태 값·게임 규칙은 읽지 않는다.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class SoulMonologueView : MonoBehaviour
    {
        [Serializable]
        public sealed class Line
        {
            public string id;
            [TextArea(2, 4)] public string text;
            public Line(string id, string text) { this.id = id; this.text = text; }
        }
        [Header("화면 배치 (640 x 360 기준, 조정 가능)")]
        [Tooltip("플레이어 중심에서 꼬리 끝까지의 UI 높이입니다.")]
        [SerializeField, Min(0f)] private float headOffset = 24f;
        [SerializeField] private Vector2 screenMargin = new Vector2(8f, 8f);
        [SerializeField] private Vector2 tailSize = new Vector2(10f, 6f);
        [SerializeField] private Transform followTarget;
        [SerializeField] private Camera worldCamera;
        [Tooltip("줄바꿈 최대 폭. 짧은 대사는 이 폭보다 작아집니다.")]
        [SerializeField, Min(60f)] private float maximumWidth = 200f;
        [SerializeField] private Vector2 textPadding = new Vector2(8f, 6f);
        [Header("먹남색·은색 말풍선")]
        [SerializeField] private Color panelTint = new Color(.06f, .09f, .14f, 1f);
        [SerializeField] private Color outlineColor = new Color(.65f, .71f, .78f, 1f);
        [SerializeField, Min(0f)] private float cornerRadius = 6f;
        [SerializeField, Min(.5f)] private float outlineWidth = 1f;
        [SerializeField] private Font font;
        [SerializeField, Min(1)] private int fontSize = 10;
        [SerializeField] private Color textColor = new Color(.96f, .94f, .86f, 1f);
        [SerializeField, HideInInspector] private Sprite panelSprite;
        [Tooltip("클수록 테두리가 얇아집니다. 기존 2배 픽셀 아트의 모서리를 보존합니다.")]
        [SerializeField, HideInInspector, Min(.1f)] private float framePixelScale = 6.25f;
        // 배경 알파는 공통 HUD 설정을 그대로 읽는다. 별도 저장값을 만들지 않는다.
        [Header("표시 시간")]
        [SerializeField, Min(.1f)] private float displaySeconds = 3f;
        [Header("대사 목록 (문구 수정 가능)")]
        [SerializeField] private Line[] lines = DefaultLines();
        [Header("UI 참조")]
        [SerializeField] private RectTransform panel;
        [SerializeField] private UnityEngine.UI.Image background;
        [SerializeField] private UnityEngine.UI.Text label;
        private float remaining;
        private bool layoutDirty;
        private bool hadFollowTarget;
        private SoulMonologueBubble bubble;
        public void SetFollowTarget(Transform target) { followTarget = target; UpdatePosition(); }
        public Line[] Lines => lines;
        public bool IsVisible => panel != null && panel.gameObject.activeSelf;
        public float DisplaySeconds => Mathf.Max(.1f, displaySeconds);
        public bool Managed { get; set; }
        public string DisplayedText => label != null ? label.text : null;

        public static Line[] DefaultLines()
        {
            var cues = (SoulMonologueCue[])Enum.GetValues(typeof(SoulMonologueCue));
            var result = new Line[cues.Length];
            for (var i = 0; i < cues.Length; i++) result[i] = new Line(cues[i].ToString(), SoulMonologueCatalog.Text(cues[i]));
            return result;
        }
        public void ResetDialogueDraft() => lines = DefaultLines();
        public string TextFor(SoulMonologueCue cue)
        {
            if (lines != null)
                foreach (var line in lines) if (line != null && line.id == cue.ToString()) return line.text;
            return SoulMonologueCatalog.Text(cue);
        }
        public void Initialize(RectTransform target, UnityEngine.UI.Image image, UnityEngine.UI.Text text, Font initialFont)
        {
            panel = target; background = image; label = text; font = initialFont;
            ApplyAppearance(); Hide();
        }
        public void SetPanelSprite(Sprite sprite) { panelSprite = sprite; ApplyAppearance(); }
        public void Preview(int index)
        {
            if (lines != null && index >= 0 && index < lines.Length && lines[index] != null) Show(lines[index].text);
        }
        public void Show(string text)
        {
            if (panel == null || label == null || background == null) return;
            label.text = text;
            remaining = DisplaySeconds;
            ApplyAppearance();
            panel.gameObject.SetActive(!string.IsNullOrEmpty(text));
            UpdatePosition();
        }
        public void Hide() { remaining = 0f; if (panel != null) panel.gameObject.SetActive(false); }
        private void OnValidate() { layoutDirty = true; AppendMissingLines(); }
        // 새 대사가 추가된 뒤에도 Inspector 목록에서 바로 고칠 수 있게, 목록에 없는 대사를 기본 문구로 채운다. 기존 문구는 바꾸지 않는다.
        private void AppendMissingLines()
        {
            if (lines == null) return;
            var list = new System.Collections.Generic.List<Line>(lines);
            foreach (var cue in (SoulMonologueCue[])Enum.GetValues(typeof(SoulMonologueCue)))
                if (!list.Exists(l => l != null && l.id == cue.ToString())) list.Add(new Line(cue.ToString(), SoulMonologueCatalog.Text(cue)));
            if (list.Count != lines.Length) lines = list.ToArray();
        }
        private void OnEnable()
        {
            GameSettings.Changed += ApplyAppearance;
            Canvas.preWillRenderCanvases += UpdatePosition;
            ApplyAppearance();
        }
        private void OnRectTransformDimensionsChange() => layoutDirty = true;
        private void OnDisable()
        {
            GameSettings.Changed -= ApplyAppearance;
            Canvas.preWillRenderCanvases -= UpdatePosition;
            Hide();
        }
        private void Update()
        {
            if (layoutDirty) { layoutDirty = false; ApplyAppearance(); }
            if (Managed || !Application.IsPlaying(gameObject) || !IsVisible || PlayerPauseRule.IsPlayerControlLocked()) return;
            remaining = Mathf.Max(0f, remaining - Time.unscaledDeltaTime);
            if (remaining <= 0f) Hide();
        }
        private void ApplyAppearance()
        {
            if (panel == null || background == null || label == null) return;
            label.font = font; label.fontSize = Mathf.Max(1, fontSize); label.color = textColor;
            label.alignment = TextAnchor.MiddleCenter; label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = background.raycastTarget = false;
            // 기존 Image 참조는 저장 도구와의 호환용이며, 본체·꼬리는 한 메시로 그린다.
            background.enabled = false;
            background.sprite = panelSprite;
            background.type = panelSprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            background.pixelsPerUnitMultiplier = Mathf.Max(.1f, framePixelScale);
            background.color = new Color(panelTint.r, panelTint.g, panelTint.b, GameSettings.HudBackgroundOpacity);

            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            panel.pivot = new Vector2(.5f, 0f);
            var canvas = GetComponentInParent<Canvas>();
            var canvasRect = canvas != null ? canvas.transform as RectTransform : null;
            var available = canvasRect != null && canvasRect.rect.width > 0f ? canvasRect.rect.width - Mathf.Max(0f, screenMargin.x) * 2f : maximumWidth;
            var widthLimit = Mathf.Max(60f, Mathf.Min(maximumWidth, available));
            var padding = new Vector2(Mathf.Max(2f, textPadding.x), Mathf.Max(2f, textPadding.y));
            var width = Mathf.Min(widthLimit, Mathf.Max(32f, Mathf.Ceil(label.preferredWidth) + padding.x * 2f));
            panel.sizeDelta = new Vector2(width, panel.sizeDelta.y);
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = padding; rect.offsetMax = -padding;
            panel.sizeDelta = new Vector2(width, Mathf.Ceil(label.preferredHeight) + padding.y * 2f);
            label.SetAllDirty();
            EnsureBubble();
            UpdatePosition();
        }
        private void EnsureBubble()
        {
            if (bubble == null) bubble = panel.GetComponentInChildren<SoulMonologueBubble>(true);
            if (bubble == null)
            {
                var child = new GameObject("BubbleShape", typeof(RectTransform), typeof(CanvasRenderer), typeof(SoulMonologueBubble));
                child.transform.SetParent(panel, false);
                child.transform.SetAsFirstSibling();
                bubble = child.GetComponent<SoulMonologueBubble>();
            }
            bubble.transform.SetAsFirstSibling();
            var rect = bubble.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.sizeDelta = new Vector2(panel.rect.width, panel.rect.height + Mathf.Max(0f, tailSize.y));
            rect.anchoredPosition = new Vector2(0f, -Mathf.Max(0f, tailSize.y));
            bubble.raycastTarget = false;
            bubble.color = background.color;
            bubble.Configure(outlineColor, cornerRadius, outlineWidth, tailSize);
        }
        // 카메라 이동이 끝난 뒤 갱신한다. 시간 보간을 쓰지 않아 히트스톱에서도 뒤처지지 않는다.
        private void UpdatePosition()
        {
            if (panel == null || !panel.gameObject.activeSelf) return;
            var parent = panel.parent as RectTransform;
            var canvas = GetComponentInParent<Canvas>();
            if (parent == null || canvas == null) return;
            var point = parent.rect.center;
            if (followTarget != null) hadFollowTarget = true;
            // 대상을 연결하기 전의 Show는 현재 위치에 그대로 둔다. 따라가던 대상이 사라지면 숨긴다.
            if (hadFollowTarget)
            {
                if (followTarget == null || !followTarget.gameObject.activeInHierarchy) { Hide(); return; }
                if (worldCamera == null || !worldCamera.isActiveAndEnabled)
                {
                    worldCamera = null;
                    foreach (var candidate in Camera.allCameras)
                        if (candidate.gameObject.scene == followTarget.gameObject.scene && candidate.CompareTag("MainCamera"))
                        { worldCamera = candidate; break; }
                }
                if (worldCamera == null) { Hide(); return; }
                var screen = worldCamera.WorldToScreenPoint(followTarget.position);
                if (screen.z <= 0f) { Hide(); return; }
                var uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out point)) { Hide(); return; }
            }
            point.y += Mathf.Max(0f, headOffset) + Mathf.Max(0f, tailSize.y);
            var bounds = parent.rect;
            var halfWidth = panel.rect.width * .5f;
            var xMin = bounds.xMin + Mathf.Max(0f, screenMargin.x) + halfWidth;
            var xMax = bounds.xMax - Mathf.Max(0f, screenMargin.x) - halfWidth;
            var yMin = bounds.yMin + Mathf.Max(0f, screenMargin.y) + Mathf.Max(0f, tailSize.y);
            var yMax = bounds.yMax - Mathf.Max(0f, screenMargin.y) - panel.rect.height;
            var targetX = point.x;
            point.x = xMin <= xMax ? Mathf.Clamp(point.x, xMin, xMax) : bounds.center.x;
            point.y = yMin <= yMax ? Mathf.Clamp(point.y, yMin, yMax) : bounds.center.y;
            panel.localPosition = new Vector3(point.x, point.y, 0f);
            if (bubble != null) bubble.SetTailPosition(targetX - point.x);
        }
    }
}
