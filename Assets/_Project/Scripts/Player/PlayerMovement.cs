using SoulShift.Core;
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

        /// <summary>현재 입력 방향(길이 0~1). 정지 중이면 Vector2.zero.</summary>
        public Vector2 MoveInput => moveInput;

        /// <summary>마지막으로 움직인 방향. 8방향 애니메이션 선택에 사용한다.</summary>
        public Vector2 FacingDirection { get; private set; } = Vector2.down;

        public float MoveSpeed => moveSpeed;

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
            if (IsGamePaused())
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
            body.linearVelocity = moveInput * moveSpeed;
        }

        /// <summary>
        /// 정지 판정은 이 함수 한 곳에서만 한다. GameFlow가 있으면 PLAY가 아닐 때 정지로 보고,
        /// GameFlow가 없는 테스트 Scene에서는 timeScale 0을 정지로 본다.
        /// </summary>
        private static bool IsGamePaused()
        {
            var flow = GameFlow.Instance;
            if (flow != null && !flow.IsPlaying) return true;

            return Time.timeScale <= 0f;
        }

        public void SetMoveSpeed(float speed)
        {
            moveSpeed = Mathf.Max(0f, speed);
        }
    }
}
