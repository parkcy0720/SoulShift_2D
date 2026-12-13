using SoulShift.Core;
using SoulShift.MapEffects;
using SoulShift.MapEffectsIntegration;
using SoulShift.Player;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// 영혼 붕괴(남은 영혼 시간)에 따라 플레이어 둘레 원형 시야 밖을 어둡게 덮는다. (FR-D03~D05)
    /// 2026-12-03 회의(#707): 영혼 붕괴와 육체 붕괴의 효과를 맞바꿨다. 영혼은 시야 축소, 육체는 HUD 흔들림(CollapseHudShake)이다.
    /// 남은 영혼 시간을 시야 값(0~100)으로 바꿔 예전 붕괴 값 자리에 넣어 같은 구간·반경 곡선을 쓴다.
    /// #757: 남은 시간이 shrinkStartSeconds(20초) 이상이면 전체 화면이고, 그때부터 0초까지 줄어 암전된다(초 기준).
    /// 플레이어 값은 읽기만 한다. 이동·공격 등 다른 수치는 건드리지 않는다. (FR-D06)
    /// 중심은 카메라 중앙이 아니라 플레이어의 화면 좌표라 맵 끝에서 카메라가 멈춰도 플레이어를 따라간다. (FR-D04)
    /// </summary>
    // 카메라(CameraFollow2D)와 영혼 시간 감소(PlayerStateController.Update)가 끝난 뒤 그 프레임의 최종 위치·값을 쓴다.
    [DefaultExecutionOrder(10010)]
    [DisallowMultipleComponent]
    public sealed class CollapseVisionMask : MonoBehaviour
    {
        /// <summary>FR-D05 붕괴 구간 수: 100~51, 50~31, 30~11, 10~1, 0.</summary>
        public const int StageCount = 5;

        private const float MaxFadeStepSeconds = 0.05f;

        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlayerStateController player;

        [Tooltip("플레이어 위치를 화면 좌표로 바꿀 카메라. 비워 두면 Camera.main.")]
        [SerializeField] private Camera viewCamera;

        [SerializeField] private Image maskImage;

        [Tooltip("선택. 보스 등장 연출 동안 시야를 화면 전체로 넓혀 포탈·보스가 가려지지 않게 한다. 비우면 시작 때 한 번 찾는다.")]
        [SerializeField] private SoulShift.Bosses.BossArrivalSequence bossArrival;

        [Tooltip("밝음에서 완전한 어둠까지 그라데이션 전체 폭(월드 유닛). 시야 반경 앞뒤로 절반씩 걸친다. 임시값(TBD-08).")]
        [SerializeField, Min(0f)] private float edgeSoftness = 4.5f;

        [Tooltip("영혼 남은 시간이 이 값(초) 아래로 내려가면 시야가 줄기 시작해 0초에 암전된다. 제한 시간과 상관없이 초 기준이다(#757). 임시값.")]
        [SerializeField, Min(0.1f)] private float shrinkStartSeconds = 20f;

        [Tooltip("연속적으로 변하는 시야 반경을 따라가는 시간(초). 0이면 바로 바뀐다. 일시정지 중에는 멈춘다.")]
        [SerializeField, Min(0f)] private float transitionSeconds = 0.35f;

        [Tooltip("몸 전환 때 어두워지는 시간(초). 일시정지 중에도 진행한다. 임시값(TBD-08).")]
        [SerializeField, Min(0f)] private float fadeRiseSeconds = 0.1f;

        [Tooltip("몸 전환 때 다시 밝아지는 시간(초). 일시정지 중에도 진행한다. 임시값(TBD-08).")]
        [SerializeField, Min(0f)] private float fadeFallSeconds = 0.3f;

        [Tooltip("공포 맵에서 면역이 아닌 육체의 시야 반경(월드 유닛).")]
        [SerializeField, Min(0f)] private float fearRadius = 6f;

        [Tooltip("공포 맵에서 시야가 줄어들거나 넓어지는 데 걸리는 시간(초).")]
        [FormerlySerializedAs("fearRecoverySeconds")]
        [SerializeField, Min(0f)] private float fearTransitionSeconds = 0.6f;

        private static readonly int CenterId = Shader.PropertyToID("_Center");
        private static readonly int RadiusId = Shader.PropertyToID("_Radius");
        private static readonly int SoftnessId = Shader.PropertyToID("_Softness");
        private static readonly int AspectId = Shader.PropertyToID("_Aspect");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private Material runtimeMaterial;
        private bool subscribed;
        private bool snapPending = true;
        private float radiusVelocity;
        // 같은 영혼 상태에서 100%의 전체 화면 반경이 커지지 않게 지금까지의 가장 작은 값을 기억한다.
        private float fullScreenRadiusLimit = float.MaxValue;
        private float lastSoulPercent;
        private bool fadeActive;
        private float fadeElapsed;
        private float shownFadeElapsed;
        private bool arrivalSearched;
        private float fearAmount;

        /// <summary>지금 적용 중인 FR-D05 단계(0~4). 육체 상태나 런 밖이면 -1.</summary>
        public int CurrentStage { get; private set; } = -1;

        /// <summary>보간 중인 현재 반지름(월드 유닛).</summary>
        public float CurrentRadius { get; private set; }

        /// <summary>현재 암전 정도. 영혼은 항상 1, 육체와 런 밖은 0.</summary>
        public float CurrentDarkness { get; private set; }

        /// <summary>몸 전환 페이드의 현재 어둡기(0~1). 페이드 중이 아니면 0.</summary>
        public float TransitionFade { get; private set; }

        /// <summary>
        /// FR-D05 구간 판정. 남은 영혼 시간 비율(0~100)을 넣는다.
        /// 51 이상 → 0, 31~50 → 1, 11~30 → 2, 0 초과~10 → 3, 0 → 4. 소수는 위 구간에 붙인다(50.5는 0단계).
        /// </summary>
        public static int StageIndex(float percent)
        {
            if (percent > 50f) return 0;
            if (percent > 30f) return 1;
            if (percent > 10f) return 2;
            if (percent > 0f) return 3;
            return 4;
        }

        /// <summary>남은 영혼 시간 비율(0~100). 제한 시간이 없으면 100.</summary>
        public static float SoulPercent(float remaining, float limit) =>
            limit > 0f ? Mathf.Clamp(remaining / limit * 100f, 0f, 100f) : 100f;

        private void Awake()
        {
            if (maskImage == null || player == null)
            {
                Debug.LogError("[CollapseVisionMask] Inspector 참조가 없습니다: maskImage, player 중 비어 있음", this);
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

            player.FormChanged += OnFormChanged;
            player.BodyDissolved += OnBodyDissolved;
        }

        private void OnDestroy()
        {
            if (subscribed && gameFlow != null)
            {
                gameFlow.RunResetRequested -= OnRunResetRequested;
            }

            subscribed = false;
            if (player != null)
            {
                player.FormChanged -= OnFormChanged;
                player.BodyDissolved -= OnBodyDissolved;
            }

            if (runtimeMaterial != null)
            {
                Destroy(runtimeMaterial);
            }
        }

        // 새 런의 첫 화면에 이전 런의 좁은 시야가 남지 않게 보간 없이 맞춘다.
        private void OnRunResetRequested()
        {
            snapPending = true;
            fadeActive = false;
            fearAmount = 0f;
        }

        // 영혼→육체, 육체→육체 빙의. 새 런의 영혼 시작은 Body가 아니라서 페이드하지 않는다.
        private void OnFormChanged(PlayerForm form)
        {
            if (form != PlayerForm.Body) return;
            if (player.IsPossessionAnimating) fadeActive = false;
            else BeginFade();
        }

        // 육체는 시야가 좁아지지 않으므로(#707) 붕괴 0이든 자발 이탈이든 어두워졌다가 밝아진다.
        private void OnBodyDissolved(BodyDefinition body, BodyLeaveReason reason) => BeginFade();

        private void BeginFade()
        {
            fadeActive = true;
            fadeElapsed = 0f;
        }

        private void UpdateFade()
        {
            if (!fadeActive)
            {
                TransitionFade = 0f;
                return;
            }

            // 어둡기와 시야 해제 판단이 같은 시점 값을 쓰도록 증가 전 값을 따로 둔다.
            shownFadeElapsed = fadeElapsed;
            TransitionFade = CollapseVisionProfile.TransitionFade(fadeElapsed, fadeRiseSeconds, fadeFallSeconds);
            // 선택 화면으로 시간이 멈춰도 검은 화면이 남지 않게 실제 시간으로 진행한다.
            // 프레임이 크게 끊겨도 페이드가 통째로 건너뛰어지지 않게 한 프레임 진행량을 제한한다.
            fadeElapsed += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStepSeconds);
            if (fadeElapsed > fadeRiseSeconds + fadeFallSeconds) fadeActive = false;
        }

        private void LateUpdate()
        {
            // 타이틀·상점·결과 화면에는 마스크를 보이지 않는다. PAUSE는 정지 화면 뒤로 그대로 둔다.
            var inRun = gameFlow == null || gameFlow.State == GameState.Play || gameFlow.State == GameState.Pause;
            var cam = viewCamera != null ? viewCamera : Camera.main;
            if (!inRun || cam == null || !cam.orthographic)
            {
                CurrentStage = -1;
                CurrentDarkness = 0f;
                TransitionFade = 0f;
                fadeActive = false;
                fearAmount = 0f;
                maskImage.enabled = false;
                snapPending = true;
                return;
            }

            var bossCinematic = IsBossCinematic();
            UpdateFear(bossCinematic);

            // 월드 길이 → 화면 높이 비율. 정사영 카메라의 화면 높이는 orthographicSize * 2.
            var screenHeight = cam.orthographicSize * 2f;
            Vector2 center = cam.WorldToViewportPoint(player.transform.position);
            var screenRadius = CollapseVisionProfile.FullScreenRadius(center, cam.aspect, screenHeight, edgeSoftness);
            var fearLimit = fearAmount > 0f
                ? Mathf.Lerp(screenRadius, Mathf.Min(screenRadius, fearRadius), fearAmount)
                : float.PositiveInfinity;

            if (player.IsPossessionAnimating)
            {
                // 빙의 전용 조명 위로 공포 시야만 유지한다.
                TransitionFade = 0f;
                snapPending = true;
                if (fearAmount > 0f) Apply(cam, center, screenHeight, fearLimit);
                else maskImage.enabled = false;
                return;
            }

            UpdateFade();

            if (player.Form != PlayerForm.Soul)
            {
                CurrentStage = -1;
                CurrentDarkness = 0f;
                snapPending = true;
                // 페이드 첫 프레임은 어둡기가 0이어도 좁아진 시야를 유지해야 화면이 번쩍이지 않는다.
                if (!fadeActive && TransitionFade <= 0f && fearAmount <= 0f)
                {
                    maskImage.enabled = false;
                    return;
                }

                // 빙의하며 어두워지는 동안은 영혼 때의 좁은 시야를 유지하고, 다 어두워진 뒤에는 원을 없애 페이드만 남긴다.
                var pastPeak = CollapseVisionProfile.IsPastFadePeak(shownFadeElapsed, fadeRiseSeconds);
                var bodyRadius = (fadeActive || TransitionFade > 0f) && !pastPeak ? CurrentRadius : screenRadius;
                Apply(cam, center, screenHeight, Mathf.Min(bodyRadius, fearLimit));
                return;
            }

            var percent = SoulPercent(player.SoulTimeRemaining, player.SoulTimeLimit);
            // 새 영혼·새 런·영혼 시간 연장(부활권)이나 마스크가 꺼졌다 켜졌을 때만 기준을 다시 잡는다.
            if (snapPending || percent > lastSoulPercent)
            {
                fullScreenRadiusLimit = float.MaxValue;
            }

            lastSoulPercent = percent;
            var fullScreenRadius = CollapseVisionProfile.LimitFullScreenRadius(
                screenRadius,
                ref fullScreenRadiusLimit);
            var visionValue = CollapseVisionProfile.SoulVisionValue(player.SoulTimeRemaining, player.SoulTimeLimit, shrinkStartSeconds);
            var targetRadius = CollapseVisionProfile.EvaluateRadius(visionValue, fullScreenRadius, edgeSoftness);
            // 보스 등장 연출(컷씬·필드 확장) 동안은 영혼 시간과 상관없이 화면 전체를 보여 준다(PR #335 리뷰 P2).
            // 전투가 시작되면 원래 반경으로 부드럽게 돌아간다.
            if (bossCinematic)
            {
                targetRadius = screenRadius;
            }
            var stage = StageIndex(visionValue);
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

            Apply(cam, center, screenHeight, Mathf.Min(CurrentRadius, fearLimit));
        }

        private void UpdateFear(bool bossCinematic)
        {
            var host = MapEffectHost.Current;
            if (host == null || host.Manager.Map != MapEffectMap.FearGraveyard || bossCinematic)
            {
                fearAmount = 0f;
                return;
            }

            // 빙의 연출이 끝난 첫 프레임부터 면역 해제가 보이도록 연출 중에는 반경을 유지한다.
            if (player.IsPossessionAnimating) return;

            var immune = host.Manager.IsImmune;
            // 즉시 빙의 경로에서도 몸 전환 암전이 시야 확장을 덮지 않게 한다.
            if (immune && fearAmount > 0f && player.Form == PlayerForm.Body) fadeActive = false;

            var targetAmount = immune ? 0f : 1f;
            fearAmount = fearTransitionSeconds > 0f
                ? Mathf.MoveTowards(fearAmount, targetAmount, Time.deltaTime / fearTransitionSeconds)
                : targetAmount;
        }

        private bool IsBossCinematic()
        {
            if (bossArrival == null && !arrivalSearched)
            {
                arrivalSearched = true;
                bossArrival = FindFirstObjectByType<SoulShift.Bosses.BossArrivalSequence>();
            }

            return bossArrival != null && bossArrival.isActiveAndEnabled && bossArrival.IsCinematic;
        }

        private void Apply(Camera cam, Vector2 center, float screenHeight, float radius)
        {
            maskImage.enabled = true;

            runtimeMaterial.SetVector(CenterId, new Vector4(center.x, center.y, 0f, 0f));
            runtimeMaterial.SetFloat(RadiusId, radius / screenHeight);
            runtimeMaterial.SetFloat(SoftnessId, edgeSoftness / screenHeight);
            runtimeMaterial.SetFloat(AspectId, cam.aspect);
            runtimeMaterial.SetFloat(FadeId, TransitionFade);
        }
    }
}
