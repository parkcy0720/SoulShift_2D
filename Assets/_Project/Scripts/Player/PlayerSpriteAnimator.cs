using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>빙의 상태, 이동 입력과 마지막 방향을 8방향 대기/이동 애니메이션에 연결한다.</summary>
    [RequireComponent(typeof(PlayerMovement), typeof(PlayerStateController))]
    [DisallowMultipleComponent]
    public sealed class PlayerSpriteAnimator : MonoBehaviour
    {
        [Serializable]
        public sealed class FormVisual
        {
            public string bodyId;
            public RuntimeAnimatorController controller;
            [Tooltip("이 몸일 때 플레이어 루트에 곱할 크기. 1이면 그대로, 0 이하는 1로 취급한다. 충돌체도 루트 스케일을 따라 함께 변한다.")]
            public float visualScale = 1f;
        }

        private static readonly string[] DirectionNames = { "S", "SW", "W", "NW", "N", "NE", "E", "SE" };
        [SerializeField] private Animator targetAnimator;
        [SerializeField] private FormVisual[] forms = Array.Empty<FormVisual>();
        private readonly Dictionary<string, RuntimeAnimatorController> controllers = new Dictionary<string, RuntimeAnimatorController>();
        private readonly Dictionary<string, float> visualScales = new Dictionary<string, float>();
        private Vector3 baseScale = Vector3.one;
        private string scaleForm;
        private PlayerMovement movement;
        private PlayerStateController state;
        private PossessionStacks stacks;
        private bool skinSubscribed;
        private BodyDefinition lastBody;
        private string selectedForm;
        private int selectedState;
        private bool hasState;

        public string SelectedForm => selectedForm;
        public string SelectedAnimation { get; private set; }

        /// <summary>빙의 연출 등이 외형을 직접 그리는 동안 true. 이 동안 기본 대기·이동 애니메이션은 멈춘다.</summary>
        public bool IsVisualOverridden { get; private set; }

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            state = GetComponent<PlayerStateController>();
            baseScale = transform.localScale;
            foreach (var visual in forms)
                if (visual != null && !string.IsNullOrEmpty(visual.bodyId) && visual.controller != null)
                {
                    controllers[visual.bodyId] = visual.controller;
                    visualScales[visual.bodyId] = visual.visualScale > 0f ? visual.visualScale : 1f;
                }
        }

        private bool TryGetController(string form, out RuntimeAnimatorController controller) =>
            controllers.TryGetValue(form, out controller);

        private void LateUpdate()
        {
            // 스킨이 드러나는 도중 다른 육체로 빙의하거나 영혼으로 전환하면, 이전 육체의 얼린 모습이 새 외형 위에 덮이지 않게 바로 지운다.
            var currentBody = state.Form == PlayerForm.Body ? state.CurrentBody : null;
            if (currentBody != lastBody)
            {
                lastBody = currentBody;
                OnStacksReset();
            }

            if (targetAnimator == null) return;
            string form = "soul";
            if (state.Form == PlayerForm.Body && state.CurrentBody != null)
            {
                // 상한(30스택)에 도달한 육체는 스킨 외형(예: knight_stack50)을 쓴다. 스킨이 등록되지 않았으면 원래 외형을 쓴다.
                if (stacks == null) TryGetComponent(out stacks); // PossessionSystem이 Awake에서 붙이므로 쓸 때 가져온다.
                if (stacks != null && !skinSubscribed)
                {
                    stacks.SkinRevealed += OnSkinRevealed;
                    stacks.Reset += OnStacksReset;
                    skinSubscribed = true;
                }
                form = PossessionStackSkin.PreferredId(stacks, state.CurrentBody);
                if (!controllers.ContainsKey(form)) form = state.CurrentBody.Id;
            }
            // 크기는 빙의 연출 중에도 새 몸 기준으로 바로 맞춘다. 연출용 스프라이트가 루트의 자식이라, 연출이 끝난 뒤에 바꾸면 크기가 한 번에 튄다.
            if (scaleForm != form && visualScales.TryGetValue(form, out var formScale))
            {
                scaleForm = form;
                transform.localScale = baseScale * formScale;
            }

            if (IsVisualOverridden) return;
            if (selectedForm != form || targetAnimator.runtimeAnimatorController == null)
            {
                selectedForm = form;
                if (TryGetController(form, out var controller))
                {
                    targetAnimator.runtimeAnimatorController = controller;
                    hasState = false;
                }
                else
                {
                    // 매핑이 없으면 이전 외형을 유지하되, 원인을 알 수 있도록 형태가 바뀔 때 한 번만 경고한다.
                    Debug.LogWarning($"{name}: PlayerSpriteAnimator의 Forms에 '{form}'(BodyDefinition.Id)에 맞는 외형이 없어 이전 외형을 유지합니다.", this);
                    if (targetAnimator.runtimeAnimatorController == null) return;
                }
            }

            bool deathPresentation = state.IsGameOverRequested && SoulShift.Core.GameFlow.Instance != null
                && SoulShift.Core.GameFlow.Instance.IsDefeatPending;
            bool paused = PlayerPauseRule.IsPresentationPaused() || (state.IsGameOverRequested && !deathPresentation);
            targetAnimator.speed = paused ? 0f : 1f;
            if ((paused && hasState) || deathPresentation) return; // 사망 연출이 소유한 애니메이터 상태를 덮어쓰지 않는다.
            bool moving = movement.MoveInput.sqrMagnitude > 0.01f;
            int direction = DirectionIndex(movement.FacingDirection);
            string animationName = (moving ? "Walk_" : "Idle_") + DirectionNames[direction];
            int hash = Animator.StringToHash(animationName);
            if (hasState && hash == selectedState) return;
            targetAnimator.Play(hash, 0, 0f);
            selectedState = hash;
            SelectedAnimation = animationName;
            hasState = true;
        }

        /// <summary>
        /// 외형을 다른 컴포넌트가 직접 그리는 동안 기본 애니메이션을 끈다. 끝나면 다시 켜며 현재 방향의 애니메이션을 처음부터 재생한다.
        /// </summary>
        public void SetVisualOverride(bool overridden)
        {
            if (IsVisualOverridden == overridden) return;
            IsVisualOverridden = overridden;
            hasState = false;
            if (targetAnimator != null) targetAnimator.enabled = !overridden;
        }

        /// <summary>아래부터 시계방향으로 S, SW, W, NW, N, NE, E, SE.</summary>
        public static int DirectionIndex(Vector2 direction)
        {
            if (direction.sqrMagnitude < 0.0001f) return 0;
            float angle = Mathf.Atan2(-direction.x, -direction.y) * Mathf.Rad2Deg;
            return (Mathf.RoundToInt(angle / 45f) + 8) % 8;
        }

        // 스킨이 드러나는 순간: 아직 원래 외형이 그려져 있으므로 그 모습을 얼려 머리부터 발끝까지 그라데이션으로 지우며 새 스킨을 보여 준다.
        private void OnSkinRevealed(BodyDefinition body)
        {
            if (body == null || !controllers.ContainsKey(PossessionStackSkin.SkinId(body.Id))) return;
            if (!TryGetComponent(out SpriteRenderer bodyRenderer) || bodyRenderer.sprite == null) return;
            if (!TryGetComponent(out PossessionSkinSweep sweep)) sweep = gameObject.AddComponent<PossessionSkinSweep>();
            sweep.Play(bodyRenderer.sprite);
        }

        // 새 판 초기화: 전환 연출 중이면 얼린 직전 모습(ghost)을 바로 지운다. 스킨 자체는 스택 초기화로 원래 외형으로 돌아간다.
        private void OnStacksReset()
        {
            if (TryGetComponent(out PossessionSkinSweep sweep)) sweep.Cancel();
        }

        private void OnDisable()
        {
            if (skinSubscribed && stacks != null)
            {
                stacks.SkinRevealed -= OnSkinRevealed;
                stacks.Reset -= OnStacksReset;
            }
            skinSubscribed = false;
            hasState = false;
            IsVisualOverridden = false;
            if (targetAnimator != null) targetAnimator.enabled = true;
            if (targetAnimator != null) targetAnimator.speed = 0f;
        }
    }
}
