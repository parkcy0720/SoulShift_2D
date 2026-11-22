using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 열 수 있는 보스 상자에 "좋은 보상이 들어 있다"는 느낌을 주는 금빛 연출.
    /// 뒤쪽의 깜빡이는 빛무리, 서로 반대로 천천히 도는 빛줄기 두 겹, 위로 떠오르며 반짝이는 별가루로 이루어진다.
    /// BossChest.CanOpen일 때만 보이고, 열렸거나 선택 중이거나 소비되면 꺼진다. 일시정지(timeScale 0)에서는 멈춘다.
    /// 그림은 모두 코드로 만든 그라데이션이라 별도 에셋이 없다. 크기·속도·개수는 Inspector에서 조정한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossChestGlow : MonoBehaviour
    {
        private const int BackOrder = -4;  // 빛무리·빛줄기: 상자 그림(-2)과 외곽선(-3) 뒤
        private const int FrontOrder = -1; // 별가루: 상자 위, 캐릭터(0) 아래

        private static Sprite haloSprite;
        private static Sprite raySprite;
        private static Sprite sparkleSprite;

        [Header("빛무리")]
        [SerializeField] private Color color = new Color(1f, 0.82f, 0.35f, 1f);
        [SerializeField, Min(0.5f)] private float haloDiameter = 3.6f;
        [SerializeField, Range(0f, 1f)] private float haloMinAlpha = 0.25f;
        [SerializeField, Range(0f, 1f)] private float haloMaxAlpha = 0.6f;
        [SerializeField, Min(0.2f)] private float haloPeriodSeconds = 1.6f;

        [Header("빛줄기")]
        [SerializeField, Min(0.5f)] private float rayDiameter = 5.2f;
        [SerializeField, Range(0f, 1f)] private float rayAlpha = 0.5f;
        [SerializeField] private float raySpinDegreesPerSecond = 18f;

        [Header("별가루")]
        [SerializeField, Range(0, 12)] private int sparkleCount = 7;
        [SerializeField, Min(0.2f)] private float sparkleLifeSeconds = 1.5f;
        [SerializeField, Min(0.1f)] private float sparkleRiseDistance = 1.3f;
        [SerializeField, Min(0.05f)] private float sparkleSize = 0.42f;
        [SerializeField] private float sparkleSpreadX = 1.3f;
        [SerializeField] private float sparkleSpreadY = 0.5f;

        private BossChest chest;
        private Transform root;
        private SpriteRenderer halo;
        private SpriteRenderer rayA;
        private SpriteRenderer rayB;
        private Sparkle[] sparkles;
        private float elapsed;
        private bool visible;

        private struct Sparkle
        {
            public SpriteRenderer renderer;
            public float age;
            public Vector2 start;
            public float spin;
        }

        private void Awake()
        {
            chest = GetComponent<BossChest>();

            // 부모의 비균등 스케일(0.9x0.7)을 되돌리는 뿌리를 두면 아래 연출은 월드 유닛 그대로 쓸 수 있다.
            var rootGo = new GameObject("ChestGlow");
            root = rootGo.transform;
            root.SetParent(transform, false);
            var parentScale = transform.lossyScale;
            root.localScale = new Vector3(
                1f / Mathf.Max(0.0001f, Mathf.Abs(parentScale.x)),
                1f / Mathf.Max(0.0001f, Mathf.Abs(parentScale.y)), 1f);

            // 상자 그림(BossChestSpawner.ChestSortingOrder = -2)과 캐릭터(0) 아래에 깔리도록 순서를 낮게 둔다.
            halo = Make("Halo", HaloSprite(), haloDiameter, BackOrder);
            rayA = Make("RaysA", RaySprite(), rayDiameter, BackOrder);
            rayB = Make("RaysB", RaySprite(), rayDiameter * 0.75f, BackOrder);

            sparkles = new Sparkle[sparkleCount];
            for (var i = 0; i < sparkles.Length; i++)
            {
                sparkles[i].renderer = Make("Sparkle" + i, SparkleSprite(), sparkleSize, FrontOrder);
                // 처음에는 나이를 흩어 놓아 한꺼번에 반짝이지 않게 한다.
                sparkles[i].age = sparkleLifeSeconds * i / Mathf.Max(1, sparkles.Length);
                Respawn(ref sparkles[i]);
            }

            SetVisible(false);
        }

        private SpriteRenderer Make(string objectName, Sprite sprite, float diameter, int order)
        {
            var go = new GameObject(objectName);
            go.transform.SetParent(root, false);
            go.transform.localScale = new Vector3(diameter, diameter, 1f);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void Update()
        {
            if (chest == null || root == null) return;
            if (!chest.CanOpen)
            {
                if (visible) SetVisible(false);
                return;
            }

            if (!visible) SetVisible(true);
            var dt = Time.deltaTime;
            elapsed += dt;

            var wave = 0.5f + 0.5f * Mathf.Sin(elapsed / haloPeriodSeconds * Mathf.PI * 2f);
            halo.color = Tint(Mathf.Lerp(haloMinAlpha, haloMaxAlpha, wave));

            // 빛줄기는 같은 박자로 살짝 밝아졌다 어두워지며 서로 반대로 돈다.
            var rayTint = Tint(rayAlpha * (0.7f + 0.3f * wave));
            rayA.color = rayTint;
            rayB.color = rayTint;
            rayA.transform.localRotation = Quaternion.Euler(0f, 0f, elapsed * raySpinDegreesPerSecond);
            rayB.transform.localRotation = Quaternion.Euler(0f, 0f, -elapsed * raySpinDegreesPerSecond * 1.4f + 22.5f);

            for (var i = 0; i < sparkles.Length; i++)
            {
                ref var s = ref sparkles[i];
                s.age += dt;
                if (s.age >= sparkleLifeSeconds) Respawn(ref s);

                var t = s.age / sparkleLifeSeconds;
                var pos = s.start + Vector2.up * (sparkleRiseDistance * t);
                s.renderer.transform.localPosition = new Vector3(pos.x, pos.y, 0f);
                s.renderer.transform.localRotation = Quaternion.Euler(0f, 0f, s.spin * t);
                // 나타났다 사라지는 모양(0→1→0)과 크기 변화.
                var fade = Mathf.Sin(t * Mathf.PI);
                s.renderer.color = Tint(fade, Color.Lerp(color, Color.white, 0.6f));
                var size = sparkleSize * (0.5f + 0.7f * fade);
                s.renderer.transform.localScale = new Vector3(size, size, 1f);
            }
        }

        private void Respawn(ref Sparkle s)
        {
            if (s.age >= sparkleLifeSeconds) s.age -= sparkleLifeSeconds;
            s.start = new Vector2(
                Random.Range(-sparkleSpreadX, sparkleSpreadX) * 0.5f,
                Random.Range(-sparkleSpreadY, sparkleSpreadY) * 0.5f - 0.2f);
            s.spin = Random.Range(-90f, 90f);
        }

        private Color Tint(float alpha) => Tint(alpha, color);

        private static Color Tint(float alpha, Color baseColor)
        {
            baseColor.a = Mathf.Clamp01(alpha);
            return baseColor;
        }

        private void SetVisible(bool value)
        {
            visible = value;
            if (halo != null) halo.enabled = value;
            if (rayA != null) rayA.enabled = value;
            if (rayB != null) rayB.enabled = value;
            if (sparkles == null) return;
            foreach (var s in sparkles)
                if (s.renderer != null) s.renderer.enabled = value;
        }

        // ---- 코드로 만드는 그림(공유) ----

        private static Sprite HaloSprite()
        {
            if (haloSprite != null) return haloSprite;
            return haloSprite = Bake("BossChestHalo", 64, (x, y, d, angle) =>
            {
                var a = Mathf.Clamp01(1f - d);
                return a * a;
            });
        }

        /// <summary>8갈래 빛줄기. 중심에서 멀수록 옅어진다.</summary>
        private static Sprite RaySprite()
        {
            if (raySprite != null) return raySprite;
            return raySprite = Bake("BossChestRays", 128, (x, y, d, angle) =>
            {
                var ray = Mathf.Max(0f, Mathf.Cos(angle * 4f)); // 4*2 = 8갈래
                ray = Mathf.Pow(ray, 6f);
                var falloff = Mathf.Clamp01(1f - d);
                return ray * falloff * falloff;
            });
        }

        /// <summary>네 갈래 반짝이는 별. 가운데가 가장 밝다.</summary>
        private static Sprite SparkleSprite()
        {
            if (sparkleSprite != null) return sparkleSprite;
            return sparkleSprite = Bake("BossChestSparkle", 32, (x, y, d, angle) =>
            {
                var cross = Mathf.Max(Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 2f)), 14f), 0f);
                var core = Mathf.Clamp01(1f - d * 3f);
                var falloff = Mathf.Clamp01(1f - d);
                return Mathf.Clamp01(cross * falloff + core);
            });
        }

        private delegate float Shade(int x, int y, float distance01, float angleRadians);

        private static Sprite Bake(string spriteName, int size, Shade shade)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = spriteName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var center = (size - 1) * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = x - center;
                    var dy = y - center;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy) / center;
                    var alpha = distance > 1f ? 0f : Mathf.Clamp01(shade(x, y, distance, Mathf.Atan2(dy, dx)));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
