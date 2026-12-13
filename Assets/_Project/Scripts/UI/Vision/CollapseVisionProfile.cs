using UnityEngine;

namespace SoulShift.UI
{
    /// <summary>
    /// 붕괴 수치에 따라 연속적인 시야 반경을 계산한다.
    /// 반경은 그라데이션의 절반 어두운 지점이다. 그 앞뒤로 경계 폭의 절반씩 걸쳐 어두워진다.
    /// 붕괴 50·30·10의 반경은 10.5·7.5·5.25이다(#376, 2026-12-12). 카메라 1.5배(#632) 전 값 7·5·3.5의 1.5배라 1080p에서 변경 전과 같은 화면 비율이 된다. 완전 암전 시작 값은 임시값이다(TBD-08).
    /// </summary>
    public static class CollapseVisionProfile
    {
        /// <summary>이 값 이하에서는 화면 전체가 검다. 반경 추종 지연을 넘겨 붕괴 0 전에 암전이 끝나도록 0보다 크게 둔다.</summary>
        public const float BlackoutCollapseValue = 1f;

        /// <summary>시야 값 50·30·10의 반경(월드 유닛). 카메라 1.5배(#632) 전 값 7·5·3.5의 1.5배다(#376).</summary>
        public const float Radius50 = 10.5f, Radius30 = 7.5f, Radius10 = 5.25f;

        /// <param name="fullScreenRadius">붕괴 100의 반경. <see cref="FullScreenRadius"/>로 구한다.</param>
        /// <param name="edgeSoftness">그라데이션 전체 폭(월드 유닛). 완전 암전 반경을 구하는 데 쓴다.</param>
        public static float EvaluateRadius(float collapseValue, float fullScreenRadius, float edgeSoftness)
        {
            var value = Mathf.Clamp(collapseValue, 0f, 100f);

            if (value > 50f)
            {
                // 화면이 아주 작아도 시야가 붕괴에 따라 넓어지는 일이 없게 다음 구간 값을 하한으로 둔다.
                return Mathf.Lerp(Radius50, Mathf.Max(fullScreenRadius, Radius50), (value - 50f) / 50f);
            }

            if (value > 30f)
            {
                return Mathf.Lerp(Radius30, Radius50, (value - 30f) / 20f);
            }

            if (value > 10f)
            {
                return Mathf.Lerp(Radius10, Radius30, (value - 10f) / 20f);
            }

            // 그라데이션 바깥 끝이 플레이어 위치(거리 0)까지 들어오면 화면 전체가 검다.
            var blackoutRadius = -edgeSoftness * 0.5f;
            return Mathf.Lerp(blackoutRadius, Radius10,
                Mathf.InverseLerp(BlackoutCollapseValue, 10f, value));
        }

        /// <summary>
        /// 영혼 남은 시간을 <see cref="EvaluateRadius"/>에 넣을 시야 값(0~100)으로 바꾼다(#757).
        /// 남은 시간이 shrinkStartSeconds(초 기준, 기본 20초) 이상이면 100(전체 화면)이고, 그 아래에서 0초까지 100→0으로 줄어든다.
        /// 그래서 지금 곡선 모양이 마지막 shrinkStartSeconds 안에 그대로 들어간다(20초 기준 10초에 반경 7, 6초에 5, 2초에 3.5, 0.2초에 암전).
        /// 제한 시간이 shrinkStartSeconds보다 짧으면 제한 시간 전체에 걸쳐 줄어든다. 제한 시간이 없으면 100이다.
        /// </summary>
        public static float SoulVisionValue(float remainingSeconds, float limitSeconds, float shrinkStartSeconds)
        {
            if (limitSeconds <= 0f) return 100f;
            var start = Mathf.Min(Mathf.Max(shrinkStartSeconds, 0.01f), limitSeconds);
            return Mathf.Clamp(remainingSeconds / start * 100f, 0f, 100f);
        }

        /// <summary>
        /// 몸 전환 페이드의 어둡기(0~1). riseSeconds 동안 어두워졌다가 fallSeconds 동안 밝아진다.
        /// </summary>
        public static float TransitionFade(float elapsed, float riseSeconds, float fallSeconds)
        {
            if (elapsed < 0f) return 0f;
            if (elapsed < riseSeconds) return elapsed / riseSeconds;
            if (fallSeconds <= 0f) return 0f;
            return Mathf.Clamp01(1f - (elapsed - riseSeconds) / fallSeconds);
        }

        /// <summary>
        /// 자발 이탈 페이드에서 좁은 시야를 풀어도 되는지 판단한다.
        /// 어둡기(<see cref="TransitionFade"/>)를 계산한 때와 같은 elapsed를 넘겨야
        /// 아직 완전히 어둡지 않은 프레임에 가장자리가 먼저 드러나지 않는다.
        /// </summary>
        public static bool IsPastFadePeak(float shownElapsed, float riseSeconds) => shownElapsed > riseSeconds;

        /// <summary>
        /// 화면 어디도 어두워지지 않는 가장 작은 반경(월드 유닛).
        /// 플레이어에서 가장 먼 화면 모서리까지의 거리에 경계 폭의 절반을 더한다.
        /// 맵 끝에서 카메라가 멈추면 플레이어가 화면 중앙에서 벗어나므로 중심 위치로 계산한다.
        /// </summary>
        /// <param name="viewportCenter">플레이어의 뷰포트 좌표(0~1).</param>
        /// <param name="aspect">화면 가로÷세로.</param>
        /// <param name="screenHeight">화면 세로 길이(월드 유닛).</param>
        /// <param name="edgeSoftness">그라데이션 전체 폭(월드 유닛).</param>
        public static float FullScreenRadius(Vector2 viewportCenter, float aspect, float screenHeight, float edgeSoftness)
        {
            var farthestX = Mathf.Max(Mathf.Abs(viewportCenter.x), Mathf.Abs(1f - viewportCenter.x)) * aspect * screenHeight;
            var farthestY = Mathf.Max(Mathf.Abs(viewportCenter.y), Mathf.Abs(1f - viewportCenter.y)) * screenHeight;
            return Mathf.Sqrt(farthestX * farthestX + farthestY * farthestY) + edgeSoftness * 0.5f;
        }

        /// <summary>
        /// 같은 육체 안에서 전체 화면 반경이 커지지 않게 한다. 맵 끝에서 카메라가 멈춰 플레이어가 화면 중앙에서 벗어나면
        /// 가장 먼 모서리가 멀어져 계산값이 커지는데, 그만큼 시야가 넓어지면 붕괴가 줄어드는 느낌과 어긋난다.
        /// limit에 지금까지의 가장 작은 값을 기억하고, 새 육체·새 런에서는 호출하는 쪽이 float.MaxValue로 되돌린다.
        /// </summary>
        public static float LimitFullScreenRadius(float candidate, ref float limit)
        {
            limit = Mathf.Min(candidate, limit);
            return limit;
        }
    }
}
