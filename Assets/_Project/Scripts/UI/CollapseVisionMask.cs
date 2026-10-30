using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// 빙의 직후(붕괴 100)에는 화면 전체가 보이고, 붕괴가 줄수록 플레이어 둘레 원형 시야를 조금씩 좁힌다.
    /// 원 밖은 같은 어둡기로 덮는다. (FR-D03~D05)
    /// 반경은 02 문서 합의대로 Normalized(0~1)로 연속 보간하고, 단계(StageIndex)는 Value로 판정해 경고용으로 둔다.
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

        [Header("시야 (TBD-08 임시값)")]
        [Tooltip("붕괴 0일 때 밝게 보이는 원의 반지름(월드 유닛 = 타일). 붕괴 100에서는 화면 전체가 보이고, 그 사이는 붕괴 값에 비례해 조금씩 줄어든다. 화면은 세로 약 11.25유닛.")]
        [SerializeField, Min(0f)] private float emptyRadius = 2.5f;

        [Tooltip("원 바깥을 덮는 정도. 붕괴 값과 상관없이 고정이다. 0이면 덮지 않고 1이면 완전히 검다.")]
        [SerializeField, Range(0f, 1f)] private float darkness = 0.8f;

        [Tooltip("원 가장자리가 밝음에서 어둠으로 바뀌는 폭(월드 유닛).")]
        [SerializeField, Min(0f)] private float edgeSoftness = 1.5f;

        [Tooltip("빙의·영혼 전환처럼 시야가 크게 바뀔 때 새 값에 다가가는 시간(초). 0이면 바로 바뀐다. 일시정지 중에는 멈춘다.")]
        [SerializeField, Min(0f)] private float transitionSeconds = 0.5f;

        private static readonly int CenterId = Shader.PropertyToID("_Center");
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int DarknessId = Shader.PropertyToID("_Darkness");

        private Material runtimeMaterial;
        private bool subscribed;
        private bool snapPending = true;
        private float radiusVelocity;
        private float darknessVelocity;

        /// <summary>지금 붕괴 값의 FR-D05 단계(0~4). 경고 표시용이고 반경에는 쓰지 않는다. 영혼 상태나 런 밖이면 -1.</summary>
        public int CurrentStage { get; private set; } = -1;

        /// <summary>보간 중인 현재 반지름(월드 유닛).</summary>
        public float CurrentRadius { get; private set; }

        /// <summary>보간 중인 현재 암전 정도(0~1).</summary>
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
                maskImage.enabled = false;
                return;
            }

            var center = (Vector2)cam.WorldToViewportPoint(player.transform.position);
            TargetVision(FullScreenRadius(cam, center), out var stage, out var targetRadius, out var targetDarkness);
            CurrentStage = stage;

            if (snapPending || transitionSeconds <= 0f)
            {
                snapPending = false;
                CurrentRadius = targetRadius;
                CurrentDarkness = targetDarkness;
                radiusVelocity = 0f;
                darknessVelocity = 0f;
            }
            else if (Time.deltaTime > 0f)
            {
                // 붕괴 감소는 프레임마다 아주 조금씩이라 거의 그대로 따라가고, 빙의로 100이 되거나 영혼으로 바뀔 때만 부드럽게 이어 준다.
                CurrentRadius = Mathf.SmoothDamp(CurrentRadius, targetRadius, ref radiusVelocity, transitionSeconds);
                CurrentDarkness = Mathf.SmoothDamp(CurrentDarkness, targetDarkness, ref darknessVelocity, transitionSeconds);
            }

            Apply(cam, center);
        }

        // 원 밖이 하나도 덮이지 않는 반지름: 플레이어에서 가장 먼 화면 모서리까지.
        // 셰이더는 반지름부터 어두워지기 시작하므로 가장자리 폭은 더하지 않는다(더하면 처음 한동안 변화가 안 보인다).
        // 화면 중앙이 아니라 플레이어 기준이라 맵 끝에서 카메라가 멈춰도 붕괴 100에서는 화면 전체가 보인다.
        private float FullScreenRadius(Camera cam, Vector2 center)
        {
            var height = cam.orthographicSize * 2f;
            var dx = Mathf.Max(center.x, 1f - center.x) * height * cam.aspect;
            var dy = Mathf.Max(center.y, 1f - center.y) * height;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>붕괴 비율(0~1)에 맞는 반지름. 1이면 fullRadius(화면 전체), 0이면 emptyRadius.</summary>
        public static float RadiusFor(float collapseNormalized, float fullRadius, float emptyRadius)
            => Mathf.Lerp(emptyRadius, fullRadius, Mathf.Clamp01(collapseNormalized));

        // 영혼 상태는 붕괴가 없으므로(Value 0) 가장 좁은 시야로 보지 않고 덮지 않는다. 영혼 시야는 기획 미정.
        private void TargetVision(float fullRadius, out int stage, out float radius, out float targetDarkness)
        {
            if (player.Form != PlayerForm.Body)
            {
                stage = -1;
                radius = fullRadius;
                targetDarkness = 0f;
                return;
            }

            stage = StageIndex(collapse.Value);
            radius = RadiusFor(collapse.Normalized, fullRadius, emptyRadius);
            targetDarkness = darkness;
        }

        private void Apply(Camera cam, Vector2 center)
        {
            maskImage.enabled = CurrentDarkness > 0.001f;
            if (!maskImage.enabled)
            {
                return;
            }

            // 월드 길이 → 화면 높이 비율. 정사영 카메라의 화면 높이는 orthographicSize * 2.
            var screenHeight = cam.orthographicSize * 2f;

            runtimeMaterial.SetVector(CenterId, new Vector4(center.x, center.y, 0f, 0f));
            runtimeMaterial.SetFloat(RadiusId, CurrentRadius / screenHeight);
            runtimeMaterial.SetFloat(SoftnessId, edgeSoftness / screenHeight);
            runtimeMaterial.SetFloat(AspectId, cam.aspect);
            runtimeMaterial.SetFloat(DarknessId, CurrentDarkness);
        }
    }
}
