using System;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>몸 실루엣의 청록 외곽선과 머리 위 영혼으로 플레이어를 구분한다.</summary>
    [DefaultExecutionOrder(11000)]
    [RequireComponent(typeof(PlayerStateController), typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class PlayerIdentityVisual : MonoBehaviour
    {
        [Header("플레이어 외곽선")]
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private Color outlineColor = new Color(0.35f, 1f, 0.95f, 1f);
        [Tooltip("원본 스프라이트 픽셀 단위. 32 PPU 기준 1픽셀 = 1/32 유닛.")]
        [SerializeField, Range(0f, 3f)] private float outlinePixels = 1f;

        [Header("머리 위 작은 영혼 (육체 상태에서만 표시)")]
        [SerializeField] private Sprite[] soulFrames = Array.Empty<Sprite>();
        [SerializeField] private Material soulMarkerMaterial;
        [SerializeField, Min(0.01f)] private float soulScale = 0.4f;
        [SerializeField, Min(0f)] private float soulHeight = 1.45f;
        [SerializeField, Min(1f)] private float soulFps = 4f;
        [SerializeField, Min(0f)] private float bobHeight = 0.06f;
        [SerializeField, Min(0f)] private float bobFrequency = 0.7f;

        private static readonly Vector2[] Offsets =
        {
            new Vector2(-1, -1), new Vector2(0, -1), new Vector2(1, -1),
            new Vector2(-1, 0), new Vector2(1, 0),
            new Vector2(-1, 1), new Vector2(0, 1), new Vector2(1, 1)
        };
        private readonly SpriteRenderer[] outlines = new SpriteRenderer[8];
        private PlayerStateController state;
        private SpriteRenderer mainRenderer;
        private SpriteRenderer possessionRenderer;
        private SpriteRenderer soul;
        private float elapsed;
        private PossessionEffect effect;

        private void Awake()
        {
            state = GetComponent<PlayerStateController>();
            effect = GetComponent<PossessionEffect>();
            mainRenderer = GetComponent<SpriteRenderer>();
            for (int i = 0; i < outlines.Length; i++)
            {
                outlines[i] = CreateRenderer("PlayerOutline" + i);
                if (outlineMaterial != null) outlines[i].sharedMaterial = outlineMaterial;
            }
            soul = CreateRenderer("PlayerSoulMarker");
            if (soulMarkerMaterial != null) soul.sharedMaterial = soulMarkerMaterial;
        }

        private SpriteRenderer CreateRenderer(string childName)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.enabled = false;
            return renderer;
        }

        private void LateUpdate()
        {
            // 빙의 일어서기 연출만 별도 Renderer를 사용한다. 공격·붕괴 경고는 원본 Renderer를 따른다.
            var source = mainRenderer;
            if (!mainRenderer.enabled)
            {
                if (possessionRenderer == null)
                {
                    var child = transform.Find("PossessionBody");
                    if (child != null) possessionRenderer = child.GetComponent<SpriteRenderer>();
                }
                source = possessionRenderer;
            }
            bool visible = !state.IsGameOverRequested && source != null && source.enabled && source.sprite != null;
            for (int i = 0; i < outlines.Length; i++)
            {
                var renderer = outlines[i];
                renderer.enabled = visible && state.Form == PlayerForm.Body && outlineMaterial != null && outlinePixels > 0f;
                if (!renderer.enabled) continue;
                renderer.sprite = source.sprite;
                renderer.flipX = source.flipX;
                renderer.flipY = source.flipY;
                renderer.color = outlineColor;
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = source.sortingOrder - 1;
                renderer.maskInteraction = source.maskInteraction;
                renderer.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                renderer.transform.localScale = source.transform == transform ? Vector3.one : source.transform.localScale;
                renderer.transform.localPosition += (Vector3)(Offsets[i] * (outlinePixels / source.sprite.pixelsPerUnit));
            }

            soul.enabled = visible && state.Form == PlayerForm.Body && soulFrames.Length > 0
                && (effect == null || !effect.IsPlaying || effect.MarkerOpacity > 0f);
            if (!soul.enabled) { elapsed = 0f; return; }
            if (!PlayerPauseRule.IsPresentationPaused()) elapsed += Time.deltaTime;
            soul.color = new Color(1f, 1f, 1f, effect != null && effect.IsPlaying ? effect.MarkerOpacity : 1f);
            soul.sprite = soulFrames[Mathf.FloorToInt(elapsed * soulFps) % soulFrames.Length];
            soul.sortingLayerID = source.sortingLayerID;
            soul.sortingOrder = source.sortingOrder + 2;
            // 루트 크기가 몸마다 달라도 영혼 표시는 같은 월드 크기와 같은 높이를 유지한다.
            var scale = transform.lossyScale;
            soul.transform.localScale = new Vector3(soulScale / Mathf.Max(Mathf.Abs(scale.x), 0.001f),
                soulScale / Mathf.Max(Mathf.Abs(scale.y), 0.001f), 1f);
            float bob = Mathf.Sin(elapsed * bobFrequency * Mathf.PI * 2f) * bobHeight;
            soul.transform.position = transform.position + Vector3.up * (soulHeight + bob);
        }

        internal bool TryGetSoulMarker(out Sprite sprite, out Material material, out Vector3 position, out float scale)
        {
            sprite = soul != null && soul.enabled ? soul.sprite : soulFrames.Length > 0 ? soulFrames[0] : null;
            material = soulMarkerMaterial;
            position = soul != null && soul.enabled ? soul.transform.position : transform.position + Vector3.up * soulHeight;
            scale = soulScale;
            return sprite != null;
        }

        private void OnDisable()
        {
            foreach (var renderer in outlines) if (renderer != null) renderer.enabled = false;
            if (soul != null) soul.enabled = false;
            elapsed = 0f;
        }
    }
}
