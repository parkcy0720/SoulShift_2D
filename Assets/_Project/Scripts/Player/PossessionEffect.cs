using System;
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 빙의가 확정되면 영혼의 이탈·정지·흡입과 새 육체의 8방향 기상을 순서대로 재생한다.
    /// 영혼→육체, 육체→육체 직접 전환 모두에서 재생한다. 연출 스프라이트가 없는 육체는 연출·무적 없이 바로 전환된다.
    /// 시간은 Time.deltaTime으로 세므로 일시정지 중에는 연출과 무적이 함께 멈춘다.
    /// </summary>
    [RequireComponent(typeof(PossessionSystem), typeof(PlayerStateController), typeof(PlayerMovement))]
    [RequireComponent(typeof(PlayerSpriteAnimator), typeof(SpriteRenderer))]
    [DefaultExecutionOrder(1000)]
    [DisallowMultipleComponent]
    public sealed class PossessionEffect : MonoBehaviour
    {
        private const int DirectionCount = 8;

        [Serializable]
        public sealed class Visual
        {
            [Tooltip("BodyDefinition.Id. 예: knight, test_knight")]
            public string bodyId;

            [Tooltip("방향 순서 S, SW, W, NW, N, NE, E, SE로 방향당 Frames Per Direction개씩, 위에서 아래 순서로 넣는다.")]
            public Sprite[] riseFrames = Array.Empty<Sprite>();

            [Tooltip("연출 스프라이트의 발바닥이 오브젝트 기준 어디에 오는지(유닛, 아래쪽이 음수). 평소 걷기 스프라이트의 발 위치에 맞춘다.")]
            public float feetOffsetY = -0.9f;
        }

        [Header("몸이 일어나는 연출")]
        [SerializeField] private Visual[] visuals = Array.Empty<Visual>();

        [Tooltip("방향 하나의 프레임 수. 스프라이트 시트의 열 수와 같다.")]
        [SerializeField, Min(1)] private int framesPerDirection = 6;

        [Tooltip("초당 프레임. 일어서기 시간은 프레임 수를 이 값으로 나눈 값이다.")]
        [SerializeField, Min(1f)] private float riseFps = 8f;


        [Tooltip("연출 중 무적으로 만든다. 확정 규칙이라 기본값은 켜짐.")]
        [SerializeField] private bool invincibleDuringEffect = true;

        [Header("영혼 이동 (시안 값)")]
        [SerializeField, Min(0.01f)] private float popSeconds = 0.37f;
        [SerializeField, Min(0f)] private float hoverSeconds = 0.15f;
        [SerializeField, Min(0.01f)] private float flightSeconds = 0.23f;
        [SerializeField, Min(0f)] private float popHeight = 0.75f;
        [SerializeField, Min(0f)] private float flightArc = 0.40f;
        [SerializeField, Min(0.01f)] private float spiritScale = 1.15f;
        [Tooltip("원래 영혼의 Walk 시트. S부터 8방향, 방향당 4프레임.")]
        [SerializeField] private Sprite[] spiritFrames = Array.Empty<Sprite>();
        [SerializeField] private Material spiritMaterial;

        [Header("장면 조명과 적 슬로우 (시안 값)")]
        [SerializeField] private Shader atmosphereShader;
        [SerializeField, Range(0f, 1f)] private float darkness = 0.42f;
        [SerializeField, Min(0.1f)] private float lightRadius = 1.65f;
        [SerializeField, Range(0.1f, 1f)] private float enemySpeedScale = 0.30f;
        [SerializeField, Min(0.1f)] private float enemySlowRadius = 9f;

        [Header("이펙트")]
        [SerializeField] private Sprite[] suctionFrames = Array.Empty<Sprite>();
        [SerializeField, Min(1f)] private float suctionFps = 10f;
        [SerializeField] private Vector2 suctionOffset;

        [SerializeField] private Sprite[] flashFrames = Array.Empty<Sprite>();
        [SerializeField, Min(1f)] private float flashFps = 10f;

        [Tooltip("연출 시작 후 가슴 반짝임이 시작되기까지의 시간(초). 시트에서 가슴이 빛나기 시작하는 프레임에 맞춘다.")]
        [SerializeField, Min(0f)] private float flashDelay = 0.125f;

        [SerializeField] private Vector2 flashOffset = new Vector2(0f, -0.4f);

        private readonly Dictionary<string, Visual> visualById = new Dictionary<string, Visual>();
        private PlayerStateController player;
        private PlayerMovement movement;
        private PlayerSpriteAnimator spriteAnimator;
        private SpriteRenderer mainRenderer;
        private SpriteRenderer bodyRenderer;
        private SpriteRenderer suctionRenderer;
        private SpriteRenderer flashRenderer;
        private GameFlow subscribedFlow;
        private Rigidbody2D body;
        private PlayerIdentityVisual identity;
        private PossessionStacks stacks;
        private PossessionAtmosphere atmosphere;
        private readonly PossessionEnemySlow enemySlow = new PossessionEnemySlow();
        private SpriteRenderer corpseRenderer;
        private SpriteRenderer markerRenderer;
        private SpriteRenderer spiritRenderer;
        private SpriteRenderer[] echoes;

        private Vector3 origin, peak, destination, chest;
        private Vector3 corpseScale;
        private Sprite originalSoul;
        private bool reachedBody;
        private float approachDuration;
        private float markerStartScale = 0.4f;
        private int beganFrame;
        private const int SpiritFramesPerDirection = 4;

        internal readonly struct CorpseShot
        {
            internal readonly Sprite Sprite;
            internal readonly Material Material;
            internal readonly Color Color;
            internal readonly Vector3 Position, Scale;
            internal readonly Quaternion Rotation;
            internal readonly bool FlipX, FlipY;
            internal readonly int Direction;

            private CorpseShot(SpriteRenderer source, int direction)
            {
                Sprite = source.sprite;
                Material = source.sharedMaterial;
                Color = source.color;
                Position = source.transform.position;
                Scale = source.transform.lossyScale;
                Rotation = source.transform.rotation;
                FlipX = source.flipX;
                FlipY = source.flipY;
                Direction = direction;
            }

            private CorpseShot(CorpseShot other, Color color)
            {
                Sprite = other.Sprite;
                Material = other.Material;
                Color = color;
                Position = other.Position;
                Scale = other.Scale;
                Rotation = other.Rotation;
                FlipX = other.FlipX;
                FlipY = other.FlipY;
                Direction = other.Direction;
            }

            internal CorpseShot WithColor(Color color) => new CorpseShot(this, color);

            internal static CorpseShot Capture(Component corpse)
            {
                if (corpse == null) return default;
                foreach (var source in corpse.GetComponentsInChildren<SpriteRenderer>())
                {
                    if (!source.enabled || source.sprite == null || source.color.a <= 0f) continue;
                    var animator = source.GetComponent<EnemyAnimator2D>();
                    var shot = new CorpseShot(source, animator != null ? animator.DirectionIndex : -1);
                    // 소멸 직전 깜빡임(#562) 중에 빙의해도 연출은 원래 불투명도로 시작한다.
                    var enemyCorpse = source.GetComponentInParent<EnemyCorpse>();
                    return enemyCorpse != null ? shot.WithColor(enemyCorpse.WithoutBlink(shot.Color)) : shot;
                }
                return default;
            }
        }

        private Visual active;
        private int direction;
        private float elapsed;
        private float duration;

        /// <summary>연출이 재생 중인지.</summary>
        public bool IsPlaying => active != null;

        internal float MarkerOpacity => reachedBody ? Ease((elapsed - approachDuration - 0.52f) / 0.19f) : 0f;

        private float Pop => Mathf.Max(0.01f, popSeconds);
        private float Hold => Mathf.Max(0f, hoverSeconds);
        private float Flight => Mathf.Max(0.01f, flightSeconds);

        /// <summary>연출이 끝까지 재생되고 자연스럽게 끝났을 때. 영혼 전환·재시작·게임 종료로 끊기면 호출되지 않는다.</summary>
        public event Action RiseFinished;

        /// <summary>이 육체로 빙의하면 연출이 재생되는지. 스킬 선택창이 연출이 끝나길 기다릴지 정할 때 쓴다.</summary>
        public bool WillPlayFor(BodyDefinition body) =>
            isActiveAndEnabled && body != null && visualById.ContainsKey(body.Id);

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            movement = GetComponent<PlayerMovement>();
            spriteAnimator = GetComponent<PlayerSpriteAnimator>();
            mainRenderer = GetComponent<SpriteRenderer>();
            body = GetComponent<Rigidbody2D>();
            identity = GetComponent<PlayerIdentityVisual>();

            foreach (var visual in visuals)
            {
                if (visual == null || string.IsNullOrEmpty(visual.bodyId)) continue;
                if (visual.riseFrames.Length != DirectionCount * framesPerDirection
                    || Array.Exists(visual.riseFrames, frame => frame == null))
                {
                    Debug.LogWarning($"{name}: PossessionEffect '{visual.bodyId}'의 Rise Frames는 {DirectionCount * framesPerDirection}개여야 합니다(현재 {visual.riseFrames.Length}개). 이 육체는 연출 없이 전환됩니다.", this);
                    continue;
                }

                visualById[visual.bodyId] = visual;
            }

            bodyRenderer = CreateRenderer("PossessionBody", 0);
            suctionRenderer = CreateRenderer("PossessionSuctionFx", 1);
            flashRenderer = CreateRenderer("PossessionFlashFx", 2);
            corpseRenderer = CreateRenderer("PossessionCorpse", 0);
            markerRenderer = CreateRenderer("PossessionReleasedHead", 4);
            spiritRenderer = CreateRenderer("PossessionSpirit", 5);
            echoes = new SpriteRenderer[5];
            for (int i = 0; i < echoes.Length; i++) echoes[i] = CreateRenderer("PossessionEcho" + i, 3);
            atmosphere = new PossessionAtmosphere(transform, atmosphereShader);
        }

        // GameFlow는 Awake에서 Instance를 정하므로 모든 Awake가 끝난 Start에서 구독한다. 해제는 OnDestroy에서 한다.
        private void Start()
        {
            var flow = GameFlow.Instance;
            if (flow == null) return;

            subscribedFlow = flow;
            flow.StateChanged += OnGameStateChanged;
        }

        private void OnDestroy()
        {
            if (subscribedFlow != null) subscribedFlow.StateChanged -= OnGameStateChanged;
            subscribedFlow = null;
            atmosphere?.Dispose();
        }

        private void OnEnable()
        {
            player.FormChanged += OnFormChanged;
            player.BodyDied += Cancel;
        }

        private void OnDisable()
        {
            player.FormChanged -= OnFormChanged;
            player.BodyDied -= Cancel;
            Cancel();
        }

        private SpriteRenderer CreateRenderer(string childName, int orderOffset)
        {
            var child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = mainRenderer.sortingLayerID;
            renderer.sortingOrder = mainRenderer.sortingOrder + orderOffset;
            renderer.enabled = false;
            return renderer;
        }

        internal void Begin(BodyDefinition definition, PossessionKind kind, Vector2 position, CorpseShot corpse)
        {
            // 50스택 스킨이 등록돼 있으면 스킨 빙의 연출을 쓴다.
            if (stacks == null) TryGetComponent(out stacks);
            active = visualById.TryGetValue(PossessionStackSkin.PreferredId(stacks, definition), out var skinned)
                ? skinned
                : visualById[definition.Id];
            destination = new Vector3(position.x, position.y, transform.position.z);
            chest = destination + (Vector3)flashOffset;
            originalSoul = kind == PossessionKind.FromSoul ? mainRenderer.sprite : null;
            bool fromBody = kind == PossessionKind.FromBody;
            origin = transform.position;
            markerRenderer.sprite = null;
            if (fromBody && identity != null && identity.TryGetSoulMarker(out var marker, out var markerMaterial, out var markerPosition, out var markerScale))
            {
                markerRenderer.sprite = marker;
                markerRenderer.sharedMaterial = markerMaterial;
                origin = markerPosition;
                markerStartScale = markerScale;
            }
            else if (fromBody) origin += Vector3.up * 1.45f;

            direction = corpse.Sprite != null && corpse.Direction >= 0
                ? corpse.Direction : PlayerSpriteAnimator.DirectionIndex(movement.FacingDirection);
            float side = Mathf.Sign(destination.x - origin.x);
            peak = origin + new Vector3(0.30f * side, fromBody ? popHeight : popHeight * 0.5f);
            approachDuration = Pop + Hold + Flight;
            duration = approachDuration + framesPerDirection / Mathf.Max(1f, riseFps);
            elapsed = 0f;
            beganFrame = Time.frameCount;
            reachedBody = false;
            player.IsPossessionAnimating = true;
            player.PossessionProtection = invincibleDuringEffect;
            body.linearVelocity = Vector2.zero;

            spriteAnimator.SetVisualOverride(true);
            mainRenderer.enabled = false;
            spiritRenderer.sharedMaterial = spiritMaterial != null ? spiritMaterial : mainRenderer.sharedMaterial;
            foreach (var echo in echoes) echo.sharedMaterial = spiritRenderer.sharedMaterial;
            corpseRenderer.sprite = corpse.Sprite;
            if (corpse.Sprite != null)
            {
                corpseRenderer.sharedMaterial = corpse.Material;
                corpseRenderer.color = corpse.Color;
                corpseRenderer.flipX = corpse.FlipX;
                corpseRenderer.flipY = corpse.FlipY;
                corpseRenderer.transform.SetPositionAndRotation(corpse.Position, corpse.Rotation);
                corpseScale = corpse.Scale;
                corpseRenderer.enabled = true;
            }
            UpdateEnemySlow();
            Render();
        }

        private void OnFormChanged(PlayerForm form)
        {
            if (form == PlayerForm.Soul) Cancel();
        }

        private void OnGameStateChanged(GameState previous, GameState next)
        {
            if (next != GameState.Play && next != GameState.Pause) Cancel();
        }

        private void UpdateEnemySlow()
        {
            enemySlow.Apply(destination, enemySlowRadius, enemySpeedScale);
        }

        private void Update()
        {
            if (!IsPlaying) return;
            if (player.IsGameOverRequested) { Cancel(); return; }
            if (beganFrame == Time.frameCount || PlayerPauseRule.IsPresentationPaused()) return;

            elapsed += Time.deltaTime;
            if (!reachedBody && elapsed >= approachDuration) Arrive();
            if (elapsed < duration)
            {
                UpdateEnemySlow();
                return;
            }
            Cancel();
            RiseFinished?.Invoke();
        }

        private void LateUpdate()
        {
            if (IsPlaying) Render();
        }

        private void Arrive()
        {
            reachedBody = true;
            body.position = destination;
            body.linearVelocity = Vector2.zero;
            transform.position = destination;
            movement.FaceDirection(direction);
            corpseRenderer.enabled = false;
        }

        private Vector3 SoulPosition(float time)
        {
            if (time < Pop)
            {
                float u = Mathf.Clamp01(time / Pop);
                var position = Vector3.Lerp(origin, peak, Ease(u));
                position.y = Mathf.Lerp(origin.y, peak.y, 1f - Mathf.Pow(1f - u, 3f));
                return position;
            }
            if (time < Pop + Hold) return peak;
            float pull = Mathf.Pow(Mathf.Clamp01((time - Pop - Hold) / Flight), 1.65f);
            return Vector3.Lerp(peak, chest, pull) + Vector3.up * (flightArc * Mathf.Sin(pull * Mathf.PI));
        }

        private Sprite SoulFrame(float time, Vector3 point)
        {
            if (spiritFrames.Length != DirectionCount * SpiritFramesPerDirection) return originalSoul;
            int row = PlayerSpriteAnimator.DirectionIndex(time < Pop + Hold ? new Vector2(1f, -1f) : (Vector2)(chest - point));
            float frameTime = time >= Pop && time < Pop + Hold ? Pop : time;
            return spiritFrames[row * SpiritFramesPerDirection + Mathf.FloorToInt(frameTime * 10f) % SpiritFramesPerDirection];
        }

        private void Render()
        {
            float riseTime = elapsed - approachDuration;
            var glowPosition = reachedBody ? chest : SoulPosition(elapsed);
            var fade = Ease(elapsed / 0.17f) * Ease((duration - elapsed) / 0.24f);
            atmosphere.Render(glowPosition, chest, lightRadius, darkness * fade, fade, riseTime);

            if (!reachedBody)
            {
                if (corpseRenderer.enabled) SetWorldScale(corpseRenderer, corpseScale);
                var morph = markerRenderer.sprite == null ? 1f : Ease((elapsed - 0.07f) / 0.17f);
                var entering = Ease((elapsed - approachDuration + 0.10f) / 0.10f);
                DrawSoul(markerRenderer, markerRenderer.sprite, glowPosition,
                    markerStartScale * Mathf.Lerp(1f, 1.55f, morph), 1f - morph);
                DrawSoul(spiritRenderer, SoulFrame(elapsed, glowPosition), glowPosition,
                    spiritScale * Mathf.Lerp(0.55f, 1f, morph) * Mathf.Lerp(1f, 0.38f, entering),
                    morph * (1f - 0.55f * entering));

                for (int i = 0; i < echoes.Length; i++)
                {
                    float sample = elapsed - (i + 1) * 0.019f;
                    if (sample < Pop + Hold) { echoes[i].enabled = false; continue; }
                    var point = SoulPosition(sample);
                    DrawSoul(echoes[i], SoulFrame(sample, point), point,
                        spiritScale * (0.86f - i * 0.10f), (0.37f - i * 0.055f) * (1f - 0.4f * entering));
                }
                ShowFx(suctionRenderer, suctionFrames, suctionFps, elapsed - Pop - Hold, suctionOffset);
                if (suctionRenderer.enabled) suctionRenderer.transform.position = destination + (Vector3)suctionOffset;
                return;
            }

            spiritRenderer.enabled = markerRenderer.enabled = suctionRenderer.enabled = false;
            foreach (var echo in echoes) echo.enabled = false;
            int frame = Mathf.Min(Mathf.FloorToInt(riseTime * Mathf.Max(1f, riseFps)), framesPerDirection - 1);
            var sprite = active.riseFrames[direction * framesPerDirection + frame];
            bodyRenderer.sprite = sprite;
            bodyRenderer.enabled = true;
            var bounds = sprite.bounds;
            bodyRenderer.transform.localPosition = new Vector3(-bounds.center.x, active.feetOffsetY - bounds.min.y, 0f);
            ShowFx(flashRenderer, flashFrames, flashFps, riseTime - flashDelay, flashOffset);
        }

        private static float Ease(float u) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u));

        private static void DrawSoul(SpriteRenderer renderer, Sprite sprite, Vector3 position, float scale, float opacity)
        {
            renderer.enabled = sprite != null && opacity > 0f;
            if (!renderer.enabled) return;
            renderer.sprite = sprite;
            renderer.transform.position = position;
            SetWorldScale(renderer, new Vector3(scale, scale, 1f));
            renderer.color = new Color(1f, 1f, 1f, opacity);
        }

        private static void SetWorldScale(SpriteRenderer renderer, Vector3 scale)
        {
            var parent = renderer.transform.parent.lossyScale;
            renderer.transform.localScale = new Vector3(scale.x / parent.x, scale.y / parent.y, scale.z / parent.z);
        }

        private static void ShowFx(SpriteRenderer renderer, Sprite[] frames, float fps, float time, Vector2 offset)
        {
            int index = Mathf.FloorToInt(time * fps);
            if (time < 0f || frames.Length == 0 || index >= frames.Length)
            {
                renderer.enabled = false;
                return;
            }

            renderer.sprite = frames[index];
            renderer.transform.localPosition = offset;
            renderer.enabled = true;
        }

        internal void Cancel()
        {
            if (active == null) return;
            active = null;
            player.IsPossessionAnimating = false;
            player.PossessionProtection = false;
            atmosphere.Hide();
            enemySlow.Clear();
            corpseRenderer.enabled = bodyRenderer.enabled = suctionRenderer.enabled = flashRenderer.enabled = false;
            spiritRenderer.enabled = markerRenderer.enabled = false;
            foreach (var echo in echoes) echo.enabled = false;
            mainRenderer.enabled = true;
            spriteAnimator.SetVisualOverride(false);
        }
    }
}
