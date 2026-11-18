using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>적 처치 파편 한 조각. 바깥으로 날아가며 회전하고 끝 40%에서 사라진다. deltaTime을 써서 일시정지·슬로모션을 따른다.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class DeathDebris : MonoBehaviour
    {
        public const string ObjectName = "EnemyDeathDebris";
        public const int MaxActive = 60;
        public const float Lifetime = 0.45f;

        private static int active;

        private SpriteRenderer spriteRenderer;
        private Vector2 velocity;
        private float spin;
        private float age;

        public static int ActiveCount => active;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetState() => active = 0;

        /// <summary>파편 하나를 만든다. 동시에 MaxActive개를 넘으면 만들지 않고 null.</summary>
        public static DeathDebris Spawn(Sprite sprite, Vector2 position, int sortingLayerId, int sortingOrder, Scene scene)
        {
            if (sprite == null || active >= MaxActive) return null;
            var go = new GameObject(ObjectName);
            go.transform.position = position;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingLayerID = sortingLayerId;
            renderer.sortingOrder = sortingOrder;
            var debris = go.AddComponent<DeathDebris>();
            var angle = Random.Range(0f, Mathf.PI * 2f);
            debris.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(2.5f, 4.5f);
            debris.spin = Random.Range(-360f, 360f);
            if (scene.IsValid() && go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
            return debris;
        }

        private void Awake() => spriteRenderer = GetComponent<SpriteRenderer>();

        private void OnEnable() => active++;

        private void OnDisable() => active = Mathf.Max(0, active - 1);

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= Lifetime) { Destroy(gameObject); return; }

            var dt = Time.deltaTime;
            transform.position += (Vector3)(velocity * dt);
            velocity *= Mathf.Exp(-4f * dt); // 위에서 본 시점이라 중력 대신 마찰로 속도를 줄인다.
            transform.Rotate(0f, 0f, spin * dt);
            var t = age / Lifetime;
            var color = spriteRenderer.color;
            color.a = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            spriteRenderer.color = color;
        }
    }
}
