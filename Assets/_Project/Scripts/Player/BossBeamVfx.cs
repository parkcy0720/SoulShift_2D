using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>
    /// 광선 VFX: 몸통 타일(같은 프레임을 +X로 이어 붙임) + 선택적 발사구·착탄. 추적 광선과 감시안 광선이 쓴다.
    /// 표시만 하고 판정은 하지 않는다. 몸통은 Tiled 스프라이트라 길이가 타일 폭(1.5유닛)의 배수가 아니어도 이음새 없이 반복되고 끝은 잘린다.
    /// 발사구는 시작점, 착탄은 끝점에 +X 기준으로 회전해 놓는다. 시간은 deltaTime(일시정지·슬로모션을 따른다).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossBeamVfx : MonoBehaviour
    {
        public const string ObjectName = "BossBeamVfx";

        private SpriteRenderer body;
        private SpriteRenderer origin;
        private SpriteRenderer impact;
        private Sprite[] bodyFrames;
        private Sprite[] originFrames;
        private Sprite[] impactFrames;
        private float fps;
        private float elapsed;
        private Vector2 bodySize;

        public Vector2 StartPoint { get; private set; }
        public Vector2 EndPoint { get; private set; }
        public float Length { get; private set; }
        public int BodyFrame { get; private set; }

        public SpriteRenderer Body => body;
        public SpriteRenderer Origin => origin;
        public SpriteRenderer Impact => impact;

        /// <summary>
        /// 광선을 만든다. 몸통 시트가 없으면 만들지 않고 null. 발사구·착탄 시트는 없어도 몸통만 만든다.
        /// lifetimeSeconds가 0 이상이면 그 시간 뒤 스스로 사라지고, 아니면 BossAttackVfx.Stop으로 지운다.
        /// </summary>
        public static BossBeamVfx Begin(GameObject owner, string tileSheet, string originSheet, string impactSheet, float fps,
            Vector2 start, Vector2 direction, float length, float width, int orderOffset = 2, float lifetimeSeconds = -1f,
            GameObject sortRef = null)
        {
            var tile = BossAttackVfx.LoadSheet(tileSheet);
            if (!BossAttackVfx.CanPlay || tile.Length == 0 || length <= 0.01f || direction.sqrMagnitude < 0.0001f) return null;

            direction.Normalize();
            var degrees = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            BossAttackVfx.SortOf(sortRef != null ? sortRef : owner, out var layerId, out var order);
            order += orderOffset;

            var go = new GameObject(ObjectName);
            go.transform.position = start;
            var fx = go.AddComponent<BossBeamVfx>();
            fx.fps = fps;
            fx.bodyFrames = tile;
            fx.originFrames = string.IsNullOrEmpty(originSheet) ? new Sprite[0] : BossAttackVfx.LoadSheet(originSheet);
            fx.impactFrames = string.IsNullOrEmpty(impactSheet) ? new Sprite[0] : BossAttackVfx.LoadSheet(impactSheet);

            // 몸통: 시작점에서 끝점까지의 중앙에 놓고 가로(길이)만 Tiled로 늘린다. 폭은 세로 배율로 맞춘다(타일 자체는 늘리지 않는다).
            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(go.transform, false);
            bodyGo.transform.SetPositionAndRotation(start + direction * (length * 0.5f), Quaternion.Euler(0f, 0f, degrees));
            fx.body = bodyGo.AddComponent<SpriteRenderer>();
            fx.body.drawMode = SpriteDrawMode.Tiled;
            fx.body.tileMode = SpriteTileMode.Continuous;
            fx.body.sortingLayerID = layerId;
            fx.body.sortingOrder = order;
            var tileHeight = Mathf.Max(0.01f, tile[0].rect.height / tile[0].pixelsPerUnit);
            fx.bodySize = new Vector2(length, tileHeight);
            fx.body.size = fx.bodySize;
            bodyGo.transform.localScale = new Vector3(1f, Mathf.Max(0.1f, width) / tileHeight, 1f);

            fx.origin = fx.AddEnd("Origin", start, degrees, layerId, order + 1, fx.originFrames);
            fx.impact = fx.AddEnd("Impact", start + direction * length, degrees, layerId, order + 1, fx.impactFrames);

            fx.StartPoint = start;
            fx.EndPoint = start + direction * length;
            fx.Length = length;
            fx.Apply(0);

            var owned = owner != null ? owner.scene : default;
            if (owned.IsValid() && go.scene != owned) SceneManager.MoveGameObjectToScene(go, owned);
            BossVfxLifetime.Bind(go, owner, lifetimeSeconds);
            return fx;
        }

        private SpriteRenderer AddEnd(string name, Vector2 position, float degrees, int layerId, int order, Sprite[] frames)
        {
            if (frames == null || frames.Length == 0) return null;
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            child.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, degrees));
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = layerId;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            Apply((int)(elapsed * fps));
        }

        private void Apply(int tick)
        {
            BodyFrame = bodyFrames.Length > 0 ? tick % bodyFrames.Length : 0;
            if (body != null)
            {
                body.sprite = bodyFrames[BodyFrame];
                // Tiled 모드에서는 sprite를 바꾸면 size가 스프라이트 원래 크기로 초기화된다. 프레임마다 길이를 다시 지정해야 광선이 한 칸으로 줄지 않는다.
                body.size = bodySize;
            }

            if (origin != null && originFrames.Length > 0) origin.sprite = originFrames[tick % originFrames.Length];
            if (impact != null && impactFrames.Length > 0) impact.sprite = impactFrames[tick % impactFrames.Length];
        }
    }
}
