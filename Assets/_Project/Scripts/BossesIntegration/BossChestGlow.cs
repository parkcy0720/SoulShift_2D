using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 열 수 있는 보스 상자 뒤에서 은은하게 깜빡이는 금빛 빛무리(상자가 작아 눈에 안 띄는 문제 보완).
    /// BossChest.CanOpen일 때만 보이고, 열렸거나 선택 중이거나 소비되면 꺼진다. 일시정지(timeScale 0)에서는 멈춘다.
    /// 빛무리 그림은 코드로 만든 부드러운 원형 그라데이션이라 별도 에셋이 없다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossChestGlow : MonoBehaviour
    {
        private const int TextureSize = 64;

        private static Sprite sharedSprite;

        [SerializeField] private Color color = new Color(1f, 0.82f, 0.35f, 1f);
        [SerializeField, Min(0.5f)] private float diameter = 3.4f;
        [SerializeField, Range(0f, 1f)] private float minAlpha = 0.22f;
        [SerializeField, Range(0f, 1f)] private float maxAlpha = 0.55f;
        [SerializeField, Min(0.2f)] private float periodSeconds = 1.6f;
        [SerializeField] private int sortingOrder = 4;

        private BossChest chest;
        private SpriteRenderer glow;
        private float elapsed;

        private void Awake()
        {
            chest = GetComponent<BossChest>();

            var go = new GameObject("ChestGlow");
            go.transform.SetParent(transform, false);
            // 부모의 비균등 스케일(0.9x0.7)을 되돌려 원이 찌그러지지 않게 한다.
            var parentScale = transform.lossyScale;
            go.transform.localScale = new Vector3(
                diameter / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
                diameter / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);

            glow = go.AddComponent<SpriteRenderer>();
            glow.sprite = GlowSprite();
            glow.sortingOrder = sortingOrder;
            glow.enabled = false;
        }

        private void Update()
        {
            if (chest == null || glow == null) return;
            if (!chest.CanOpen)
            {
                glow.enabled = false;
                return;
            }

            elapsed += Time.deltaTime;
            var wave = 0.5f + 0.5f * Mathf.Sin(elapsed / periodSeconds * Mathf.PI * 2f);
            var tint = color;
            tint.a = Mathf.Lerp(minAlpha, maxAlpha, wave);
            glow.color = tint;
            glow.enabled = true;
        }

        private static Sprite GlowSprite()
        {
            if (sharedSprite != null) return sharedSprite;

            var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
            {
                name = "BossChestGlow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var center = (TextureSize - 1) * 0.5f;
            for (var y = 0; y < TextureSize; y++)
            {
                for (var x = 0; x < TextureSize; x++)
                {
                    var distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / center;
                    var alpha = Mathf.Clamp01(1f - distance);
                    alpha *= alpha; // 가장자리로 갈수록 빠르게 옅어지게
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            sharedSprite = Sprite.Create(texture, new Rect(0, 0, TextureSize, TextureSize),
                new Vector2(0.5f, 0.5f), TextureSize);
            return sharedSprite;
        }
    }
}
