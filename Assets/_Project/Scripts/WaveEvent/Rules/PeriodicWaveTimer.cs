namespace SoulShift.WaveEvent
{
    /// <summary>
    /// 주기 웨이브 타이머(#680). 재생 중(WaveEventRunner와 같은 게이트)인 시간만 흐르고, interval초가 찰 때마다 시작 시점을 알려 준다.
    /// 겹침 규칙: 시작 시점에 다른 웨이브가 진행 중이면 그 회차는 건너뛴다(미루지 않는다). 시각은 60, 120, 180… 으로 고정이라 가장 단순하다.
    /// </summary>
    public sealed class PeriodicWaveTimer
    {
        private float elapsed;

        /// <summary>마지막 시작/건너뜀 이후 흐른 시간.</summary>
        public float Elapsed => elapsed;

        /// <summary>건너뛴 회차 수(시험·진단용).</summary>
        public int SkippedCount { get; private set; }

        public void Reset()
        {
            elapsed = 0f;
            SkippedCount = 0;
        }

        /// <summary>
        /// 시간을 흘린다. 반환값이 true면 지금 웨이브를 시작해야 한다. isPlaying이 false면 시간이 흐르지 않는다.
        /// 큰 deltaTime이 한 번에 여러 주기를 넘겨도 시작은 최대 한 번이고 나머지는 건너뜀으로 센다.
        /// </summary>
        public bool Tick(float deltaTime, bool isPlaying, bool enabled, float interval, bool waveActive)
        {
            if (!enabled || !isPlaying || deltaTime <= 0f || interval <= 0f)
            {
                return false;
            }

            elapsed += deltaTime;
            if (elapsed < interval)
            {
                return false;
            }

            var cycles = (int)(elapsed / interval);
            elapsed -= cycles * interval;
            if (waveActive)
            {
                SkippedCount += cycles;
                return false;
            }

            SkippedCount += cycles - 1;
            return true;
        }
    }
}
