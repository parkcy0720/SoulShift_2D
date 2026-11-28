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

        // 연출용 임시 초점(보스 등장 등). 있으면 target 대신 이 위치를 따라가고, ClearFocus로 target으로 돌아온다.
        private Transform focus;
        private Vector2 focusOffset;
        private float focusBlendSeconds;

        private Camera cam;
        private Vector3 velocity;
        // 추적이 계산한 위치. 화면 흔들림 오프셋은 여기에 더해 transform에만 반영해 추적 보간에 되먹임되지 않게 한다.
        private Vector3 basePosition;
        private bool snapPending;
        private bool subscribed;

        public Transform Target => target;

        /// <summary>연출용 임시 초점이 걸려 있는지(대상이 사라졌으면 false).</summary>
        public bool HasFocus => focus != null;

        /// <summary>
        /// 연출용으로 카메라가 따라갈 대상을 잠시 바꾼다(예: 보스 등장 때 보스를 화면 중앙에).
        /// blendSeconds 동안 부드럽게 이동한다(0이면 기본 추적 보간). 맵 가장자리에서는 맵 밖을 비추지 않는 범위에서 가장 가까운 위치에 선다.
        /// 끝나면 반드시 <see cref="ClearFocus"/>를 불러야 한다. 새 런에서는 자동으로 풀린다.
        /// </summary>
        public void SetFocus(Transform newFocus, float blendSeconds)
        {
            focus = newFocus;
            focusOffset = Vector2.zero;
            focusBlendSeconds = Mathf.Max(0f, blendSeconds);
            returning = false;
            returnRemaining = 0f;
        }

        /// <summary>연출 대상과 그 주위 이펙트가 함께 들어오도록 월드 공간 오프셋을 적용한다.</summary>
        public void SetFocusWithOffset(Transform newFocus, Vector2 worldOffset, float blendSeconds)
        {
            SetFocus(newFocus, blendSeconds);
            focusOffset = worldOffset;
        }

        /// <summary>임시 초점을 풀고 원래 대상(플레이어)으로 blendSeconds 동안 부드럽게 돌아온다. 초점이 없으면 아무것도 하지 않는다.</summary>
        public void ClearFocus(float blendSeconds)
        {
            if (focus == null && focusBlendSeconds <= 0f && !returning) return;
            focus = null;
            focusOffset = Vector2.zero;
            focusBlendSeconds = Mathf.Max(0f, blendSeconds);
            returning = focusBlendSeconds > 0f;
            // 복귀는 거리가 아니라 시간으로도 끝낸다. 플레이어가 계속 움직이면 SmoothDamp(긴 smoothTime)가 이동 목표에
            // 일정한 추적 오차를 남겨 "0.05유닛 이내" 조건을 영원히 못 채우기 때문이다. 정지 대상은 smoothTime의 약 6배면 남은 거리가 2% 아래로 수렴하므로 그때까지를 상한으로 둔다(너무 일찍 끊으면 빠른 추적으로 갑자기 바뀐다).
            returnRemaining = returning ? focusBlendSeconds * 6f : 0f;
        }

        // 복귀 보간 중인지. 원래 대상에 충분히 가까워지거나 returnRemaining(실제 흐른 시간)이 다하면 끝내고 기본 보간으로 돌아간다.
        private bool returning;
        private float returnRemaining;

        /// <summary>복귀 보간 중인지(시험·표시용).</summary>
        public bool IsReturning => returning;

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
        private void OnRunResetRequested()
        {
            focus = null;
            focusOffset = Vector2.zero;
            focusBlendSeconds = 0f;
            returning = false;
            returnRemaining = 0f;
            snapPending = true;
        }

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
            FollowStep(Time.deltaTime);
        }

        /// <summary>
        /// 맵 전환처럼 전투 시간을 정지한 연출의 소유자가 실제 경과 시간으로 초점만 움직인다.
        /// 일반 추적에는 쓰지 않는다. 호출자는 메뉴 등 다른 정지 사유가 있을 때 호출하지 않아야 한다.
        /// </summary>
        public void AdvanceCinematicFocus(float seconds)
        {
            if (focus == null || !(seconds > 0f) || float.IsInfinity(seconds)) return;
            FollowStep(seconds);
        }

        private void FollowStep(float seconds)
        {
            var follow = focus != null ? focus : target;
            if (follow != null && seconds > 0f)
            {
                var offset = focus != null ? new Vector3(focusOffset.x, focusOffset.y, 0f) : Vector3.zero;
                var goal = ClampToBounds(WithCameraZ(follow.position + offset));
                // 초점 이동·복귀 중에는 지정한 시간으로, 아니면 기본 추적 보간으로 따라간다.
                var blending = focus != null || returning;
                var time = blending && focusBlendSeconds > 0f ? focusBlendSeconds : smoothTime;
                var next = time > 0f
                    ? Vector3.SmoothDamp(basePosition, goal, ref velocity, time, Mathf.Infinity, seconds)
                    : goal;

                basePosition = ClampToBounds(next);
                // 복귀가 거의 끝나거나(0.05유닛 이내) 정해진 시간이 다하면 기본 추적으로 돌아간다. 움직이는 대상도 시간으로 끝난다.
                if (returning && focus == null)
                {
                    returnRemaining -= seconds;
                    if (returnRemaining <= 0f || (basePosition - goal).sqrMagnitude < 0.0025f)
                    {
                        returning = false;
                        focusBlendSeconds = 0f;
                        returnRemaining = 0f;
                    }
                }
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
