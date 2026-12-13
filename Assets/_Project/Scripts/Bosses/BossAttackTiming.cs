namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 공격 모션의 시간 계산(순수 함수). 타격 프레임은 0부터 센 번호이며 그 프레임이 시작되는 시각에 피해를 준다.
    /// 시트 값(프레임 수·FPS·타격 번호)은 A의 README 기준이다: 집행관 12FPS, 감찰관 16FPS, 모두 8프레임·타격 4번.
    /// </summary>
    public static class BossAttackTiming
    {
        /// <summary>공격을 시작한 뒤 frame번 프레임이 시작되는 시각(초). fps가 0 이하이거나 frame이 음수면 0.</summary>
        public static float FrameStartTime(int frame, float fps)
        {
            return fps <= 0f || frame <= 0 ? 0f : frame / fps;
        }

        /// <summary>클립 전체 길이(초). 마지막 프레임이 끝날 때까지다.</summary>
        public static float ClipDuration(int frameCount, float fps)
        {
            return fps <= 0f || frameCount <= 0 ? 0f : frameCount / fps;
        }

        /// <summary>경과 시간이 타격 시각에 도달했는지. 부동소수 오차 때문에 한 프레임 놓치지 않도록 작은 허용을 둔다.</summary>
        public static bool IsHitDue(float elapsed, float hitTime)
        {
            return elapsed + 1e-5f >= hitTime;
        }

        /// <summary>
        /// 타격 순간에 피해를 줄 수 있는지. 사망·비활성·일시정지(timeScale 0)이면 주지 않는다.
        /// </summary>
        public static bool CanDealHit(bool alive, bool componentEnabled, float timeScale)
        {
            return alive && componentEnabled && timeScale > 0f;
        }
    }
}
