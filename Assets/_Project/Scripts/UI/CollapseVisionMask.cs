using System;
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

        [Serializable]
        public struct Vision
        {
            [Tooltip("밝게 보이는 원의 반지름(월드 유닛 = 타일).")]
            [Min(0f)] public float radius;

            [Tooltip("원 바깥을 덮는 정도. 0이면 덮지 않고 1이면 완전히 검다.")]
            [Range(0f, 1f)] public float darkness;

            public Vision(float radius, float darkness)
            {
                this.radius = radius;
                this.darkness = darkness;
            }
        }

        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlayerStateController player;

        [Tooltip("비워 두면 player와 같은 오브젝트에서 찾는다.")]
        [SerializeField] private CollapseSystem collapse;

        [Tooltip("플레이어 위치를 화면 좌표로 바꿀 카메라. 비워 두면 Camera.main.")]
        [SerializeField] private Camera viewCamera;

        [SerializeField] private Image maskImage;

        [Header("단계별 시야 (TBD-08 임시값)")]
        [Tooltip("순서: 붕괴 100~51, 50~31, 30~11, 10~1, 0 (FR-D05). 화면은 세로 약 11.25유닛.")]
        [SerializeField] private Vision[] stages =
        {
            new Vision(9f, 0.55f),
            new Vision(7f, 0.7f),
            new Vision(5f, 0.85f),
            new Vision(3.5f, 0.95f),
            new Vision(2.5f, 1f),
        };

        [Tooltip("영혼 상태의 시야. 기획 미정이라 기본은 암전 없음.")]
        [SerializeField] private Vision soulVision = new Vision(9f, 0f);

        [Tooltip("원 가장자리가 밝음에서 어둠으로 바뀌는 폭(월드 유닛).")]
        [SerializeField, Min(0f)] private float edgeSoftness = 1.5f;

        [Tooltip("단계가 바뀔 때 새 값에 다가가는 시간(초). 0이면 바로 바뀐다. 일시정지 중에는 멈춘다.")]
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

        /// <summary>지금 적용 중인 FR-D05 단계(0~4). 영혼 상태나 런 밖이면 -1.</summary>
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

            if (stages == null || stages.Length != StageCount)
            {
                Debug.LogError($"[CollapseVisionMask] stages는 FR-D05 구간 수와 같은 {StageCount}개여야 합니다.", this);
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

            var target = TargetVision(out var stage);
            CurrentStage = stage;

            if (snapPending || transitionSeconds <= 0f)
            {
                snapPending = false;
                CurrentRadius = target.radius;
                CurrentDarkness = target.darkness;
                radiusVelocity = 0f;
                darknessVelocity = 0f;
            }
            else if (Time.deltaTime > 0f)
            {
                CurrentRadius = Mathf.SmoothDamp(CurrentRadius, target.radius, ref radiusVelocity, transitionSeconds);
                CurrentDarkness = Mathf.SmoothDamp(CurrentDarkness, target.darkness, ref darknessVelocity, transitionSeconds);
            }

            Apply(cam);
        }

        // 영혼 상태는 붕괴가 없으므로(Value 0) 0단계로 보지 않고 영혼 시야를 쓴다.
        private Vision TargetVision(out int stage)
        {
            if (player.Form != PlayerForm.Body)
            {
                stage = -1;
                return soulVision;
            }

            stage = StageIndex(collapse.Value);
            return stages[stage];
        }

        private void Apply(Camera cam)
        {
            maskImage.enabled = CurrentDarkness > 0.001f;
            if (!maskImage.enabled)
            {
                return;
            }

            // 월드 길이 → 화면 높이 비율. 정사영 카메라의 화면 높이는 orthographicSize * 2.
            var screenHeight = cam.orthographicSize * 2f;
            var center = cam.WorldToViewportPoint(player.transform.position);

            runtimeMaterial.SetVector(CenterId, new Vector4(center.x, center.y, 0f, 0f));
            runtimeMaterial.SetFloat(RadiusId, CurrentRadius / screenHeight);
            runtimeMaterial.SetFloat(SoftnessId, edgeSoftness / screenHeight);
            runtimeMaterial.SetFloat(AspectId, cam.aspect);
            runtimeMaterial.SetFloat(DarknessId, CurrentDarkness);
        }
    }
}
