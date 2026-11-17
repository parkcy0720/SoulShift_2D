using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 순간이동 자취 연출(#415·#431). 출발점에서 도착점까지 보라색 돌진 줄기를 늘여 보이고 서서히 사라진다.
    /// 그림은 기존 그림자 질주 연출(Assassin_ShadowDash_v1)을 Resources로 복사해 재사용한다(새로 만들지 않는다).
    /// 시간은 scaled deltaTime이라 일시정지 중에는 멈추고, 수명이 끝나면 스스로 지운다. 판정·피해는 모른다.
    /// </summary>
    public sealed class PlayerTeleportTrail : MonoBehaviour
    {
        public const string SpriteResource = "shop_teleport_trail";
        public const string ObjectName = "PlayerTeleportTrail";

        private const float Lifetime = 0.3f;
        private const float MinDistance = 0.05f;
        private const float Thickness = 1f; // 줄기 두께(유닛). 길이에 상관없이 일정해 늘어나도 납작해지지 않는다.

        private static Sprite cachedSprite;
        private static bool spriteLoaded;

        private SpriteRenderer spriteRenderer;
        private float age;

        /// <summary>자취를 만든다. 이동 거리가 너무 짧거나 그림을 못 찾으면 만들지 않고 null.</summary>
        public static PlayerTeleportTrail Spawn(Vector2 from, Vector2 to, int sortingOrder = 40)
        {
            var offset = to - from;
            var distance = offset.magnitude;
            var sprite = LoadSprite();
            if (distance < MinDistance || sprite == null) return null;

            var go = new GameObject(ObjectName);
            go.transform.position = (from + to) * 0.5f;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg);
            var width = Mathf.Max(0.01f, sprite.bounds.size.x);
            go.transform.localScale = new Vector3(distance / width, Thickness / Mathf.Max(0.01f, sprite.bounds.size.y), 1f);

            var trail = go.AddComponent<PlayerTeleportTrail>();
            trail.spriteRenderer = go.AddComponent<SpriteRenderer>();
            trail.spriteRenderer.sprite = sprite;
            trail.spriteRenderer.sortingOrder = sortingOrder;
            return trail;
        }

        private static Sprite LoadSprite()
        {
            if (!spriteLoaded)
            {
                spriteLoaded = true;
                cachedSprite = Resources.Load<Sprite>(SpriteResource);
            }

            return cachedSprite;
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;

            age += Time.deltaTime;
            if (age >= Lifetime)
            {
                Destroy(gameObject);
                return;
            }

            var color = Color.white;
            color.a = 1f - age / Lifetime;
            spriteRenderer.color = color;
        }
    }
}
