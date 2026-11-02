using UnityEngine;

namespace SoulShift.UI
{
    /// <summary>
    /// 붕괴 수치에 따라 연속적인 시야 반경을 계산한다.
    /// </summary>
    public static class CollapseVisionProfile
    {
        public static float EvaluateRadius(float collapseValue)
        {
            var value = Mathf.Clamp(collapseValue, 0f, 100f);

            if (value > 50f)
            {
                return Mathf.Lerp(7f, 9f, (value - 50f) / 50f);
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
    }
}
