namespace SoulShift.Player
{
    /// <summary>
    /// 붕괴·영혼 제한 시간의 소모 속도 규칙(#553, AD-MP07). 화면·Scene 없이 시험할 수 있게 상태 없는 함수로 분리했다.
    /// 2026-12-03 개정(AD-Q52, #687): #553의 1.1배 소모는 폐기했다. 영혼 사냥꾼 전투에서는 몸 붕괴 100→0이 30초에 끝나고
    /// 영혼 제한 시간(30초)은 그대로다. 사냥꾼 전투 여부는 B의 BossArrivalSequence가 정하던 기존 신호(DrainSpeedMultiplier &gt; 1)를 읽는다.
    /// </summary>
    public static class PlayerDrainRules
    {
        /// <summary>평소 소모 속도.</summary>
        public const float NormalMultiplier = 1f;

        /// <summary>사냥꾼 전투 표지 값. 보스 쪽(B)이 이 값을 넣으면 IsHunterFight가 된다. 소모 속도로는 쓰지 않는다.</summary>
        public const float FinalBossFightMultiplier = 1.1f;

        /// <summary>사냥꾼 전투 중 붕괴 100→0 시간 기본값(초, AD-Q52). CollapseSystem Inspector에서 바꾼다.</summary>
        public const float DefaultHunterFightCollapseSeconds = 30f;

        /// <summary>배율이 평소(1)보다 크면 사냥꾼 전투 중이다.</summary>
        public static bool IsHunterFight(float multiplier)
        {
            return Sanitize(multiplier) > NormalMultiplier;
        }

        /// <summary>붕괴 100→0 시간. 사냥꾼 전투일 때만 전투용 값을 쓰고 1초 이상으로 자른다.</summary>
        public static float CollapseSeconds(float normalSeconds, float hunterFightSeconds, bool hunterFight)
        {
            var seconds = hunterFight ? hunterFightSeconds : normalSeconds;
            return float.IsNaN(seconds) ? 1f : System.Math.Max(1f, seconds);
        }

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
