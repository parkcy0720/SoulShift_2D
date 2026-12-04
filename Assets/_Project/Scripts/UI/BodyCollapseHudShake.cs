using SoulShift.Core;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.UI
{
    /// <summary>
    /// 육체 붕괴 HUD 흔들림. 육체 상태에서 붕괴 값이 임계값(%) 이하이면 HUD를 흔들고, 0에 가까울수록 세게 흔든다.
    /// 2026-12-03 회의(#707): 영혼 붕괴와 육체 붕괴의 효과를 맞바꿨다. 예전(#632)에는 영혼 시간이 흔들림이었고,
    /// 지금은 육체 붕괴가 흔들림, 영혼 시간이 시야 축소(CollapseVisionMask)다. 플레이어 값은 읽기만 한다.
    /// HUDController가 자기 루트에 붙이고 Inspector 값을 넘긴다. 다른 코드가 옮긴 위치는 건드리지 않도록 자기가 더한 만큼만 되돌린다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class BodyCollapseHudShake : MonoBehaviour
    {
        // 흔들림 위치를 바꾸는 간격(초). 프레임 속도와 상관없이 같은 떨림이 보이게 한다.
        private const float StepSeconds = 1f / 30f;

        private PlayerStateController player;
        private CollapseSystem collapse;
        private GameFlow flow;
        private float threshold, maxOffset;
        private RectTransform rect;
        private Vector2 applied;
        private float nextStepAt;
        // 게임의 무작위 순서(생성 등)에 영향을 주지 않게 따로 둔다.
        private readonly System.Random random = new System.Random();

        public static BodyCollapseHudShake Attach(GameObject root, PlayerStateController player, GameFlow flow,
            float thresholdPercent, float maxOffsetPixels)
        {
            if (root == null) return null;
            var shake = root.GetComponent<BodyCollapseHudShake>();
            if (shake == null) shake = root.AddComponent<BodyCollapseHudShake>();
            shake.player = player;
            shake.collapse = player != null ? player.GetComponent<CollapseSystem>() : null;
            shake.flow = flow;
            shake.threshold = thresholdPercent;
            shake.maxOffset = maxOffsetPixels;
            return shake;
        }

        /// <summary>
        /// 남은 붕괴(%)에 대한 흔들림 크기(640x360 기준 px). 임계값보다 크면 0, 임계값에서 1px, 0%에서 최대값.
        /// 임계값이나 최대값이 0 이하면 끈다.
        /// </summary>
        public static float Amplitude(float percent, float thresholdPercent, float maxOffsetPixels)
        {
            if (float.IsNaN(percent) || !(thresholdPercent > 0f) || !(maxOffsetPixels > 0f) || percent > thresholdPercent) return 0f;
            return Mathf.Lerp(Mathf.Min(1f, maxOffsetPixels), maxOffsetPixels, 1f - Mathf.Clamp01(percent / thresholdPercent));
        }

        private void Awake() => rect = (RectTransform)transform;

        private void OnDisable() => Move(Vector2.zero);

        private void LateUpdate()
        {
            var amplitude = 0f;
            // 붕괴 0은 육체가 사라지는 순간이라 흔들지 않는다(소멸 연출과 겹치지 않게).
            if (player != null && collapse != null && flow != null && flow.IsPlaying
                && player.Form == PlayerForm.Body && collapse.Value > 0f)
                amplitude = Amplitude(collapse.Normalized * 100f, threshold, maxOffset);

            if (amplitude <= 0f)
            {
                Move(Vector2.zero);
                return;
            }

            if (Time.unscaledTime < nextStepAt) return;
            nextStepAt = Time.unscaledTime + StepSeconds;
            // 픽셀 그림이 번지지 않게 정수 픽셀로 옮긴다.
            var limit = Mathf.Max(1, Mathf.RoundToInt(amplitude));
            Move(new Vector2(random.Next(-limit, limit + 1), random.Next(-limit, limit + 1)));
        }

        private void Move(Vector2 offset)
        {
            if (rect == null || offset == applied) return;
            rect.anchoredPosition += offset - applied;
            applied = offset;
        }
    }
}
