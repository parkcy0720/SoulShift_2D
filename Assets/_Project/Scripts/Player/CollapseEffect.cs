using System;
using System.Collections.Generic;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 붕괴 경고 연출과 육체 소멸 연출을 재생한다(#82).
    /// 경고: 붕괴 수치가 Warning Threshold 이하·0 초과인 동안 육체 외형을 경고 시트(반복)로 바꾼다.
    /// 소멸: 붕괴 0·자발 이탈로 육체가 사라질 때 그 자리에서 소멸 시트를 한 번 재생한다. 직접 전환에서는 재생하지 않는다. HP 0(#620)도 영혼으로 돌아가므로 같은 소멸 시트를 쓴다.
    /// 시간은 Time.deltaTime으로 세므로 일시정지 중에는 연출도 멈춘다.
    /// </summary>
    [RequireComponent(typeof(PlayerStateController), typeof(PlayerMovement), typeof(CollapseSystem))]
    [RequireComponent(typeof(PlayerSpriteAnimator), typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class CollapseEffect : MonoBehaviour
    {
        private const int DirectionCount = 8;

        [Serializable]
        public sealed class Visual
        {
            [Tooltip("BodyDefinition.Id. 예: knight, test_knight")]
            public string bodyId;

            [Tooltip("방향 순서 S, SW, W, NW, N, NE, E, SE로 방향당 Warning Frames Per Direction개씩, 위에서 아래 순서로 넣는다.")]
            public Sprite[] warningFrames = Array.Empty<Sprite>();

            [Tooltip("같은 순서로 방향당 Dissolve Frames Per Direction개씩. 마지막 프레임은 완전 투명.")]
            public Sprite[] dissolveFrames = Array.Empty<Sprite>();
        }

        [SerializeField] private Visual[] visuals = Array.Empty<Visual>();

        [Header("경고")]
        [Tooltip("붕괴 수치가 이 값 이하이고 0보다 클 때 경고 연출을 재생한다. 기획 수치 미정이라 임시값.")]
        [SerializeField, Min(0f)] private float warningThreshold = 10f;

        [Tooltip("경고 시트의 방향당 프레임 수.")]
        [SerializeField, Min(1)] private int warningFramesPerDirection = 4;

        [Tooltip("경고 반복 재생 속도(FPS). 아트 제작 기준 20.")]
        [SerializeField, Min(1f)] private float warningFps = 20f;

        [Header("소멸")]
        [Tooltip("소멸 시트의 방향당 프레임 수.")]
        [SerializeField, Min(1)] private int dissolveFramesPerDirection = 14;

        [Tooltip("소멸 재생 속도(FPS). 아트 제작 기준 20.")]
        [SerializeField, Min(1f)] private float dissolveFps = 20f;

        private sealed class Dissolve
        {
            public SpriteRenderer renderer;
            public Sprite[] frames;
            public int direction;
            public float elapsed;
        }

        private readonly Dictionary<string, Visual> visualById = new Dictionary<string, Visual>();
        private readonly List<Dissolve> dissolves = new List<Dissolve>();
        private PlayerStateController player;
        private PlayerMovement movement;
        private CollapseSystem collapse;
        private PlayerSpriteAnimator spriteAnimator;
        private PossessionEffect possessionEffect;
        private SpriteRenderer mainRenderer;
        private GameFlow subscribedFlow;

        private Visual warningVisual;
        private float warningElapsed;

        /// <summary>경고 연출이 재생 중인지.</summary>
        public bool IsWarning => warningVisual != null;

        /// <summary>재생 중인 소멸 연출의 수.</summary>
        public int ActiveDissolveCount => dissolves.Count;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            movement = GetComponent<PlayerMovement>();
            collapse = GetComponent<CollapseSystem>();
            spriteAnimator = GetComponent<PlayerSpriteAnimator>();
            possessionEffect = GetComponent<PossessionEffect>();
            mainRenderer = GetComponent<SpriteRenderer>();

            foreach (var visual in visuals)
            {
                if (visual == null || string.IsNullOrEmpty(visual.bodyId)) continue;
                if (visual.warningFrames.Length != DirectionCount * warningFramesPerDirection
                    || visual.dissolveFrames.Length != DirectionCount * dissolveFramesPerDirection)
                {
                    Debug.LogWarning($"{name}: CollapseEffect '{visual.bodyId}'의 프레임 수가 맞지 않습니다(경고 {DirectionCount * warningFramesPerDirection}개, 소멸 {DirectionCount * dissolveFramesPerDirection}개 필요). 이 육체는 연출 없이 처리됩니다.", this);
                    continue;
                }

                visualById[visual.bodyId] = visual;
            }
        }

        // GameFlow는 Awake에서 Instance를 정하므로 모든 Awake가 끝난 Start에서 구독한다. 해제는 OnDestroy에서 한다.
        private void Start()
        {
            var flow = GameFlow.Instance;
            if (flow == null) return;

            subscribedFlow = flow;
            flow.StateChanged += OnGameStateChanged;
        }

        private void OnEnable()
        {
            player.BodyDissolved += OnBodyDissolved;
        }

        private void OnDisable()
        {
            player.BodyDissolved -= OnBodyDissolved;
            StopWarning();
            ClearDissolves();
        }

        private void OnDestroy()
        {
            if (subscribedFlow != null) subscribedFlow.StateChanged -= OnGameStateChanged;
            subscribedFlow = null;
        }

        // 게임 오버·클리어·타이틀 복귀처럼 런이 끝나면 연출을 정리한다. PLAY↔PAUSE는 그대로 보존한다.
        private void OnGameStateChanged(GameState previous, GameState next)
        {
            if (next == GameState.Play || next == GameState.Pause) return;

            StopWarning();
            ClearDissolves();
        }

        private void OnBodyDissolved(BodyDefinition body, BodyLeaveReason reason)
        {
            if (body == null || !visualById.TryGetValue(body.Id, out var visual)) return;

            var ghost = new GameObject("BodyDissolve");
            ghost.transform.position = transform.position;
            ghost.transform.localScale = transform.lossyScale;
            var renderer = ghost.AddComponent<SpriteRenderer>();
            renderer.sortingLayerID = mainRenderer.sortingLayerID;
            renderer.sortingOrder = mainRenderer.sortingOrder;

            var dissolve = new Dissolve
            {
                renderer = renderer,
                frames = visual.dissolveFrames,
                direction = PlayerSpriteAnimator.DirectionIndex(movement.FacingDirection),
            };
            dissolves.Add(dissolve);
            ShowDissolveFrame(dissolve);
        }

        private void Update()
        {
            UpdateWarningState();
            UpdateDissolves();
        }

        private void LateUpdate()
        {
            if (warningVisual == null) return;

            warningElapsed += Time.deltaTime;
            int frame = Mathf.FloorToInt(warningElapsed * warningFps) % warningFramesPerDirection;
            int direction = PlayerSpriteAnimator.DirectionIndex(movement.FacingDirection);
            mainRenderer.sprite = warningVisual.warningFrames[direction * warningFramesPerDirection + frame];
        }

        private void UpdateWarningState()
        {
            Visual wanted = null;
            if (IsRunActive() && player.Form == PlayerForm.Body && player.CurrentBody != null && !player.IsGameOverRequested
                && collapse.Value > 0f && collapse.Value <= warningThreshold
                && (possessionEffect == null || !possessionEffect.IsPlaying))
            {
                visualById.TryGetValue(player.CurrentBody.Id, out wanted);
            }

            if (wanted == warningVisual) return;

            if (wanted == null)
            {
                StopWarning();
                return;
            }

            warningVisual = wanted;
            warningElapsed = 0f;
            spriteAnimator.SetVisualOverride(true);
        }

        // 타이틀·상점·게임 오버·클리어에서는 육체와 붕괴 수치가 그대로여도 경고를 다시 켜지 않는다. GameFlow가 없으면(테스트 Scene) 허용한다.
        private static bool IsRunActive()
        {
            var flow = GameFlow.Instance;
            return flow == null || flow.State == GameState.Play || flow.State == GameState.Pause;
        }

        private void StopWarning()
        {
            if (warningVisual == null) return;

            warningVisual = null;
            spriteAnimator.SetVisualOverride(false);
        }

        private void UpdateDissolves()
        {
            for (int i = dissolves.Count - 1; i >= 0; i--)
            {
                var dissolve = dissolves[i];
                dissolve.elapsed += Time.deltaTime;

                if (Mathf.FloorToInt(dissolve.elapsed * dissolveFps) >= dissolveFramesPerDirection)
                {
                    Destroy(dissolve.renderer.gameObject);
                    dissolves.RemoveAt(i);
                    continue;
                }

                ShowDissolveFrame(dissolve);
            }
        }

        private void ShowDissolveFrame(Dissolve dissolve)
        {
            int frame = Mathf.Min(Mathf.FloorToInt(dissolve.elapsed * dissolveFps), dissolveFramesPerDirection - 1);
            dissolve.renderer.sprite = dissolve.frames[dissolve.direction * dissolveFramesPerDirection + frame];
        }

        private void ClearDissolves()
        {
            foreach (var dissolve in dissolves)
            {
                if (dissolve.renderer != null) Destroy(dissolve.renderer.gameObject);
            }

            dissolves.Clear();
        }
    }
}
