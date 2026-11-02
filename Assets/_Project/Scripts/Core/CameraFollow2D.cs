using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>
    /// 대상을 부드럽게 따라가고, 맵 끝에서는 화면이 맵 밖을 비추지 않도록 멈춘다. (FR-W02, FR-W03)
    /// 화면이 멈춰도 플레이어는 계속 움직이므로, 시야 마스크 등은 카메라 중심이 아니라 플레이어 위치를 써야 한다. (FR-D04)
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private MapBounds bounds;

        [Tooltip("선택 사항. 연결하면 새 런(START·GAME_OVER → PLAY)마다 플레이어 시작 위치로 보간 없이 옮긴다. (TC-20, TC-21)")]
        [SerializeField] private GameFlow gameFlow;

        [Tooltip("추적 보간 시간(초). 요구사항 초기값 0.12, 조정 범위 0.1~0.2. 0이면 즉시 따라간다.")]
        [SerializeField, Range(0f, 0.5f)] private float smoothTime = 0.12f;

        [Tooltip("시작할 때 보간 없이 대상 위치로 바로 옮긴다.")]
        [SerializeField] private bool snapOnStart = true;

        private Camera cam;
        private Vector3 velocity;
        // 추적이 계산한 위치. 화면 흔들림 오프셋은 여기에 더해 transform에만 반영해 추적 보간에 되먹임되지 않게 한다.
        private Vector3 basePosition;
        private bool snapPending;
        private bool subscribed;

        public Transform Target => target;

        /// <summary>화면 흔들림 오프셋(월드 유닛). CameraShake가 쓰고, 추적 위치 위에 더해 적용한다.</summary>
        public Vector2 ShakeOffset { get; set; }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            basePosition = transform.position;

            // 꺼진 동안 시작한 새 런도 놓치지 않도록 RunClock과 같이 Awake~OnDestroy 동안 구독한다.
            if (gameFlow != null)
            {
                gameFlow.RunResetRequested += OnRunResetRequested;
                subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (!subscribed)
            {
                return;
            }

            subscribed = false;
            if (gameFlow != null)
            {
                gameFlow.RunResetRequested -= OnRunResetRequested;
            }
        }

        // 플레이어 위치 초기화(A PlayerRunReset)도 같은 이벤트를 받으므로 구독 순서에 따라 아직 옛 위치일 수 있다.
        // 그래서 여기서 바로 옮기지 않고, 모든 초기화가 끝난 뒤인 다음 LateUpdate에서 옮긴다.
        private void OnRunResetRequested() => snapPending = true;

        private void Start()
        {
            if (snapOnStart)
            {
                SnapToTarget();
            }
        }

        /// <summary>재시작 등에서 대상을 바꿀 때 호출한다. snap이면 보간 없이 바로 이동한다.</summary>
        public void SetTarget(Transform newTarget, bool snap = true)
        {
            target = newTarget;
            if (snap)
            {
                SnapToTarget();
            }
        }

        public void SnapToTarget()
        {
            if (target == null) return;

            velocity = Vector3.zero;
            basePosition = ClampToBounds(WithCameraZ(target.position));
            ApplyPosition();
        }

        private void ApplyPosition() =>
            transform.position = basePosition + new Vector3(ShakeOffset.x, ShakeOffset.y, 0f);

        // 이동은 FixedUpdate·Update에서 끝나므로 LateUpdate에서 따라가야 떨림이 없다.
        private void LateUpdate()
        {
            if (snapPending)
            {
                snapPending = false;
                SnapToTarget();
                return;
            }

            // 일시정지(timeScale 0) 중에는 deltaTime이 0이라 카메라도 멈춘다. 흔들림 오프셋은 그래도 반영한다.
            if (target != null && Time.deltaTime > 0f)
            {
                var goal = ClampToBounds(WithCameraZ(target.position));
                var next = smoothTime > 0f
                    ? Vector3.SmoothDamp(basePosition, goal, ref velocity, smoothTime)
                    : goal;

                basePosition = ClampToBounds(next);
            }

            ApplyPosition();
        }

        private Vector3 WithCameraZ(Vector3 position)
        {
            position.z = transform.position.z;
            return position;
        }

        /// <summary>화면 가장자리가 맵 전체 범위를 넘지 않게 카메라 중심을 제한한다.</summary>
        private Vector3 ClampToBounds(Vector3 position)
        {
            if (bounds == null || cam == null || !cam.orthographic) return position;

            var area = bounds.WorldArea;
            var halfHeight = cam.orthographicSize;
            var halfWidth = halfHeight * cam.aspect;

            position.x = ClampAxis(position.x, area.xMin, area.xMax, halfWidth);
            position.y = ClampAxis(position.y, area.yMin, area.yMax, halfHeight);
            return position;
        }

        // 맵이 화면보다 작으면 가운데에 고정한다.
        private static float ClampAxis(float value, float min, float max, float halfView)
        {
            if (max - min <= halfView * 2f)
            {
                return (min + max) * 0.5f;
            }

            return Mathf.Clamp(value, min + halfView, max - halfView);
        }
    }
}
