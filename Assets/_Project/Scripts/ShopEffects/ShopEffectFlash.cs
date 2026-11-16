using UnityEngine;

namespace SoulShift.ShopEffects
{
    /// <summary>
    /// 상점 효과의 자리 표시자 표시(원)를 일정 시간 키우며 흐리게 한 뒤 스스로 지운다. 시간은 scaled deltaTime이라 일시정지 중에는 멈춘다.
    /// 아트(#431) 교체 지점: <see cref="CircleSprite"/>와 색을 에셋으로 바꾸면 된다.
    /// </summary>
    internal sealed class ShopEffectFlash : MonoBehaviour
    {
        private static Sprite circle;

        private SpriteRenderer sprite;
        private float duration;
        private float elapsed;
        private float startScale;
        private float endScale;
        private Color color;

        internal static Sprite CircleSprite
        {
            get
            {
                if (circle != null) return circle;
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                var pixels = new Color32[size * size];
                var center = (size - 1) * 0.5f;
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                        var alpha = Mathf.Clamp01(center + 0.5f - distance);
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                }

                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                circle = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
                circle.hideFlags = HideFlags.HideAndDontSave;
                return circle;
            }
        }

        /// <summary>지름 startDiameter에서 endDiameter(월드 유닛)로 duration초 동안 변하며 사라지는 원을 만든다.</summary>
        internal static ShopEffectFlash Spawn(Vector2 position, Color color, float startDiameter, float endDiameter, float duration, int sortingOrder)
        {
            var go = new GameObject("ShopEffectFlash");
            go.transform.position = position;
            var flash = go.AddComponent<ShopEffectFlash>();
            flash.sprite = go.AddComponent<SpriteRenderer>();
            flash.sprite.sprite = CircleSprite;
            flash.sprite.sortingOrder = sortingOrder;
            flash.color = color;
            flash.duration = Mathf.Max(0.01f, duration);
            flash.startScale = startDiameter;
            flash.endScale = endDiameter;
            flash.Apply(0f);
            return flash;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                Destroy(gameObject);
                return;
            }

            Apply(elapsed / duration);
        }

        private void Apply(float t)
        {
            var scale = Mathf.Lerp(startScale, endScale, t);
            transform.localScale = new Vector3(scale, scale, 1f);
            var c = color;
            c.a = color.a * (1f - t);
            sprite.color = c;
        }
    }
}
