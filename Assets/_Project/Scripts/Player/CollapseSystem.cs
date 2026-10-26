using System;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 육체의 남은 수명(붕괴)을 소유한다. 육체 진입 시 최대치에서 시작해 시간에 따라 0까지 줄고,
    /// 0이 되면 PlayerStateController에 영혼 전환을 요청한다. 피해는 붕괴를 줄이지 않는다.
    /// 시야 효과·HUD는 Value·Normalized를 읽거나 Changed 이벤트만 받는다.
    /// </summary>
    [RequireComponent(typeof(PlayerStateController))]
    public class CollapseSystem : MonoBehaviour
    {
        [Tooltip("붕괴 최대값. 육체에 들어갈 때 이 값으로 시작한다.")]
        [SerializeField, Min(1f)] private float maxCollapse = 100f;

        [Tooltip("붕괴가 최대값에서 0이 되기까지 걸리는 시간(초). 기본 약 2분. 테스트할 때 줄여서 쓴다.")]
        [SerializeField, Min(1f)] private float durationSeconds = 120f;

        private PlayerStateController player;
        private float value;

        /// <summary>현재 붕괴 값(0~최대). 영혼 상태에서는 0.</summary>
        public float Value => value;

        public float Max => maxCollapse;

        /// <summary>0~1로 맞춘 값. 시야 반경 계산용.</summary>
        public float Normalized => maxCollapse > 0f ? value / maxCollapse : 0f;

        /// <summary>(현재 값, 최대값). 값이 바뀔 때 호출된다. UI·시야 효과는 읽기만 한다.</summary>
        public event Action<float, float> Changed;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
        }

        private void OnEnable()
        {
            player.FormChanged += OnFormChanged;
            OnFormChanged(player.Form);
        }

        private void OnDisable()
        {
            player.FormChanged -= OnFormChanged;
        }

        // 영혼→육체, 육체→육체 직접 전환 모두 FormChanged(Body)가 호출되므로 붕괴는 항상 최대로 다시 시작한다.
        private void OnFormChanged(PlayerForm form)
        {
            SetValue(form == PlayerForm.Body ? maxCollapse : 0f);
        }

        // 같은 프레임에 피해(Update)로 HP가 0이 되었다면 게임 오버가 먼저 확정되도록 LateUpdate에서 처리한다.
        private void LateUpdate()
        {
            if (player.Form != PlayerForm.Body) return;
            if (PlayerPauseRule.IsGamePaused()) return;

            SetValue(Mathf.Max(0f, value - maxCollapse / durationSeconds * Time.deltaTime));

            if (value <= 0f)
            {
                player.LeaveBody("붕괴 0");
            }
        }

        private void SetValue(float newValue)
        {
            if (Mathf.Approximately(value, newValue)) return;

            value = newValue;
            Changed?.Invoke(value, maxCollapse);
        }
    }
}
