namespace SoulShift.Bosses
{
    /// <summary>
    /// 영혼 사냥꾼 이동 입력 반전(#555, AD-BS04·AD-Q25)의 순수 정책. 시험값은 플레이테스트 후 조정하므로 상수가 아니라 이 함수들을 거친다.
    /// 범위 판정은 <see cref="BossGroundSlamMath.IsInside"/>(중심에서 반경 안, 경계 포함)를 그대로 쓴다.
    /// </summary>
    public static class BossInputReversalPolicy
    {
        /// <summary>시험값(AD-Q25): 범위 반경(유닛).</summary>
        public const float DefaultRadius = 2f;

        /// <summary>시험값(AD-Q25): 위치 고정 후 예고 시간(초).</summary>
        public const float DefaultTelegraphSeconds = 1f;

        /// <summary>시험값(AD-Q25): 같은 보스의 이 패턴 최소 재사용 간격(초).</summary>
        public const float DefaultMinReuseSeconds = 10f;

        /// <summary>시험값(AD-BS04): 반전 지속(초).</summary>
        public const float DefaultReverseSeconds = 3f;

        /// <summary>
        /// 이 패턴을 지금 쓸 수 있는가. 한 번도 쓰지 않았으면(lastActivatedTime이 NaN·음의 무한대) 쓸 수 있고,
        /// 마지막 발동 뒤 minReuseSeconds가 지나야 다시 쓸 수 있다(경계 포함).
        /// </summary>
        public static bool IsReuseReady(float lastActivatedTime, float now, float minReuseSeconds)
        {
            if (float.IsNaN(lastActivatedTime) || float.IsNegativeInfinity(lastActivatedTime)) return true;
            return now - lastActivatedTime >= minReuseSeconds;
        }
    }
}
