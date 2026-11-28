using UnityEngine;

namespace SoulShift.InspectorMap
{
    /// <summary>
    /// 발판을 밟은 순간의 "밟았구나" 표시(#636): 밟은 자리에서 퍼지는 고리와 플레이어 머리 위에 튀어 오르는 느낌표.
    /// 시간은 발판 효과의 Tick으로만 흘러 일시정지·맵 전환 중에는 멈춘다. 크기·시간은 임시 연출값이다.
    /// </summary>
    internal sealed class InspectorPlateStepFx
    {
        private const float Seconds = .6f, RingSeconds = .45f, PopSeconds = .12f, FadeSeconds = .15f;
        private const float RingStartDiameter = 1.2f, RingEndDiameter = 3.2f, AlertHeight = 1.15f;
        private const int RingPixels = 40, PixelsPerUnit = 32;
        private static readonly Color RingColor = new Color(1f, .83f, .3f, 1f);
        private static Sprite ringSprite;

        private readonly SpriteRenderer ring, alert;
        private readonly Transform follow;
        private float elapsed = Seconds;

        public InspectorPlateStepFx(Transform root, Transform player, Sprite alertSprite, Material ringMaterial, int ringLayer, int ringOrder)
        {
            follow = player;
            ring = Create(root, "PlateStepRing", Ring());
            ring.sharedMaterial = ringMaterial;
            ring.sortingLayerID = ringLayer;
            ring.sortingOrder = ringOrder;
            alert = Create(root, "PlateStepAlert", alertSprite);
            // 느낌표는 캐릭터 위에 그린다.
            var body = player != null ? player.GetComponentInChildren<SpriteRenderer>() : null;
            alert.sortingLayerID = body != null ? body.sortingLayerID : ringLayer;
            alert.sortingOrder = (body != null ? body.sortingOrder : ringOrder) + 100;
        }

        public void Play(Vector2 at)
        {
            elapsed = 0f;
            ring.transform.position = at;
            ring.enabled = true;
            alert.enabled = alert.sprite != null;
            Draw();
        }

        public void Tick(float seconds)
        {
            if (elapsed >= Seconds) return;
            elapsed = Mathf.Min(Seconds, elapsed + seconds);
            Draw();
        }

        private void Draw()
        {
            var spread = Mathf.Clamp01(elapsed / RingSeconds);
            var eased = 1f - (1f - spread) * (1f - spread);
            var diameter = Mathf.Lerp(RingStartDiameter, RingEndDiameter, eased);
            ring.transform.localScale = Vector3.one * (diameter / ((float)RingPixels / PixelsPerUnit));
            ring.color = new Color(RingColor.r, RingColor.g, RingColor.b, 1f - spread);
            if (spread >= 1f) ring.enabled = false;

            if (elapsed >= Seconds)
            {
                alert.enabled = false;
                return;
            }

            // 작게 시작해 한 번 크게 튄 뒤 제 크기로 돌아온다.
            var pop = Mathf.Clamp01(elapsed / PopSeconds);
            var scale = pop < 1f ? Mathf.Lerp(.4f, 1.3f, pop) : Mathf.Lerp(1.3f, 1f, Mathf.Clamp01((elapsed - PopSeconds) / PopSeconds));
            alert.transform.localScale = Vector3.one * scale;
            if (follow != null)
                alert.transform.position = follow.position + new Vector3(0f, AlertHeight + .2f * Mathf.Sin(pop * Mathf.PI * .5f), 0f);
            alert.color = new Color(1f, 1f, 1f, Mathf.Clamp01((Seconds - elapsed) / FadeSeconds));
        }

        private static SpriteRenderer Create(Transform root, string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.enabled = false;
            return renderer;
        }

        // 두께 3px의 픽셀 고리. 한 번만 만들어 함께 쓴다.
        private static Sprite Ring()
        {
            if (ringSprite != null) return ringSprite;
            var texture = new Texture2D(RingPixels, RingPixels, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var half = RingPixels * .5f;
            for (var y = 0; y < RingPixels; y++)
            for (var x = 0; x < RingPixels; x++)
            {
                var distance = new Vector2(x + .5f - half, y + .5f - half).magnitude;
                texture.SetPixel(x, y, distance <= half && distance >= half - 3f ? Color.white : Color.clear);
            }

            texture.Apply();
            ringSprite = Sprite.Create(texture, new Rect(0, 0, RingPixels, RingPixels), new Vector2(.5f, .5f), PixelsPerUnit);
            ringSprite.hideFlags = HideFlags.DontSave;
            return ringSprite;
        }
    }
}
