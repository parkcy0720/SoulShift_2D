using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>영혼 최종 사망 때 원본 스프라이트를 조각내 흩뜨린다. 크기를 줄이지 않고 실제 2초 동안 이동·회전·투명도만 바꾼다.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerStateController), typeof(SpriteRenderer))]
    public sealed class SoulDeathScatter : MonoBehaviour
    {
        public const int MaxGrid = 8;
        public const float MaxDistance = 2f;
        public const float MaxDrift = 1f;
        public const float MaxSpin = 360f;
        public const float MaxDelay = 0.5f;

        [SerializeField, Range(4, MaxGrid)] private int grid = 8;
        [SerializeField, Range(0f, MaxDistance)] private float scatterDistance = 1.2f;
        [SerializeField, Range(0f, MaxDrift)] private float upwardDrift = 0.35f;
        [SerializeField, Range(0f, MaxSpin)] private float spinDegrees = 140f;
        [SerializeField, Range(0f, MaxDelay)] private float delaySeconds = 0.2f;

        private PlayerStateController state;
        private SpriteRenderer source;
        private GameFlow flow;
        private GameObject root;
        private SpriteRenderer[] pieces;
        private Sprite[] sprites;
        private Vector3[] origins;
        private Vector2[] directions;
        private Quaternion initialRotation;
        private Color initialColor;
        private bool priorRenderingOff;
        private float startedAt = -1f;

        private void OnEnable()
        {
            state = GetComponent<PlayerStateController>();
            source = GetComponent<SpriteRenderer>();
            BindFlow();
        }

        private void Start() => BindFlow();
        private void BindFlow()
        {
            if (flow != null || GameFlow.Instance == null) return;
            flow = GameFlow.Instance;
            flow.DefeatStarted += Begin;
            flow.RunResetRequested += Clear;
            flow.StateChanged += StateChanged;
        }

        private void StateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play) Clear();
        }

        private void Begin()
        {
            if (root != null || state.Form != PlayerForm.Soul || source.sprite == null) return;
            var sprite = source.sprite;
            var rect = sprite.rect;
            var cells = Mathf.Clamp(grid, 4, MaxGrid);
            var width = rect.width / cells;
            var height = rect.height / cells;
            root = new GameObject("SoulDeathScatter");
            root.transform.SetParent(transform, false);
            pieces = new SpriteRenderer[cells * cells];
            sprites = new Sprite[pieces.Length];
            origins = new Vector3[pieces.Length];
            directions = new Vector2[pieces.Length];
            initialRotation = source.transform.rotation;
            initialColor = source.color;
            priorRenderingOff = source.forceRenderingOff;
            startedAt = Time.unscaledTime;
            for (var y = 0; y < cells; y++)
                for (var x = 0; x < cells; x++)
                {
                    var i = y * cells + x;
                    sprites[i] = Sprite.Create(sprite.texture,
                        new Rect(rect.x + x * width, rect.y + y * height, width, height),
                        Vector2.one * 0.5f, sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    var go = new GameObject("SoulFragment");
                    go.transform.SetParent(root.transform, false);
                    var piece = pieces[i] = go.AddComponent<SpriteRenderer>();
                    piece.sprite = sprites[i];
                    piece.sharedMaterial = source.sharedMaterial;
                    piece.sortingLayerID = source.sortingLayerID;
                    piece.sortingOrder = source.sortingOrder + 1;
                    piece.color = initialColor;
                    piece.flipX = source.flipX;
                    piece.flipY = source.flipY;
                    var offset = new Vector2((x + 0.5f) * width - sprite.pivot.x,
                        (y + 0.5f) * height - sprite.pivot.y) / sprite.pixelsPerUnit;
                    if (source.flipX) offset.x = -offset.x;
                    if (source.flipY) offset.y = -offset.y;
                    origins[i] = source.transform.TransformPoint(offset);
                    go.transform.SetPositionAndRotation(origins[i], initialRotation);
                    // 원래 플레이어를 부모로 두므로 localScale=1로 원본 크기를 유지한다.
                    var angle = i * 2.399963f;
                    directions[i] = (offset.normalized + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 0.45f).normalized;
                }
            source.forceRenderingOff = true;
        }

        private void Update()
        {
            BindFlow();
            if (startedAt < 0f) return;
            if (flow == null || !flow.IsSlowMotionActive || !flow.IsDefeatPending) { Clear(); return; }
            var delay = Mathf.Clamp(delaySeconds, 0f, MaxDelay);
            var t = Mathf.Clamp01((Time.unscaledTime - startedAt - delay) / (GameFlow.MaxSlowMotionSeconds - delay));
            for (var i = 0; i < pieces.Length; i++)
            {
                var renderer = pieces[i];
                renderer.transform.position = origins[i] + (Vector3)(directions[i] * Mathf.Clamp(scatterDistance, 0f, MaxDistance) * t)
                    + Vector3.up * (Mathf.Clamp(upwardDrift, 0f, MaxDrift) * t);
                renderer.transform.rotation = initialRotation * Quaternion.Euler(0f, 0f, Mathf.Clamp(spinDegrees, 0f, MaxSpin) * t * (i % 2 == 0 ? 1f : -1f));
                var color = initialColor;
                color.a *= 1f - t * t;
                renderer.color = color;
            }
        }

        private void Clear()
        {
            if (startedAt >= 0f && source != null) source.forceRenderingOff = priorRenderingOff;
            startedAt = -1f;
            if (root != null) Destroy(root);
            if (sprites != null) foreach (var sprite in sprites) if (sprite != null) Destroy(sprite);
            root = null;
            pieces = null;
            sprites = null;
        }

        private void OnDisable()
        {
            if (flow != null)
            {
                flow.DefeatStarted -= Begin;
                flow.RunResetRequested -= Clear;
                flow.StateChanged -= StateChanged;
                flow = null;
            }
            Clear();
        }
    }
}
