using UnityEngine;

namespace SoulShift.UI
{
    /// <summary>
    /// 붕괴 수치에 따라 연속적인 시야 반경을 계산한다.
    /// 반경은 그라데이션의 절반 어두운 지점이다. 그 앞뒤로 경계 폭의 절반씩 걸쳐 어두워진다.
    /// 붕괴 50·30·10·0의 반경은 임시값이다(TBD-08).
    /// </summary>
    public static class CollapseVisionProfile
    {
        /// <param name="fullScreenRadius">붕괴 100의 반경. <see cref="FullScreenRadius"/>로 구한다.</param>
        public static float EvaluateRadius(float collapseValue, float fullScreenRadius)
        {
            var value = Mathf.Clamp(collapseValue, 0f, 100f);

            if (value > 50f)
            {
                // 화면이 아주 작아도 시야가 붕괴에 따라 넓어지는 일이 없게 다음 구간 값을 하한으로 둔다.
                return Mathf.Lerp(7f, Mathf.Max(fullScreenRadius, 7f), (value - 50f) / 50f);
            }

            if (value > 30f)
            {
                return Mathf.Lerp(5f, 7f, (value - 30f) / 20f);
            }

            if (value > 10f)
            {
                return Mathf.Lerp(3.5f, 5f, (value - 10f) / 20f);
            }

            return Mathf.Lerp(2.5f, 3.5f, value / 10f);
        }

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
