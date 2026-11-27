using UnityEngine;
using SoulShift.Enemies;

namespace SoulShift.Player
{
    /// <summary>판정이 없는 프레임 재생기. 소유자를 잃거나 비활성화하면 잔류하지 않는다.</summary>
    public sealed class BossActionSprite : MonoBehaviour
    {
        private Sprite[] frames;
        private SpriteRenderer display;
        private GameObject owner;
        private float age, fps;
        private bool automatic;
        public SpriteRenderer Display => display;
        public static BossActionSprite Create(string name, Sprite[] frames, Vector2 position,
            float diameter, GameObject owner, int orderOffset, bool automatic = true, float fps = 20f)
        {
            if (frames == null || frames.Length == 0 || frames[0] == null || owner == null) return null;
            var go = new GameObject(name);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.scene);
            var fx = go.AddComponent<BossActionSprite>();
            fx.frames = frames; fx.owner = owner; fx.automatic = automatic; fx.fps = Mathf.Max(1f,fps);
            fx.display = go.AddComponent<SpriteRenderer>();
            var body = BodyOf(owner);
            if (body != null) { fx.display.sortingLayerID = body.sortingLayerID; fx.display.sortingOrder = body.sortingOrder + orderOffset; }
            go.transform.position = position;
            fx.Sample(0f); fx.SetDiameter(diameter);
            return fx;
        }
        public static SpriteRenderer BodyOf(GameObject owner)
        {
            var actor=owner.GetComponentInChildren<EnemyAnimator2D>();
            return actor!=null?actor.GetComponent<SpriteRenderer>():owner.GetComponentInChildren<SpriteRenderer>();
        }
        public void SetDiameter(float diameter)
        {
            var bounds = display.sprite.bounds.size;
            transform.localScale = Vector3.one * Mathf.Max(0.01f,diameter) / (Mathf.Max(bounds.x,bounds.y)*0.875f);
        }
        public void Sample(float seconds)
        {
            if (display == null || frames == null || frames.Length == 0) return;
            display.sprite = frames[Mathf.Clamp(Mathf.FloorToInt(seconds*fps),0,frames.Length-1)];
        }
        public void Close()
        {
            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject); else DestroyImmediate(gameObject);
        }
        private void Update()
        {
            if (owner == null || !owner.activeInHierarchy) { Close(); return; }
            if (!automatic || Time.timeScale <= 0f) return;
            age += Time.deltaTime;
            if (age >= frames.Length/fps) { Close(); return; }
            Sample(age);
        }
    }
}
