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

        [Tooltip("붕괴가 100에서 0이 되기까지 걸리는 시간(초). 기본 약 2분.")]
        [SerializeField, Min(1f)] private float durationSeconds = 120f;

        private PlayerStateController player;
        private float value;

        public float Value => value;
        public float Max => MaxCollapse;
        public float Normalized => value / MaxCollapse;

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

            SetValue(Mathf.Max(0f, value - MaxCollapse / Mathf.Max(1f, durationSeconds) * Time.deltaTime));

            if (value <= 0f)
            {
                player.LeaveBody(BodyLeaveReason.Collapse);
            }
        }

        private void SetValue(float newValue)
        {
            if (Mathf.Approximately(value, newValue)) return;

            value = newValue;
            Changed?.Invoke(value, MaxCollapse);
        }
    }
}
