namespace SoulShift.WaveEvent
{
    /// <summary>보스 처치에 따른 웨이브 발동 결과.</summary>
    public readonly struct WaveTrigger
    {
        public readonly bool StartsWave;
        public readonly bool WithElite;

        public WaveTrigger(bool startsWave, bool withElite)
        {
            StartsWave = startsWave;
            WithElite = withElite;
        }

        public static readonly WaveTrigger None = new WaveTrigger(false, false);
    }

    /// <summary>웨이브 이벤트의 순수 규칙(#629). Unity 객체 없이 시험한다.</summary>
    public static class WaveEventRules
    {
        /// <summary>
        /// 보스 처치 번호(BossDefinition.SpawnIndex: 0 첫 중간보스, 1 두 번째, 최종 보스는 isFinal)로 발동을 정한다.
        /// 0 → 웨이브, 1 → 웨이브 + 엘리트, 최종 보스와 그 밖의 번호 → 없음.
        /// </summary>
        public static WaveTrigger GetTrigger(int bossSpawnIndex, bool isFinal)
        {
            if (isFinal) return WaveTrigger.None;
            if (bossSpawnIndex == 0) return new WaveTrigger(true, false);
            if (bossSpawnIndex == 1) return new WaveTrigger(true, true);
            return WaveTrigger.None;
        }

        /// <summary>
        /// 이번에 만든 적을 엘리트로 만들지 정한다. roll01은 0 이상 1 미만 난수.
        /// maxElites가 0이면 제한 없음. 확률이 0이면 절대, 1이면 상한까지 항상.
        /// </summary>
        public static bool ShouldBeElite(bool eliteActive, float chance, float roll01, int eliteSoFar, int maxElites)
        {
            if (!eliteActive || chance <= 0f) return false;
            if (maxElites > 0 && eliteSoFar >= maxElites) return false;
            return roll01 < chance;
        }
    }
}
