using System;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 육체의 남은 수명(붕괴)을 관리한다. 피해는 붕괴를 줄이지 않는다.
    /// HUD·시야는 Value(0~100) 또는 Normalized(0~1)를 읽는다.
    /// </summary>
    [RequireComponent(typeof(PlayerStateController))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)]
    public class CollapseSystem : MonoBehaviour
    {
        private const float MaxCollapse = 100f;

        [Tooltip("붕괴가 100에서 0이 되기까지 걸리는 시간(초). 기본 약 1분.")]
        [SerializeField, Min(1f)] private float durationSeconds = 60f;

        [Tooltip("영혼 사냥꾼 전투 중 붕괴가 100에서 0이 되기까지 걸리는 시간(초). 기본 30초(AD-Q52, #687). 다른 구간에는 쓰지 않는다.")]
        [SerializeField, Min(1f)] private float hunterFightDurationSeconds = PlayerDrainRules.DefaultHunterFightCollapseSeconds;

        private PlayerStateController player;
        private float value;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private bool frozenForTesting;
#endif

        public float Value => value;
        public float Max => MaxCollapse;
        public float Normalized => value / MaxCollapse;
        public float RemainingSeconds => Normalized * Mathf.Max(1f, CurrentDurationSeconds);

        /// <summary>지금 붕괴 100→0에 걸리는 시간(초). 사냥꾼 전투 중이면 30초(Inspector), 아니면 평소 값.</summary>
        public float CurrentDurationSeconds => PlayerDrainRules.CollapseSeconds(
            durationSeconds, hunterFightDurationSeconds, player != null && player.IsHunterFight);

        /// <summary>(현재 값, 최대값 100). 값이 바뀐 뒤 호출된다.</summary>
        public event Action<float, float> Changed;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            // 비활성 중에도 실제 육체 전환은 반영한다. 다시 켜는 것만으로 충전하지 않는다.
            player.FormChanged += OnFormChanged;
            OnFormChanged(player.Form);
        }

        private void OnDestroy()
        {
            if (player != null) player.FormChanged -= OnFormChanged;
        }

        // 영혼→육체 및 육체→육체 전환에서만 100으로 초기화한다.
        private void OnFormChanged(PlayerForm form)
        {
            SetValue(form == PlayerForm.Body ? MaxCollapse : 0f);
        }

        // 전투의 Update/기본 순서 LateUpdate 이후 판정한다.
        // 피해를 주는 스크립트의 실행 순서는 10000보다 작아야 한다.
        private void LateUpdate()
        {
            if (player.Form != PlayerForm.Body || player.IsGameOverRequested) return;
            if (PlayerPauseRule.IsPlayerControlLocked()) return;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (frozenForTesting) return; // 개발자 창 "붕괴 고정"(#688). 0이 되지 않으므로 이탈도 없다.
#endif
            // 사냥꾼 전투 중에는 100→0이 30초에 끝나도록 CurrentDurationSeconds가 짧아진다(AD-Q52, #687).
            SetValue(Mathf.Max(0f, value - MaxCollapse / Mathf.Max(1f, CurrentDurationSeconds) * Time.deltaTime));

            if (value <= 0f)
            {
                player.LeaveBody(BodyLeaveReason.Collapse);
            }
        }

        /// <summary>
        /// QA용 개발자 창(#393)에서 현재 육체의 붕괴 값을 바꾼다. 1~100으로 자르고, 정지 중에도 바꿀 수 있다.
        /// 영혼 상태이거나 게임 오버를 요청한 뒤면 false. 바꾼 뒤에는 이 값에서 평소처럼 줄어든다.
        /// 에디터·개발 빌드 전용이며 릴리스 빌드에는 컴파일되지 않는다.
        /// </summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TrySetValueForTesting(float newValue)
        {
            if (player == null || player.Form != PlayerForm.Body || player.IsGameOverRequested) return false;
            if (float.IsNaN(newValue)) return false;

            SetValue(Mathf.Clamp(newValue, 1f, MaxCollapse));
            return true;
        }

        /// <summary>
        /// 개발자 창(#688)에서 붕괴 값을 delta만큼 늘린다(음수면 줄임). 1~100으로 자르고 정지 중에도 쓸 수 있다.
        /// 영혼 상태·게임 오버 요청 뒤면 false. 에디터·개발 빌드 전용이다.
        /// </summary>
        public bool TryAddValueForTesting(float delta)
        {
            if (player == null || player.Form != PlayerForm.Body || player.IsGameOverRequested) return false;
            if (float.IsNaN(delta)) return false;

            SetValue(Mathf.Clamp(value + delta, 1f, MaxCollapse));
            return true;
        }

        /// <summary>개발자 창(#688) "붕괴 고정". 켜면 붕괴가 줄지 않는다. 새 런(ResetForNewRun)에서 꺼진다.</summary>
        public bool IsFrozenForTesting
        {
            get => frozenForTesting;
            set => frozenForTesting = value;
        }
#else
        public bool IsFrozenForTesting { get => false; set { } }
#endif

        /// <summary>새 런 시작 시 시험용 고정을 끈다. 붕괴 값은 FormChanged가 처리한다.</summary>
        public void ResetForNewRun()
        {
            IsFrozenForTesting = false;
        }

        private void SetValue(float newValue)
        {
            if (Mathf.Approximately(value, newValue)) return;

            value = newValue;
            Changed?.Invoke(value, MaxCollapse);
        }
    }
}
