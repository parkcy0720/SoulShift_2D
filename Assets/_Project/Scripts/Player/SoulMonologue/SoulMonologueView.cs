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
        [SerializeField] private Vector2 topRightMargin = new Vector2(8f, 38f);
        [Tooltip("줄바꿈 최대 폭. 짧은 대사는 이 폭보다 작아집니다.")]
        [SerializeField, Min(60f)] private float maximumWidth = 200f;
        [SerializeField] private Vector2 textPadding = new Vector2(8f, 6f);
        [Header("기존 HUD와 같은 검정·은색")]
        [SerializeField] private Font font;
        [SerializeField, Min(1)] private int fontSize = 10;
        [SerializeField] private Color textColor = new Color(.92f, .93f, .94f, 1f);
        [SerializeField] private Sprite panelSprite;
        [Tooltip("클수록 테두리가 얇아집니다. 기존 2배 픽셀 아트의 모서리를 보존합니다.")]
        [SerializeField, Min(.1f)] private float framePixelScale = 6.25f;
        // 배경 알파는 공통 HUD 설정을 그대로 읽는다. 별도 저장값을 만들지 않는다.
        [Header("표시 시간")]
        [SerializeField, Min(.1f)] private float displaySeconds = 5f;
        [Header("대사 목록 (문구 수정 가능)")]
        [SerializeField] private Line[] lines = DefaultLines();
        [Header("UI 참조")]
        [SerializeField] private RectTransform panel;
        [SerializeField] private UnityEngine.UI.Image background;
        [SerializeField] private UnityEngine.UI.Text label;
        private float remaining;
        private bool layoutDirty;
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
        private void OnEnable() { GameSettings.Changed += ApplyAppearance; ApplyAppearance(); }
        private void OnRectTransformDimensionsChange() => layoutDirty = true;
        private void OnDisable() { GameSettings.Changed -= ApplyAppearance; Hide(); }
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
            label.alignment = TextAnchor.MiddleLeft; label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = background.raycastTarget = false;
            background.sprite = panelSprite;
            background.type = panelSprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            background.pixelsPerUnitMultiplier = Mathf.Max(.1f, framePixelScale);
            background.color = new Color(1f, 1f, 1f, GameSettings.HudBackgroundOpacity);
            if (panelSprite == null) background.color = new Color(.02f, .02f, .025f, GameSettings.HudBackgroundOpacity);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one;
            panel.anchoredPosition = new Vector2(-Mathf.Max(0f, topRightMargin.x), -Mathf.Max(0f, topRightMargin.y));
            var canvas = GetComponentInParent<Canvas>();
            var canvasRect = canvas != null ? canvas.transform as RectTransform : null;
            var available = canvasRect != null && canvasRect.rect.width > 0f ? canvasRect.rect.width - topRightMargin.x * 2f : maximumWidth;
            var widthLimit = Mathf.Max(60f, Mathf.Min(maximumWidth, available));
            var padding = new Vector2(Mathf.Max(2f, textPadding.x), Mathf.Max(2f, textPadding.y));
            var width = Mathf.Min(widthLimit, Mathf.Max(32f, Mathf.Ceil(label.preferredWidth) + padding.x * 2f));
            panel.sizeDelta = new Vector2(width, panel.sizeDelta.y);
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = padding; rect.offsetMax = -padding;
            panel.sizeDelta = new Vector2(width, Mathf.Ceil(label.preferredHeight) + padding.y * 2f);
            label.SetAllDirty();
        }
    }
}
