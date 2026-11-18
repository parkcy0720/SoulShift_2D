using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 스프라이트 프레임을 반복 재생하는 붙이는 연출(유도탄 본체, 감시안, 영혼 흡수 구역 등). 붙은 부모가 사라지면 함께 사라진다.
    /// 시간은 deltaTime이라 일시정지·슬로모션을 따른다. 프레임이 비면 아무것도 하지 않는다.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class SpriteLoopFx : MonoBehaviour
    {
        public const string ObjectName = "BossLoopFx";

        private Sprite[] frames;
        private float fps;
        private float elapsed;
        private SpriteRenderer spriteRenderer;

        public int CurrentFrame { get; private set; }
        public Sprite[] Frames => frames;

        /// <summary>parent 아래에 반복 연출을 만든다. frames가 비었거나 fps가 0 이하이면 만들지 않고 null.</summary>
        public static SpriteLoopFx Attach(Transform parent, Sprite[] frames, float fps, int sortingLayerId, int sortingOrder,
            float rotationDegrees = 0f, Vector2 localPosition = default)
        {
            if (parent == null || frames == null || frames.Length == 0 || fps <= 0f) return null;

            var go = new GameObject(ObjectName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.rotation = Quaternion.Euler(0f, 0f, rotationDegrees);
            // 부모 배율이 1이 아니어도 그림 크기는 규격(32 PPU)대로 보이게 맞춘다.
            var lossy = parent.lossyScale;
            go.transform.localScale = new Vector3(lossy.x != 0f ? 1f / Mathf.Abs(lossy.x) : 1f, lossy.y != 0f ? 1f / Mathf.Abs(lossy.y) : 1f, 1f);

            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
            var fx = go.AddComponent<SpriteLoopFx>();
            fx.frames = frames;
            fx.fps = fps;
            fx.spriteRenderer = renderer;
            fx.Apply(0);
            return fx;
        }

        /// <summary>그림 색조(감시안 충전 때 붉어지는 표시 등).</summary>
        public void SetColor(Color color)
        {
            if (spriteRenderer != null) spriteRenderer.color = color;
        }

        private void Update()
        {
            if (frames == null || frames.Length == 0) return;
            elapsed += Time.deltaTime;
            Apply((int)(elapsed * fps) % frames.Length);
        }

        private void Apply(int index)
        {
            CurrentFrame = index;
            if (spriteRenderer != null) spriteRenderer.sprite = frames[index];
        }
    }
}
