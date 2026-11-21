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

        private PlayerStateController player;
        private float value;

        public float Value => value;
        public float Max => MaxCollapse;
        public float Normalized => value / MaxCollapse;
        public float RemainingSeconds => Normalized * Mathf.Max(1f, durationSeconds);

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
            if (PlayerPauseRule.IsGamePaused()) return;

            // 최종 보스전 동안은 DrainSpeedMultiplier(1.1배, #553)만큼 빨리 줄어든다.
            SetValue(Mathf.Max(0f, value - MaxCollapse / Mathf.Max(1f, durationSeconds)
                * PlayerDrainRules.Drain(Time.deltaTime, player.DrainSpeedMultiplier)));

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
#endif

        private void SetValue(float newValue)
        {
            if (Mathf.Approximately(value, newValue)) return;

            value = newValue;
            Changed?.Invoke(value, MaxCollapse);
        }
    }
}
