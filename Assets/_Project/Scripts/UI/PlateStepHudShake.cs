using SoulShift.Core;
using SoulShift.InspectorMap;
using UnityEngine;

namespace SoulShift.UI
{
    /// <summary>
    /// #793 발판 밟기 HUD 흔들림. 발판 맵(영혼 감찰관 전투, 영혼 사냥꾼의 발판 맵)에서 발판이 작동한 순간 HUD를 짧게 흔들고
    /// 점점 약해지며 제자리로 돌아온다. 면역(암살자·영혼)은 발판이 작동하지 않아 신호가 오지 않으므로 흔들리지 않는다.
    /// 일시정지 중에는 멈추고, 새 런·게임 오버·클리어에서는 바로 끝낸다.
    /// 다른 흔들림(BodyCollapseHudShake)과 겹쳐도 되도록 자기가 더한 만큼만 되돌린다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class PlateStepHudShake : MonoBehaviour
    {
        private const float StepSeconds = 1f / 30f;

        private GameFlow flow;
        private InspectorObservationMap plates;
        private float duration, maxOffset, remaining, nextStepAt;
        private RectTransform rect;
        private Vector2 applied;
        private readonly System.Random random = new System.Random();

        /// <summary>흔들림이 남아 있는지.</summary>
        public bool IsShaking => remaining > 0f;

        public static PlateStepHudShake Attach(GameObject root, GameFlow flow, float seconds, float maxOffsetPixels)
        {
            if (root == null) return null;
            var shake = root.GetComponent<PlateStepHudShake>();
            if (shake == null) shake = root.AddComponent<PlateStepHudShake>();
            shake.flow = flow;
            shake.duration = seconds;
            shake.maxOffset = maxOffsetPixels;
            return shake;
        }

        private void Awake() => rect = (RectTransform)transform;

        private void Start()
        {
            plates = FindFirstObjectByType<InspectorObservationMap>(FindObjectsInactive.Include);
            if (plates != null) plates.PlateStepped += OnPlateStepped;
        }

        private void OnDestroy()
        {
            if (plates != null) plates.PlateStepped -= OnPlateStepped;
        }

        private void OnDisable()
        {
            remaining = 0f;
            Move(Vector2.zero);
        }

        private void OnPlateStepped(Vector2 at)
        {
            if (duration > 0f && maxOffset > 0f) remaining = duration;
        }

        private void LateUpdate()
        {
            if (remaining > 0f && flow != null && !flow.IsPlaying)
            {
                if (flow.State != GameState.Pause) remaining = 0f;
                Move(Vector2.zero);
                return;
            }

            remaining = Mathf.Max(0f, remaining - Time.deltaTime);
            if (remaining <= 0f)
            {
                Move(Vector2.zero);
                return;
            }

            if (Time.unscaledTime < nextStepAt) return;
            nextStepAt = Time.unscaledTime + StepSeconds;
            // 처음이 가장 세고 점점 약해진다. 픽셀 그림이 번지지 않게 정수 픽셀로 옮긴다.
            var limit = Mathf.Max(1, Mathf.RoundToInt(maxOffset * (remaining / duration)));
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
