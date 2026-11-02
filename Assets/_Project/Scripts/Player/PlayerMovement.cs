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

        /// <summary>현재 입력 방향(길이 0~1). 정지 중이면 Vector2.zero.</summary>
        public Vector2 MoveInput => moveInput;

        /// <summary>마지막으로 움직인 방향. 8방향 애니메이션 선택에 사용한다.</summary>
        public Vector2 FacingDirection { get; private set; } = Vector2.down;

        public float MoveSpeed => moveSpeed;

        /// <summary>입력 이동에 상태이상(기절·둔화)을 곱하고 밀쳐내기 속도를 더한, 이번 물리 프레임에 적용할 속도.</summary>
        public Vector2 DesiredVelocity => moveInput * moveSpeed * statusSpeedMultiplier + statusVelocity;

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
            body.linearVelocity = Vector2.zero;
        }

        private void Update()
        {
            if (moveAction == null) return;

            // timeScale이 0이어도 Update는 계속 돌기 때문에, 정지 중에는 입력을 비우고 방향은 그대로 둔다.
            if (PlayerPauseRule.IsGamePaused())
            {
                moveInput = Vector2.zero;
                return;
            }

            // 키보드 대각선 입력은 (1,1)이 되므로 길이를 1로 제한해 직선과 같은 속도로 맞춘다.
            moveInput = Vector2.ClampMagnitude(moveAction.action.ReadValue<Vector2>(), 1f);

            if (moveInput.sqrMagnitude > 0.01f)
            {
                FacingDirection = moveInput.normalized;
            }
        }

        private void FixedUpdate()
        {
            body.linearVelocity = DesiredVelocity;
        }

        /// <summary>재시작 시 입력과 방향을 처음 상태로 되돌린다. 이동 속도는 PlayerStateController가 정한다.</summary>
        public void ResetForNewRun()
        {
            moveInput = Vector2.zero;
            FacingDirection = Vector2.down;
            statusSpeedMultiplier = 1f;
            statusVelocity = Vector2.zero;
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
    }
}
