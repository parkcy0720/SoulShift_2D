namespace SoulShift.Enemies
{
    /// <summary>
    /// 적이 쓸 스킬 레벨 규칙(FR-S11): 시작 1레벨, 1차 중간 보스 등장 이후 2레벨, 2차 중간 보스 등장 이후 3레벨, 최대 3.
    /// 등장 시각은 호출하는 쪽이 RunClock의 보스 시각(0번·1번)을 넘겨 주므로 5:00·10:00을 코드에 박지 않는다.
    /// 보스 처치 여부와 최종 보스(2번)는 레벨에 영향을 주지 않는다. 상태를 저장하지 않으므로 새 런에서 경과 시간이 0이 되면 1을 준다.
    /// 등장 판정은 RunClock과 같은 기준(경과 시간 ≥ 등장 시각)이다.
    /// </summary>
    public static class EnemySkillLevelRule
    {
        public const int MinLevel = 1;
        public const int MaxLevel = 3;

        public static int Compute(float elapsedSeconds, float firstBossTime, float secondBossTime)
        {
            // 음수·NaN 경과 시간은 시작 상태로 본다.
            if (!(elapsedSeconds >= 0f))
            {
                return MinLevel;
            }

            var level = MinLevel;
            if (elapsedSeconds >= firstBossTime) level++;
            if (elapsedSeconds >= secondBossTime) level++;
            return level > MaxLevel ? MaxLevel : level;
        }
    }
}
