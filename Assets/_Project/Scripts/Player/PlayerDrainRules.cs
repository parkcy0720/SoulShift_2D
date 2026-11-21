namespace SoulShift.Player
{
    /// <summary>
    /// 붕괴·영혼 제한 시간의 소모 속도 규칙(#553, AD-MP07). 화면·Scene 없이 시험할 수 있게 상태 없는 함수로 분리했다.
    /// 최종 보스(영혼 사냥꾼) 전투 내내 4개 맵 모두에서 육체 붕괴와 영혼 제한 시간이 1.1배 빠르게 줄어든다(2026-11-20 확정).
    /// 시간을 깎는 배율이라 기본 60초 영혼은 54초 고정이 아니라 60 ÷ 1.1 ≈ 54.5초에 소모된다.
    /// </summary>
    public static class PlayerDrainRules
    {
        /// <summary>평소 소모 속도.</summary>
        public const float NormalMultiplier = 1f;

        /// <summary>최종 보스전 중 소모 속도.</summary>
        public const float FinalBossFightMultiplier = 1.1f;

        /// <summary>음수·NaN은 0(정지)으로 자른다.</summary>
        public static float Sanitize(float multiplier)
        {
            return float.IsNaN(multiplier) || multiplier < 0f ? 0f : multiplier;
        }

        /// <summary>한 프레임에 줄어드는 양. 일시정지(deltaTime 0)에서는 0이다.</summary>
        public static float Drain(float deltaSeconds, float multiplier)
        {
            return deltaSeconds * Sanitize(multiplier);
        }

        /// <summary>배율이 일정할 때 limitSeconds가 모두 소모되기까지 걸리는 실제 시간(초). 배율 0이면 끝나지 않는다.</summary>
        public static float SecondsUntilEmpty(float limitSeconds, float multiplier)
        {
            var m = Sanitize(multiplier);
            return m <= 0f ? float.PositiveInfinity : limitSeconds / m;
        }
    }
}
