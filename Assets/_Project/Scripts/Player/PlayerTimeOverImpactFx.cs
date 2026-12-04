using System;
using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>#685 착지의 먼지·충격파·파편. Struck를 구독하고 미리 만든 하나의 풀을 재사용한다. 실제 시간 기준으로 짧게 재생한다.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerTimeOverDeath))]
    public sealed class PlayerTimeOverImpactFx : MonoBehaviour
    {
        public const float MaxSeconds = 1f;
        public const float MaxRadius = 4f;
        public const int MaxDust = 12;
        public const int MaxDebris = 8;
        [SerializeField, Range(0.2f, MaxSeconds)] private float seconds = 0.65f;
        [SerializeField, Range(0.5f, MaxRadius)] private float radius = 2.2f;
        [SerializeField, Range(1, MaxDust)] private int dustCount = 10;
        [SerializeField, Range(0, MaxDebris)] private int debrisCount = 8;
        [SerializeField, Range(0f, 0.65f)] private float dustOpacity = 0.45f;
        [SerializeField] private Color ringColor = new Color(0.95f, 0.83f, 0.58f, 0.8f);
        [SerializeField] private Color dustColor = new Color(0.64f, 0.53f, 0.37f, 1f);
        [SerializeField] private Color debrisColor = new Color(0.38f, 0.32f, 0.23f, 1f);
        [Tooltip("먼지·파편의 그리기 순서(플레이어 기준). 양수면 캐릭터 위.")]
        [SerializeField] private int sortingOffset = 2;
        [Tooltip("바닥 충격파 링의 그리기 순서(플레이어 기준). 음수면 같은 곳의 보스·적 뒤(바닥 위)에 깔려 캐릭터를 가리지 않는다(#758과 같은 기준).")]
        [SerializeField] private int ringSortingOffset = -2;
        private bool wasPresentable = true;
        private PlayerTimeOverDeath victim;
        private GameFlow flow;
        private GameObject root;
        private SpriteRenderer ring;
        private readonly SpriteRenderer[] dust = new SpriteRenderer[MaxDust];
        private readonly SpriteRenderer[] debris = new SpriteRenderer[MaxDebris];
        private readonly Texture2D[] textures = new Texture2D[3];
        private readonly Sprite[] sprites = new Sprite[3];
        private float elapsed;
        private Vector3 center;
        public bool IsPlaying => root != null && root.activeSelf;
        public int PlayCount { get; private set; }

        private void Awake()
        {
            victim = GetComponent<PlayerTimeOverDeath>();
            root = new GameObject("TimeOverLandingFx");
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            sprites[0] = MakeSprite(128, 64, 0);
            sprites[1] = MakeSprite(16, 16, 1);
            sprites[2] = MakeSprite(4, 4, 2);
            ring = MakeRenderer("Shockwave", sprites[0], ringSortingOffset);
            for (var i = 0; i < MaxDust; i++) dust[i] = MakeRenderer("Dust", sprites[1], sortingOffset);
            for (var i = 0; i < MaxDebris; i++) debris[i] = MakeRenderer("Debris", sprites[2], sortingOffset);
            root.SetActive(false);
        }

        private SpriteRenderer MakeRenderer(string label, Sprite sprite, int offset)
        {
            var go = new GameObject(label);
            go.transform.SetParent(root.transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            var source = GetComponent<SpriteRenderer>();
            renderer.sortingLayerID = source != null ? source.sortingLayerID : 0;
            renderer.sortingOrder = (source != null ? source.sortingOrder : 0) + offset;
            return renderer;
        }

        private Sprite MakeSprite(int width, int height, int kind)
        {
            var texture = textures[kind] = new Texture2D(width, height, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "TimeOverImpact" + kind };
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                {
                    var dx = (x + 0.5f) / width * 2f - 1f;
                    var dy = (y + 0.5f) / height * 2f - 1f;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);
                    var visible = kind == 0 ? distance > 0.86f && distance < 0.99f
                        : kind == 1 ? distance < 0.82f + 0.10f * Mathf.Sin(x * 1.7f + y * 1.3f)
                        : x + y > 0 && x + y < 6;
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, visible ? 1f : 0f));
                }
            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f, 32f, 0, SpriteMeshType.FullRect);
        }

        private void OnEnable() { victim.Struck += Play; BindFlow(); }
        private void Start() => BindFlow();
        private void BindFlow()
        {
            if (flow != null || GameFlow.Instance == null) return;
            flow = GameFlow.Instance;
            flow.StateChanged += StateChanged;
            flow.RunResetRequested += Clear;
        }

        // TimeOver 자체의 정지는 점프 연출용이다. 메뉴·선택 등 다른 정지 이유가 겹치면 소리도 허용하지 않는다.
        internal static bool CanPresent(GameFlow current)
        {
            if (current == null) return Time.timeScale > 0f;
            if (current.IsPlaying) return true;
            if (!current.IsPausedFor(PauseReason.TimeOver)) return false;
            foreach (PauseReason reason in Enum.GetValues(typeof(PauseReason)))
                if (reason != PauseReason.TimeOver && current.IsPausedFor(reason)) return false;
            return true;
        }

        private void StateChanged(GameState previous, GameState next)
        {
            if (!CanPresent(flow)) Clear();
        }

        private void Play(string reason, Vector3 position)
        {
            if (!isActiveAndEnabled || !CanPresent(flow)) return;
            center = position;
            root.transform.position = center;
            root.transform.rotation = Quaternion.identity;
            elapsed = 0f;
            PlayCount++;
            root.SetActive(true);
            Draw(0f);
        }

        private void Update()
        {
            BindFlow();
            // 정지로 연출할 수 없게 되는 순간 한 번만 정리한다(정지 내내 매 프레임 StopMatching을 부르지 않는다).
            var presentable = CanPresent(flow);
            if (!presentable)
            {
                if (wasPresentable) Clear();
                wasPresentable = false;
                return;
            }

            wasPresentable = true;
            if (!IsPlaying) return;
            elapsed += Time.unscaledDeltaTime;
            var life = Mathf.Clamp(seconds, 0.2f, MaxSeconds);
            if (elapsed >= life) { root.SetActive(false); return; }
            Draw(elapsed / life);
        }

        private void Draw(float t)
        {
            var r = Mathf.Clamp(radius, 0.5f, MaxRadius);
            var spread = 1f - Mathf.Pow(1f - t, 3f);
            ring.transform.localPosition = Vector3.zero;
            ring.transform.localScale = Vector3.one * (r * 0.5f * Mathf.Lerp(0.12f, 1f, spread));
            var color = ringColor; color.a = Mathf.Clamp01(color.a) * (1f - t) * (1f - t); ring.color = color;
            for (var i = 0; i < MaxDust; i++)
            {
                var renderer = dust[i];
                renderer.enabled = i < Mathf.Clamp(dustCount, 1, MaxDust);
                var angle = i * 2.399963f;
                renderer.transform.localPosition = new Vector3(Mathf.Cos(angle) * r * spread * 0.75f,
                    Mathf.Sin(angle) * r * spread * 0.38f + 0.12f * Mathf.Sin(t * Mathf.PI), 0f);
                renderer.transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.5f, spread);
                color = dustColor; color.a = Mathf.Clamp(dustOpacity, 0f, 0.65f) * (1f - t); renderer.color = color;
            }
            for (var i = 0; i < MaxDebris; i++)
            {
                var renderer = debris[i];
                renderer.enabled = i < Mathf.Clamp(debrisCount, 0, MaxDebris);
                var angle = i * 2.399963f + 0.4f;
                renderer.transform.localPosition = new Vector3(Mathf.Cos(angle) * r * t,
                    Mathf.Sin(angle) * r * t * 0.48f + 0.5f * Mathf.Sin(t * Mathf.PI), 0f);
                renderer.transform.localRotation = Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 1f : -1f) * 240f * t);
                color = debrisColor; color.a = 1f - t * t; renderer.color = color;
            }
        }

        private static bool IsCue(string id) => id == PlayerTimeOverDeath.JumpSfxId || id == PlayerTimeOverDeath.SlamSfxId;
        private void Clear()
        {
            if (root != null) root.SetActive(false);
            elapsed = 0f;
            SoulSfx.StopMatching(IsCue);
        }
        private void OnDisable()
        {
            if (victim != null) victim.Struck -= Play;
            if (flow != null) { flow.StateChanged -= StateChanged; flow.RunResetRequested -= Clear; flow = null; }
            Clear();
        }
        private void OnDestroy()
        {
            if (root != null) Destroy(root);
            foreach (var sprite in sprites) if (sprite != null) Destroy(sprite);
            foreach (var texture in textures) if (texture != null) Destroy(texture);
        }
    }
}
