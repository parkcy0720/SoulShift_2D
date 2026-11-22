using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>
    /// 시체 소멸 직전 깜빡임 규칙(#562). 남은 수명만 입력으로 받는 순수 계산이라 시간이 멈추면 함께 멈춘다.
    /// 마지막 window초 동안 깜빡이고, 마지막 fastWindow초는 더 빠르다. 빈도가 바뀌어도 위상이 이어져 불투명도가 튀지 않는다.
    /// 불투명도는 100%에서 시작해 minOpacity까지 부드럽게 오르내린다.
    /// </summary>
    public static class CorpseExpiryBlink
    {
        public const float DefaultWindowSeconds = 2f;
        public const float DefaultFastSeconds = 1f;
        public const float DefaultSlowBlinksPerSecond = 2f;
        public const float DefaultFastBlinksPerSecond = 4f;
        public const float DefaultMinOpacity = 0.3f;

        /// <summary>남은 수명이 window 이상이면 1(깜빡임 없음). 값은 minOpacity~1이다.</summary>
        public static float Opacity(float remaining, float window, float fastWindow,
            float slowBlinksPerSecond, float fastBlinksPerSecond, float minOpacity)
        {
            if (window <= 0f || float.IsNaN(remaining) || remaining >= window) return 1f;
            minOpacity = Mathf.Clamp01(minOpacity);
            var elapsed = Mathf.Clamp(window - remaining, 0f, window);
            var fast = Mathf.Clamp(fastWindow, 0f, window);
            var slow = window - fast;
            var phase = elapsed <= slow
                ? slowBlinksPerSecond * elapsed
                : slowBlinksPerSecond * slow + fastBlinksPerSecond * (elapsed - slow);
            var wave = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * phase);
            return Mathf.Lerp(minOpacity, 1f, wave);
        }
    }
}
