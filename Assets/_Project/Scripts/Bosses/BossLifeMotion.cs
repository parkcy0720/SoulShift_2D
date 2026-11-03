namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 3종 공통 피격·사망·처치 자세·등장 클립의 이름과 시트 규격, 연출 시간 규칙(순수 함수 포함).
    /// 값은 A의 README·manifest 기준이다: 피격 6프레임 18FPS, 사망 14프레임 12FPS(마지막 칸 유지), 등장 12프레임 12FPS.
    /// 빌더(클립 생성)·컴포넌트·테스트가 같은 값을 쓰도록 한 곳에 둔다.
    /// </summary>
    public static class BossLifeMotion
    {
        public const string HitPrefix = "Hit_";
        public const string DeathPrefix = "Death_";   // EnemyAnimator2D가 사망 때 재생하는 이름과 같다
        public const string CorpsePrefix = "Corpse_";  // 사망 클립이 끝나면 EnemyAnimator2D가 넘어가는 이름(처치 자세)
        public const string EntrancePrefix = "Entrance_";

        public const int HitFrames = 6;
        public const float HitFps = 18f;
        public const int DeathFrames = 14;
        public const float DeathFps = 12f;
        public const int EntranceFrames = 12;
        public const float EntranceFps = 12f;

        /// <summary>피격 모션을 다시 시작할 수 있는 최소 간격(초). 연속 피격으로 깜빡이지 않게 한다(임시, TBD).</summary>
        public const float MinHitInterval = 0.3f;

        /// <summary>사망 클립이 끝난 뒤 마지막 자세를 보여 주는 시간(초, 임시 TBD). 이 뒤에 본체를 정리하고 클리어를 알린다.</summary>
        public const float DeathHoldSeconds = 0.5f;

        public static float HitDuration => HitFrames / HitFps;
        public static float DeathClipDuration => DeathFrames / DeathFps;
        public static float EntranceDuration => EntranceFrames / EntranceFps;

        /// <summary>
        /// 피격 모션을 지금 재생할지. 살아 있고, 다른 일회성 모션(공격·패턴·직전 피격)이 재생 중이 아니며,
        /// 마지막 피격 모션 시작 뒤 최소 간격이 지났을 때만 재생한다(우선순위: 사망 &gt; 패턴·공격 &gt; 피격 &gt; 이동·대기).
        /// sinceLastPlay가 음수(한 번도 재생 안 함)이면 간격 조건은 통과한다.
        /// </summary>
        public static bool ShouldPlayHit(bool alive, bool otherMotionPlaying, float sinceLastPlay, float minInterval)
        {
            if (!alive || otherMotionPlaying)
            {
                return false;
            }

            return sinceLastPlay < 0f || sinceLastPlay >= minInterval;
        }

        /// <summary>사망 시작부터 본체 정리·클리어 알림까지의 시간 = 사망 클립 길이 + 마지막 자세 유지 시간.</summary>
        public static float DeathPresentationDuration(float clipSeconds, float holdSeconds)
        {
            return (clipSeconds > 0f ? clipSeconds : 0f) + (holdSeconds > 0f ? holdSeconds : 0f);
        }
    }
}
