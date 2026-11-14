using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// WASD 8방향 이동. 입력은 Update에서 읽고, 실제 이동은 FixedUpdate에서 Rigidbody2D로 처리한다.
    /// 이동속도는 Inspector 기본값을 쓰고, 육체·영혼 전환 시 PlayerStateController가 SetMoveSpeed로 바꾼다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class PlayerMovement : MonoBehaviour
    {
        [Tooltip("InputSystem_Actions의 Player/Move 액션을 연결한다.")]
        [SerializeField] private InputActionReference moveAction;

        [Tooltip("초당 이동 거리(유닛). 1유닛 = 32px.")]
        [SerializeField, Min(0f)] private float moveSpeed = 4f;

        private Rigidbody2D body;
        private Vector2 moveInput;
        private float statusSpeedMultiplier = 1f;
        private Vector2 statusVelocity;

        // 스킬이 요청하는 이동 속도 배율(요청자별). 곱해서 적용하며 해제하면 즉시 원복된다(#364).
        private readonly Dictionary<object, float> skillSpeedMultipliers = new Dictionary<object, float>();
        private float skillSpeedMultiplier = 1f;
        private object rollOwner;
        private float rollSpeed;
        private Vector2 rollDirection;

        // 개발자 창 단축키(Ctrl + Shift + D)로 누른 D는 키를 뗄 때까지 이동 입력에서 뺀다(#393).
        // 창을 닫는 프레임에 정지가 풀려도 아직 누르고 있는 D 때문에 오른쪽으로 미끄러지지 않게 한다.
        private bool ignoreShortcutD;

        /// <summary>현재 입력 방향(길이 0~1). 정지 중이면 Vector2.zero.</summary>
        public Vector2 MoveInput => moveInput;

        /// <summary>마지막으로 움직인 방향. 8방향 애니메이션 선택에 사용한다.</summary>
        public Vector2 FacingDirection { get; private set; } = Vector2.down;

        public float MoveSpeed => moveSpeed;

        /// <summary>입력 이동에 상태이상(기절·둔화)을 곱하고 밀쳐내기 속도를 더한, 이번 물리 프레임에 적용할 속도.</summary>
        public Vector2 DesiredVelocity => BaseVelocity * statusSpeedMultiplier + statusVelocity;

        /// <summary>스킬이 요청한 이동 속도 배율들의 곱(요청이 없으면 1).</summary>
        public float SkillSpeedMultiplier => skillSpeedMultiplier;

        /// <summary>구르기 중인지. 구르기 중에는 WASD가 방향만 즉시 정하고 속도는 구르기 속도를 쓴다.</summary>
        public bool IsRolling => rollOwner != null;

        /// <summary>구르기 진행 방향(길이 1). 구르기 중이 아니면 (0, 0).</summary>
        public Vector2 RollDirection => IsRolling ? rollDirection : Vector2.zero;

        private Vector2 BaseVelocity => IsRolling
            ? rollDirection * rollSpeed
            : moveInput * moveSpeed * skillSpeedMultiplier;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
        }

        private void OnEnable()
        {
            if (moveAction != null)
            {
                moveAction.action.Enable();
            }
            else
            {
                Debug.LogError($"{name}: PlayerMovement의 Move Action이 비어 있습니다.", this);
            }
        }

        private void OnDisable()
        {
            moveInput = Vector2.zero;
            ClearSkillMovement();
            body.linearVelocity = Vector2.zero;
        }

        private void Update()
        {
            if (moveAction == null) return;

            var keyboard = Keyboard.current;
            TrackShortcutD(keyboard);

            // timeScale이 0이어도 Update는 계속 돌기 때문에, 정지 중에는 입력을 비우고 방향은 그대로 둔다.
            if (PlayerPauseRule.IsGamePaused())
            {
                moveInput = Vector2.zero;
                return;
            }

            // 키보드 대각선 입력은 (1,1)이 되므로 길이를 1로 제한해 직선과 같은 속도로 맞춘다.
            var rawInput = moveAction.action.ReadValue<Vector2>();
            if (ignoreShortcutD) rawInput = WithoutShortcutD(rawInput, keyboard);
            moveInput = Vector2.ClampMagnitude(rawInput, 1f);

            if (moveInput.sqrMagnitude > 0.01f)
            {
                FacingDirection = moveInput.normalized;
                // 구르기는 입력이 있는 프레임에 방향을 바로 바꾼다. 입력이 없으면 가던 방향을 유지한다.
                if (IsRolling) rollDirection = moveInput.normalized;
            }
        }

        private void FixedUpdate()
        {
            body.linearVelocity = DesiredVelocity;
        }

        // D를 Ctrl + Shift와 함께 누른 순간부터 D를 뗄 때까지 단축키 입력으로 본다.
        // D를 먼저 누르고 이동하던 중 Ctrl + Shift를 누른 경우는 단축키가 아니므로 이동을 유지한다.
        private void TrackShortcutD(Keyboard keyboard)
        {
            if (keyboard == null || !keyboard.dKey.isPressed)
            {
                ignoreShortcutD = false;
                return;
            }

            if (DeveloperShortcut.WasPressedThisFrame(keyboard)) ignoreShortcutD = true;
        }

        /// <summary>
        /// 키보드가 만든 이동 입력에서 D만 뺀 값을 다시 계산한다. 키 목록은 InputSystem_Actions의 Move(WASD·방향키)와 같다.
        /// 게임패드 등 다른 장치가 입력을 만들었으면 그대로 둔다.
        /// </summary>
        private Vector2 WithoutShortcutD(Vector2 rawInput, Keyboard keyboard)
        {
            if (keyboard == null || !(moveAction.action.activeControl?.device is Keyboard)) return rawInput;

            float x = (keyboard.rightArrowKey.isPressed ? 1f : 0f)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
            float y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
            var input = new Vector2(x, y);
            return input.sqrMagnitude > 1f ? input.normalized : input;
        }

        /// <summary>재시작 시 입력과 방향을 처음 상태로 되돌린다. 이동 속도는 PlayerStateController가 정한다.</summary>
        public void ResetForNewRun()
        {
            moveInput = Vector2.zero;
            FacingDirection = Vector2.down;
            statusSpeedMultiplier = 1f;
            statusVelocity = Vector2.zero;
            ClearSkillMovement();
        }

        public void SetMoveSpeed(float speed)
        {
            moveSpeed = Mathf.Max(0f, speed);
        }

        /// <summary>
        /// 상태이상(PlayerStatusEffects)이 이동에 주는 영향. speedMultiplier는 입력 이동에 곱하고(기절 0·둔화 0~1),
        /// externalVelocity는 입력과 무관하게 더해지는 속도(밀쳐내기)다.
        /// </summary>
        public void SetStatusModifiers(float speedMultiplier, Vector2 externalVelocity)
        {
            statusSpeedMultiplier = Mathf.Clamp01(speedMultiplier);
            statusVelocity = externalVelocity;
        }

        /// <summary>
        /// 스킬이 입력 이동 속도에 곱할 배율을 요청한다. 같은 source가 다시 호출하면 값만 바꾼다.
        /// 배율은 0보다 큰 유한 값이어야 한다. 기절·둔화는 이 배율과 별개로 곱해진다.
        /// </summary>
        public bool SetSkillSpeedMultiplier(object source, float multiplier)
        {
            if (source == null || float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f) return false;

            skillSpeedMultipliers[source] = multiplier;
            RecalculateSkillSpeedMultiplier();
            return true;
        }

        /// <summary>source가 요청한 배율을 해제한다. 속도는 즉시 원복된다.</summary>
        public void ClearSkillSpeedMultiplier(object source)
        {
            if (source == null || !skillSpeedMultipliers.Remove(source)) return;
            RecalculateSkillSpeedMultiplier();
        }

        /// <summary>
        /// 구르기를 시작한다. 구르기 중에는 입력 크기와 상관없이 speed로 이동하고 WASD가 방향을 즉시 정한다.
        /// 맵 경계·장애물은 Rigidbody2D 충돌이 그대로 막는다. 이미 다른 요청자가 구르는 중이면 거부한다.
        /// </summary>
        public bool BeginRoll(object source, float speed, Vector2 initialDirection)
        {
            if (source == null || float.IsNaN(speed) || float.IsInfinity(speed) || speed <= 0f) return false;
            if (rollOwner != null && !ReferenceEquals(rollOwner, source)) return false;

            rollOwner = source;
            rollSpeed = speed;
            if (initialDirection.sqrMagnitude > 0.0001f) rollDirection = initialDirection.normalized;
            else if (rollDirection.sqrMagnitude < 0.0001f) rollDirection = FacingDirection;
            return true;
        }

        /// <summary>source의 구르기를 끝낸다. 일반 입력 이동으로 즉시 돌아간다.</summary>
        public void EndRoll(object source)
        {
            if (source == null || !ReferenceEquals(rollOwner, source)) return;
            rollOwner = null;
            rollSpeed = 0f;
            rollDirection = Vector2.zero;
        }

        /// <summary>모든 스킬 이동 요청(배율·구르기)을 해제한다. 재시작·비활성화에서 호출된다.</summary>
        public void ClearSkillMovement()
        {
            skillSpeedMultipliers.Clear();
            skillSpeedMultiplier = 1f;
            rollOwner = null;
            rollSpeed = 0f;
            rollDirection = Vector2.zero;
        }

        private void RecalculateSkillSpeedMultiplier()
        {
            var product = 1f;
            foreach (var value in skillSpeedMultipliers.Values) product *= value;
            skillSpeedMultiplier = product;
        }
    }
}
