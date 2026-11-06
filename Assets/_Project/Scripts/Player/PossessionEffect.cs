using System;
using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 빙의에 성공하면 육체가 일어나는 8방향 연출과 청록 이펙트를 재생하고, 연출 시간만큼 무적으로 만든다(#71).
    /// 영혼→육체, 육체→육체 직접 전환 모두에서 재생한다. 연출 스프라이트가 없는 육체는 연출·무적 없이 바로 전환된다.
    /// 시간은 Time.deltaTime으로 세므로 일시정지 중에는 연출과 무적이 함께 멈춘다.
    /// </summary>
    [RequireComponent(typeof(PossessionSystem), typeof(PlayerStateController), typeof(PlayerMovement))]
    [RequireComponent(typeof(PlayerSpriteAnimator), typeof(SpriteRenderer))]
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

        [Tooltip("초당 프레임. 연출 시간(= 프레임 수 ÷ 이 값)이 곧 무적 시간이다.")]
        [SerializeField, Min(1f)] private float riseFps = 8f;


        [Tooltip("연출 중 무적으로 만든다. 확정 규칙이라 기본값은 켜짐.")]
        [SerializeField] private bool invincibleDuringEffect = true;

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
        private PossessionSystem possession;
        private PlayerStateController player;
        private PlayerMovement movement;
        private PlayerSpriteAnimator spriteAnimator;
        private SpriteRenderer mainRenderer;
        private SpriteRenderer bodyRenderer;
        private SpriteRenderer suctionRenderer;
        private SpriteRenderer flashRenderer;
        private GameFlow subscribedFlow;

        private Visual active;
        private int direction;
        private float elapsed;
        private float duration;

        /// <summary>연출이 재생 중인지.</summary>
        public bool IsPlaying => active != null;

        /// <summary>연출이 끝까지 재생되고 자연스럽게 끝났을 때. 영혼 전환·재시작·게임 종료로 끊기면 호출되지 않는다.</summary>
        public event Action RiseFinished;

        /// <summary>이 육체로 빙의하면 연출이 재생되는지. 스킬 선택창이 연출이 끝나길 기다릴지 정할 때 쓴다.</summary>
        public bool WillPlayFor(BodyDefinition body) =>
            isActiveAndEnabled && body != null && visualById.ContainsKey(body.Id);

        private void Awake()
        {
            possession = GetComponent<PossessionSystem>();
            player = GetComponent<PlayerStateController>();
            movement = GetComponent<PlayerMovement>();
            spriteAnimator = GetComponent<PlayerSpriteAnimator>();
            mainRenderer = GetComponent<SpriteRenderer>();

            foreach (var visual in visuals)
            {
                if (visual == null || string.IsNullOrEmpty(visual.bodyId)) continue;
                if (visual.riseFrames.Length != DirectionCount * framesPerDirection)
                {
                    Debug.LogWarning($"{name}: PossessionEffect '{visual.bodyId}'의 Rise Frames는 {DirectionCount * framesPerDirection}개여야 합니다(현재 {visual.riseFrames.Length}개). 이 육체는 연출 없이 전환됩니다.", this);
                    continue;
                }

                visualById[visual.bodyId] = visual;
            }

            bodyRenderer = CreateRenderer("PossessionBody", 0);
            suctionRenderer = CreateRenderer("PossessionSuctionFx", 1);
            flashRenderer = CreateRenderer("PossessionFlashFx", 2);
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
        }

        private void OnEnable()
        {
            possession.Possessed += OnPossessed;
            player.FormChanged += OnFormChanged;
        }

        private void OnDisable()
        {
            possession.Possessed -= OnPossessed;
            player.FormChanged -= OnFormChanged;
            Stop(clearInvincibility: true);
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

        private void OnPossessed(BodyDefinition body, PossessionKind kind)
        {
            Stop(clearInvincibility: false);
            if (body == null || !visualById.TryGetValue(body.Id, out var visual)) return;

            active = visual;
            direction = PlayerSpriteAnimator.DirectionIndex(movement.FacingDirection);
            elapsed = 0f;
            duration = framesPerDirection / riseFps;

            spriteAnimator.SetVisualOverride(true);
            mainRenderer.enabled = false;
            bodyRenderer.enabled = true;

            if (invincibleDuringEffect) player.GrantInvincibility(duration);
            Render();
        }

        // 영혼 전환(붕괴·자발 이탈·재시작·시간 만료)이면 연출을 끊는다. 무적은 EnterSoul이 이미 풀었다.
        private void OnFormChanged(PlayerForm form)
        {
            if (form == PlayerForm.Soul) Stop(clearInvincibility: false);
        }

        // 게임 오버·클리어·타이틀 복귀처럼 런이 끝나면 연출과 남은 무적을 정리한다. PLAY↔PAUSE는 시간을 그대로 보존한다.
        private void OnGameStateChanged(GameState previous, GameState next)
        {
            if (next == GameState.Play || next == GameState.Pause) return;
            Stop(clearInvincibility: true);
        }

        private void Update()
        {
            if (active == null) return;

            elapsed += Time.deltaTime;
            if (elapsed >= duration)
            {
                Stop(clearInvincibility: false);
                RiseFinished?.Invoke();
            }
        }

        private void LateUpdate()
        {
            if (active != null) Render();
        }

        private void Render()
        {
            int frame = Mathf.Min(Mathf.FloorToInt(elapsed * riseFps), framesPerDirection - 1);
            var sprite = active.riseFrames[direction * framesPerDirection + frame];
            bodyRenderer.sprite = sprite;

            // 시트 스프라이트는 프레임마다 크기가 달라서 발바닥을 기준선에 맞춰 놓는다.
            var bounds = sprite.bounds;
            bodyRenderer.transform.localPosition = new Vector3(-bounds.center.x, active.feetOffsetY - bounds.min.y, 0f);

            ShowFx(suctionRenderer, suctionFrames, suctionFps, elapsed, suctionOffset);
            ShowFx(flashRenderer, flashFrames, flashFps, elapsed - flashDelay, flashOffset);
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

        private void Stop(bool clearInvincibility)
        {
            if (active == null) return;

            active = null;
            bodyRenderer.enabled = false;
            suctionRenderer.enabled = false;
            flashRenderer.enabled = false;
            mainRenderer.enabled = true;
            spriteAnimator.SetVisualOverride(false);
            if (clearInvincibility) player.ClearInvincibility();
        }
    }
}
