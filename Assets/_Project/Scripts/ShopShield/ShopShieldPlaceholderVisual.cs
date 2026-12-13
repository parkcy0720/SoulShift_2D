using UnityEngine;

namespace SoulShift.ShopShield
{
    /// <summary>
    /// 방어막 자리 표시자(#416). 쉴드 중에 플레이어 자식으로 반투명 원을 보여 준다. 에셋(#431, A)과 표시(D)가 정해지면
    /// 이 컴포넌트를 떼고 <see cref="ShopShieldEffect.Activated"/>/<see cref="ShopShieldEffect.Deactivated"/>/<see cref="ShopShieldEffect.Remaining"/>에 붙이면 된다.
    /// 만료 직전(마지막 <see cref="BlinkSeconds"/>초)에는 깜빡인다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ShopShieldEffect))]
    public sealed class ShopShieldPlaceholderVisual : MonoBehaviour
    {
        public const float BlinkSeconds = 1f;
        public const string VisualName = "ShieldPlaceholder";

        [SerializeField] private Color tint = new Color(0.4f, 0.7f, 1f, 0.4f);
        [SerializeField, Min(0.1f)] private float diameter = 2.2f;
        [SerializeField] private int sortingOrder = 50;

        // 방어막 에셋(#431): Resources/shop_shield_barrier(6프레임). 00~02는 나타나는 연출(1회), 02~05는 유지 반복. 없으면 아래 반투명 원을 쓴다.
        public const string BarrierSheet = "shop_shield_barrier";
        private const int AppearFrames = 3;
        private const float AppearFps = 14f;
        private const float LoopFps = 8f;

        private ShopShieldEffect effect;
        private GameObject visual;
        private SpriteRenderer spriteRenderer;
        private SpriteRenderer sparks;
        private Sprite sprite;
        private Texture2D texture;
        private Sprite[] barrier;
        private float shownAt;

        public bool IsShown => visual != null && visual.activeSelf;

        private void Awake() => effect = GetComponent<ShopShieldEffect>();

        private void OnEnable()
        {
            if (effect == null) effect = GetComponent<ShopShieldEffect>();
            effect.Activated += Show;
            effect.Deactivated += Hide;
            if (effect.IsActive) Show();
        }

        private void OnDisable()
        {
            if (effect != null)
            {
                effect.Activated -= Show;
                effect.Deactivated -= Hide;
            }

            Hide();
        }

        private void OnDestroy()
        {
            if (visual != null) Destroy(visual);
            if (sprite != null) Destroy(sprite);
            if (texture != null) Destroy(texture);
        }

        private void Update()
        {
            if (!IsShown) return;

            if (barrier != null) spriteRenderer.sprite = BarrierFrame(Time.time - shownAt);
            var blink = effect.Remaining < BlinkSeconds && Mathf.FloorToInt(Time.time * 8f) % 2 == 0;
            var color = barrier != null ? Color.white : tint;
            if (blink) color.a *= 0.4f;
            spriteRenderer.color = color;
            if (sparks != null)
            {
                var pulse = .65f + .35f * Mathf.Sin((Time.time - shownAt) * 6f);
                sparks.color = new Color(1f, 1f, 1f, color.a * pulse);
            }
        }

        private void Show()
        {
            if (effect.Host is Component hostComponent && hostComponent != null)
            {
                EnsureVisual();
                visual.transform.SetParent(hostComponent.transform, false);
                visual.transform.localPosition = Vector3.zero;
                shownAt = Time.time;
                visual.SetActive(true);
            }
        }

        /// <summary>경과 시간에 맞는 방어막 프레임. 나타나는 3프레임을 한 번 보이고 나머지 4프레임(02~05)을 반복한다.</summary>
        private Sprite BarrierFrame(float elapsed)
        {
            var appearSeconds = AppearFrames / AppearFps;
            if (elapsed < appearSeconds) return barrier[Mathf.Min(AppearFrames - 1, Mathf.FloorToInt(elapsed * AppearFps))];

            var loopCount = barrier.Length - (AppearFrames - 1);
            return barrier[AppearFrames - 1 + Mathf.FloorToInt((elapsed - appearSeconds) * LoopFps) % loopCount];
        }

        private static Sprite[] LoadBarrier()
        {
            var frames = Resources.LoadAll<Sprite>(BarrierSheet);
            if (frames.Length < AppearFrames + 1) return null;

            System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            return frames;
        }

        private void Hide()
        {
            if (visual != null) visual.SetActive(false);
        }

        private void EnsureVisual()
        {
            if (visual != null) return;

            barrier = LoadBarrier();
            if (barrier != null)
            {
                // 시트 프레임은 128px(4유닛)이라 방어막 지름(diameter)에 맞춰 줄인다. 같은 지름이라 피격 범위 설명이 바뀌지 않는다.
                visual = new GameObject(VisualName);
                visual.transform.localScale = Vector3.one * (diameter / barrier[0].bounds.size.x);
                spriteRenderer = visual.AddComponent<SpriteRenderer>();
                spriteRenderer.sprite = barrier[0];
                spriteRenderer.sortingOrder = sortingOrder;
                var sparkSprite = Resources.Load<Sprite>("shop_shield_sparks");
                if (sparkSprite != null)
                {
                    var overlay = new GameObject("ShieldSparks");
                    overlay.transform.SetParent(visual.transform, false);
                    overlay.transform.localScale = Vector3.one * (barrier[0].bounds.size.x / sparkSprite.bounds.size.x);
                    sparks = overlay.AddComponent<SpriteRenderer>();
                    sparks.sprite = sparkSprite;
                    sparks.sortingOrder = sortingOrder + 1;
                }
                return;
            }

            const int size = 64;
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
            var center = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;
                    var alpha = distance >= 1f ? 0f : Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0.7f, 0.95f, distance)) * Mathf.Clamp01((1f - distance) * 12f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.hideFlags = HideFlags.HideAndDontSave;

            visual = new GameObject(VisualName);
            visual.transform.localScale = Vector3.one * diameter;
            spriteRenderer = visual.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.color = tint;
            spriteRenderer.sortingOrder = sortingOrder;
        }
    }
}
