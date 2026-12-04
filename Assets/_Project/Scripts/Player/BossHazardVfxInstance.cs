using SoulShift.Bosses;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>판정 범위에 맞춘 1회 표시. Collider·피해·움직임 로직은 없다.</summary>
    public sealed class BossHazardVfxInstance : MonoBehaviour
    {
        private Sprite[] frames;
        private float fps;
        private float elapsed;
        private SpriteRenderer body;
        private SpriteRenderer[] caps;
        private Vector2 tiledSize;
        private LineRenderer impactRim;
        private Material rimMaterial;
        public int CurrentFrame { get; private set; }
        public SpriteRenderer Body => body;

        public static BossHazardVfxInstance Create(BossHazardVfxLibrary library, BossHazardShape shape, GameObject owner)
        {
            var frames = shape.Kind == BossHazardKind.Circle ? library.furnace : shape.Kind == BossHazardKind.Band ? library.beam : library.rift;
            if (frames == null || frames.Length == 0 || frames[0] == null) return null;
            var go = new GameObject("BossHazardFx_" + shape.Kind);
            if (owner != null && owner.scene.IsValid()) SceneManager.MoveGameObjectToScene(go, owner.scene);
            var fx = go.AddComponent<BossHazardVfxInstance>();
            fx.frames = frames;
            fx.fps = Mathf.Max(1f, shape.Kind == BossHazardKind.Circle ? library.furnaceFps : shape.Kind == BossHazardKind.Band ? library.beamFps : library.riftFps);
            fx.body = new GameObject("Body").AddComponent<SpriteRenderer>();
            fx.body.transform.SetParent(go.transform, false);
            fx.body.sortingOrder = 2;
            fx.body.sprite = frames[0];
            var units = frames[0].rect.size / frames[0].pixelsPerUnit;
            var direction = shape.Direction.sqrMagnitude > .001f ? shape.Direction.normalized : Vector2.right;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            go.transform.position = shape.Center;
            if (shape.Kind == BossHazardKind.Circle)
            {
                fx.body.transform.localScale = new Vector3(shape.Radius * 2f / units.x, shape.Radius * 2f / units.y, 1f);
                fx.AddImpactRim(shape.Radius);
            }
            else if (shape.Kind == BossHazardKind.Band)
            {
                go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
                fx.body.drawMode = SpriteDrawMode.Tiled;
                fx.tiledSize = new Vector2(shape.Length, shape.Width);
                fx.body.size = fx.tiledSize;
                fx.caps = new[] { fx.AddCap(library.beamLeft, -1, shape), fx.AddCap(library.beamRight, 1, shape) };
            }
            else
            {
                // Rift 스프라이트는 하단 중앙 피벗/+Y. B Shape.Center는 판정 사각형의 중심이다.
                go.transform.position = shape.Center - direction * (shape.Length * .5f);
                go.transform.rotation = Quaternion.Euler(0f, 0f, angle - 90f);
                fx.body.transform.localScale = new Vector3(shape.Width / units.x, shape.Length / units.y, 1f);
            }
            BossVfxLifetime.Bind(go, owner);
            return fx;
        }

        private SpriteRenderer AddCap(Sprite sprite, int sign, BossHazardShape shape)
        {
            if (sprite == null) return null;
            var renderer = new GameObject(sign < 0 ? "LeftCap" : "RightCap").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.sprite = sprite;
            renderer.sortingOrder = body.sortingOrder + 1;
            float scale = Mathf.Min(shape.Width, shape.Length * .5f) / sprite.bounds.size.x;
            renderer.transform.localScale = new Vector3(scale, scale, 1f);
            float width = sprite.bounds.size.x * scale;
            renderer.transform.localPosition = new Vector3(sign * (shape.Length - width) * .5f, 0f, 0f);
            return renderer;
        }

        private void AddImpactRim(float radius)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            rimMaterial = new Material(shader);
            impactRim = new GameObject("CircleImpactRim").AddComponent<LineRenderer>();
            impactRim.transform.SetParent(transform, false);
            impactRim.sharedMaterial = rimMaterial;
            impactRim.useWorldSpace = false;
            impactRim.loop = true;
            impactRim.positionCount = 48;
            impactRim.startWidth = impactRim.endWidth = .07f;
            impactRim.sortingOrder = body.sortingOrder + 1;
            impactRim.startColor = impactRim.endColor = new Color(1f, .91f, .54f, 1f);
            for (int i = 0; i < impactRim.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / impactRim.positionCount;
                impactRim.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * Mathf.Max(0f, radius - .035f));
            }
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f || PlayerPauseRule.IsPresentationPaused()) return;
            elapsed += Time.deltaTime;
            int frame = Mathf.FloorToInt(elapsed * fps);
            if (frame >= frames.Length) { Remove(); return; }
            CurrentFrame = frame;
            body.sprite = frames[frame];
            if (body.drawMode == SpriteDrawMode.Tiled) body.size = tiledSize;
            if (impactRim != null)
            {
                impactRim.enabled = elapsed < .13f;
                impactRim.startColor = impactRim.endColor = new Color(1f, .91f, .54f, Mathf.Clamp01(1f - elapsed / .13f));
            }
            if (caps != null) foreach (var cap in caps) if (cap != null) cap.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - elapsed * fps / frames.Length));
        }

        public void Remove() { gameObject.SetActive(false); Destroy(gameObject); }
        private void OnDestroy() { if (rimMaterial != null) Destroy(rimMaterial); }
    }
}
