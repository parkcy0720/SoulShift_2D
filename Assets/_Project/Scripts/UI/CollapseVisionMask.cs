using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// 붕괴 수치에 따라 플레이어 둘레 원형 시야 밖을 어둡게 덮는다. (FR-D03~D05)
    /// 붕괴 값은 A의 CollapseSystem에서 읽기만 한다. 이동·공격 등 다른 수치는 건드리지 않는다. (FR-D06)
    /// 중심은 카메라 중앙이 아니라 플레이어의 화면 좌표라 맵 끝에서 카메라가 멈춰도 플레이어를 따라간다. (FR-D04)
    /// </summary>
    // 카메라(CameraFollow2D)와 붕괴 감소(CollapseSystem, 10000)가 끝난 뒤 그 프레임의 최종 위치·값을 쓴다.
    [DefaultExecutionOrder(10010)]
    [DisallowMultipleComponent]
    public sealed class CollapseVisionMask : MonoBehaviour
    {
        /// <summary>FR-D05 붕괴 구간 수: 100~51, 50~31, 30~11, 10~1, 0.</summary>
        public const int StageCount = 5;

        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlayerStateController player;

        [Tooltip("비워 두면 player와 같은 오브젝트에서 찾는다.")]
        [SerializeField] private CollapseSystem collapse;

        [Tooltip("플레이어 위치를 화면 좌표로 바꿀 카메라. 비워 두면 Camera.main.")]
        [SerializeField] private Camera viewCamera;

        [SerializeField] private Image maskImage;

        [Tooltip("밝음에서 완전한 어둠까지 그라데이션 전체 폭(월드 유닛). 시야 반경 앞뒤로 절반씩 걸친다. 임시값(TBD-08).")]
        [SerializeField, Min(0f)] private float edgeSoftness = 4.5f;

        [Tooltip("연속적으로 변하는 시야 반경을 따라가는 시간(초). 0이면 바로 바뀐다. 일시정지 중에는 멈춘다.")]
        [SerializeField, Min(0f)] private float transitionSeconds = 0.35f;

        private static readonly int CenterId = Shader.PropertyToID("_Center");
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private Material runtimeMaterial;
        private bool subscribed;
        private bool snapPending = true;
        private float radiusVelocity;
        // 같은 육체에서 붕괴 100의 전체 화면 반경이 커지지 않게 지금까지의 가장 작은 값을 기억한다.
        private float fullScreenRadiusLimit = float.MaxValue;
        private float lastCollapseValue;

        /// <summary>지금 적용 중인 FR-D05 단계(0~4). 영혼 상태나 런 밖이면 -1.</summary>
        public int CurrentStage { get; private set; } = -1;

        /// <summary>보간 중인 현재 반지름(월드 유닛).</summary>
        public float CurrentRadius { get; private set; }

        /// <summary>현재 암전 정도. 몸은 항상 1, 영혼과 런 밖은 0.</summary>
        public float CurrentDarkness { get; private set; }

        /// <summary>
        /// FR-D05 구간 판정. 02 문서 합의대로 Normalized가 아니라 Value(0~100)를 쓴다.
        /// 51 이상 → 0, 31~50 → 1, 11~30 → 2, 0 초과~10 → 3, 0 → 4. 소수는 위 구간에 붙인다(50.5는 0단계).
        /// </summary>
        public static int StageIndex(float collapseValue)
        {
            if (collapseValue > 50f) return 0;
            if (collapseValue > 30f) return 1;
            if (collapseValue > 10f) return 2;
            if (collapseValue > 0f) return 3;
            return 4;
        }

        private void Awake()
        {
            if (collapse == null && player != null)
            {
                collapse = player.GetComponent<CollapseSystem>();
            }

            if (maskImage == null || player == null || collapse == null)
            {
                Debug.LogError("[CollapseVisionMask] Inspector 참조가 없습니다: maskImage, player, collapse 중 비어 있음", this);
                enabled = false;
                return;
            }

            // 공유 머티리얼 에셋을 Play 중에 바꾸지 않도록 복사본에만 값을 넣는다.
            runtimeMaterial = new Material(maskImage.material);
            maskImage.material = runtimeMaterial;
            maskImage.color = Color.white;
            maskImage.raycastTarget = false;

            // 꺼진 동안 시작한 새 런도 놓치지 않도록 RunClock과 같이 Awake~OnDestroy 동안 구독한다.
            if (gameFlow != null)
            {
                gameFlow.RunResetRequested += OnRunResetRequested;
                subscribed = true;
            }
        }

        private void OnDestroy()
        {
            if (subscribed && gameFlow != null)
            {
                gameFlow.RunResetRequested -= OnRunResetRequested;
            }

            subscribed = false;
            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
            }
        }

        // 새 런의 첫 화면에 이전 런의 좁은 시야가 남지 않게 보간 없이 맞춘다.
        private void OnRunResetRequested() => snapPending = true;

        private void LateUpdate()
        {
            // 타이틀·상점·결과 화면에는 마스크를 보이지 않는다. PAUSE는 정지 화면 뒤로 그대로 둔다.
            var inRun = gameFlow == null || gameFlow.State == GameState.Play || gameFlow.State == GameState.Pause;
            var cam = viewCamera != null ? viewCamera : Camera.main;
            if (!inRun || cam == null || !cam.orthographic)
            {
                CurrentStage = -1;
                CurrentDarkness = 0f;
                maskImage.enabled = false;
                snapPending = true;
                return;
            }

            if (player.Form != PlayerForm.Body)
            {
                CurrentStage = -1;
                CurrentDarkness = 0f;
                maskImage.enabled = false;
                snapPending = true;
                return;
            }

            // 월드 길이 → 화면 높이 비율. 정사영 카메라의 화면 높이는 orthographicSize * 2.
            var screenHeight = cam.orthographicSize * 2f;
            Vector2 center = cam.WorldToViewportPoint(player.transform.position);
            // 새 육체·새 런(붕괴가 다시 차오름)이나 마스크가 꺼졌다 켜졌을 때만 기준을 다시 잡는다.
            if (snapPending || collapse.Value > lastCollapseValue)
            {
                fullScreenRadiusLimit = float.MaxValue;
            }

            lastCollapseValue = collapse.Value;
            var fullScreenRadius = CollapseVisionProfile.LimitFullScreenRadius(
                CollapseVisionProfile.FullScreenRadius(center, cam.aspect, screenHeight, edgeSoftness),
                ref fullScreenRadiusLimit);
            var targetRadius = CollapseVisionProfile.EvaluateRadius(collapse.Value, fullScreenRadius);
            var stage = StageIndex(collapse.Value);
            CurrentStage = stage;
            CurrentDarkness = 1f;

            if (snapPending || transitionSeconds <= 0f)
            {
                snapPending = false;
                CurrentRadius = targetRadius;
                radiusVelocity = 0f;
            }
            else if (Time.deltaTime > 0f)
            {
                CurrentRadius = Mathf.SmoothDamp(CurrentRadius, targetRadius, ref radiusVelocity, transitionSeconds);
            }

            Apply(cam, center, screenHeight);
        }

        private void Apply(Camera cam, Vector2 center, float screenHeight)
        {
            maskImage.enabled = true;

            runtimeMaterial.SetVector(CenterId, new Vector4(center.x, center.y, 0f, 0f));
            runtimeMaterial.SetFloat(RadiusId, CurrentRadius / screenHeight);
            runtimeMaterial.SetFloat(SoftnessId, edgeSoftness / screenHeight);
            runtimeMaterial.SetFloat(AspectId, cam.aspect);
        }
    }
}
