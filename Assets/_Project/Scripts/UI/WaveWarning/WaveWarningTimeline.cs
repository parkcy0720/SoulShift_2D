using UnityEngine;

namespace SoulShift.UI
{
    /// <summary>
    /// 웨이브 경고(#681)의 시간에 따른 밝기. 화면·Scene 없이 시험할 수 있게 상태 없는 함수로 둔다.
    /// 띠는 짧게 나타났다가 끝에서 사라지고, 글자는 그 위에서 깜빡인다. 모든 시간은 초이며 값은 시험값이다.
    /// </summary>
    public static class WaveWarningTimeline
    {
        /// <summary>띠(배경)의 밝기 0~1. fadeIn 동안 나타나고 마지막 fadeOut 동안 사라진다. 범위 밖이면 0.</summary>
        public static float BandAlpha(float elapsed, float duration, float fadeIn, float fadeOut)
        {
            if (float.IsNaN(elapsed) || !(duration > 0f) || elapsed < 0f || elapsed >= duration) return 0f;
            var rise = fadeIn > 0f ? Mathf.Clamp01(elapsed / fadeIn) : 1f;
            var fall = fadeOut > 0f ? Mathf.Clamp01((duration - elapsed) / fadeOut) : 1f;
            return Mathf.Min(rise, fall);
        }

        /// <summary>
        /// 글자의 밝기 0~1. 한 주기의 앞 절반은 완전히 밝고 뒤 절반은 dimAlpha로 어두워져 깜빡인다. 띠 밝기를 곱한다.
        /// 주기가 0 이하면 깜빡이지 않는다.
        /// </summary>
        public static float TextAlpha(float elapsed, float duration, float fadeIn, float fadeOut, float blinkPeriod, float dimAlpha)
        {
            var band = BandAlpha(elapsed, duration, fadeIn, fadeOut);
            if (band <= 0f || !(blinkPeriod > 0f)) return band;
            var phase = Mathf.Repeat(elapsed, blinkPeriod) / blinkPeriod;
            return band * (phase < 0.5f ? 1f : Mathf.Clamp01(dimAlpha));
        }
    }
}
