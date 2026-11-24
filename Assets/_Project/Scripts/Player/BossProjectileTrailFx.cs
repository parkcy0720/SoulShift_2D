using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>탄의 과거 위치에 남는 짧은 표시 전용 잔상. 판정·속도·수명에는 관여하지 않는다.</summary>
    [DisallowMultipleComponent]
    public sealed class BossProjectileTrailFx : MonoBehaviour
    {
        private SpriteRenderer body;
        private readonly SpriteRenderer[] ghosts = new SpriteRenderer[3];
        private readonly Vector3[] positions = new Vector3[9];
        private Material haloMaterial;
        private SpriteRenderer hunterAura;
        private float elapsed;

        public static void Attach(SpriteRenderer source)
        {
            AttachStyled(source, false);
        }

        public static void AttachHunter(SpriteRenderer source)
        {
            AttachStyled(source, true);
        }

        private static void AttachStyled(SpriteRenderer source, bool hunter)
        {
            if (source == null || source.GetComponent<BossProjectileTrailFx>() != null) return;
            var fx = source.gameObject.AddComponent<BossProjectileTrailFx>();
            fx.body = source;
            // 외곽 장식은 비접촉이다. 감찰관은 빈 고리, 사냥꾼은 탄 모양의 잔광을 쓴다.
            var shader = Shader.Find("Sprites/Default");
            if (hunter)
            {
                var child = new GameObject("ProjectileHalo");
                child.transform.SetParent(source.transform, false);
                child.transform.localScale = Vector3.one * 1.45f;
                fx.hunterAura = child.AddComponent<SpriteRenderer>();
                fx.hunterAura.sprite = source.sprite;
                fx.hunterAura.color = new Color(.65f, 1f, 1f, .4f);
                fx.hunterAura.sortingLayerID = source.sortingLayerID;
                fx.hunterAura.sortingOrder = source.sortingOrder - 1;
            }
            else if (shader != null)
            {
                fx.haloMaterial = new Material(shader);
                fx.AddHalo(source, "ProjectileHaloOutline", .18f, new Color(.09f, .035f, .13f, .95f), -2);
                fx.AddHalo(source, "ProjectileHalo", .075f, new Color(1f, .86f, .42f, .95f), -1);
            }
            for (int i = 0; i < fx.positions.Length; i++) fx.positions[i] = source.transform.position;
            for (int i = 0; i < fx.ghosts.Length; i++)
            {
                var child = new GameObject("ProjectileTrail_" + i);
                child.transform.SetParent(source.transform, false);
                child.transform.localScale = Vector3.one * (1f - i * .18f);
                var ghost = child.AddComponent<SpriteRenderer>();
                ghost.sortingLayerID = source.sortingLayerID;
                ghost.sortingOrder = source.sortingOrder - 1 - i;
                ghost.color = new Color(1, 1, 1, i == 0 ? .65f : i == 1 ? .4f : .22f);
                fx.ghosts[i] = ghost;
            }
        }

        private void AddHalo(SpriteRenderer source, string name, float width, Color color, int order)
        {
            var child = new GameObject(name);
            child.transform.SetParent(source.transform, false);
            var ring = child.AddComponent<LineRenderer>();
            ring.sharedMaterial = haloMaterial;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 16;
            ring.startWidth = ring.endWidth = width;
            ring.startColor = ring.endColor = color;
            ring.sortingLayerID = source.sortingLayerID;
            ring.sortingOrder = source.sortingOrder + order;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / ring.positionCount;
                float radius = i % 2 == 0 ? .95f : .84f;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }

        private void LateUpdate()
        {
            if (body == null || Time.timeScale <= 0f || Time.deltaTime <= 0f) return;
            if (hunterAura != null) hunterAura.sprite = body.sprite;
            elapsed += Time.deltaTime;
            if (elapsed >= .04f)
            {
                elapsed = 0f;
                for (int i = positions.Length - 1; i > 0; i--) positions[i] = positions[i - 1];
                positions[0] = body.transform.position;
            }
            for (int i = 0; i < ghosts.Length; i++)
            {
                ghosts[i].sprite = body.sprite;
                ghosts[i].transform.position = positions[2 + i * 3];
            }
        }

        private void OnDisable() { SetVisible(false); }
        private void OnEnable() { SetVisible(true); }
        private void SetVisible(bool visible)
        {
            foreach (var ghost in ghosts) if (ghost != null) ghost.enabled = visible;
            if (hunterAura != null) hunterAura.enabled = visible;
            foreach (var ring in GetComponentsInChildren<LineRenderer>(true)) ring.enabled = visible;
        }
        private void OnDestroy() { if (haloMaterial != null) Destroy(haloMaterial); }
    }
}
