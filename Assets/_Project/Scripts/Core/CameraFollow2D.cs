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

        [Tooltip("추적 보간 시간(초). 요구사항 초기값 0.12, 조정 범위 0.1~0.2. 0이면 즉시 따라간다.")]
        [SerializeField, Range(0f, 0.5f)] private float smoothTime = 0.12f;

        [Tooltip("시작할 때 보간 없이 대상 위치로 바로 옮긴다.")]
        [SerializeField] private bool snapOnStart = true;

        private Camera cam;
        private Vector3 velocity;

        public Transform Target => target;

        private void Awake()
        {
            cam = GetComponent<Camera>();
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
            transform.position = ClampToBounds(WithCameraZ(target.position));
        }

        // 이동은 FixedUpdate·Update에서 끝나므로 LateUpdate에서 따라가야 떨림이 없다.
        private void LateUpdate()
        {
            // 일시정지(timeScale 0) 중에는 deltaTime이 0이라 카메라도 멈춘다.
            if (target == null || Time.deltaTime <= 0f) return;

            var goal = ClampToBounds(WithCameraZ(target.position));
            var next = smoothTime > 0f
                ? Vector3.SmoothDamp(transform.position, goal, ref velocity, smoothTime)
                : goal;

            transform.position = ClampToBounds(next);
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
