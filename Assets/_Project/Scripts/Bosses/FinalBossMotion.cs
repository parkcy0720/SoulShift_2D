namespace SoulShift.Bosses
{
    /// <summary>
    /// 최종 보스 패턴 몸체 클립의 상태 이름·프레임 구간·속도. 에디터 빌더(클립 생성)와 컨트롤러(재생 시간)가 같은 값을 쓰도록 한 곳에 둔다.
    /// 프레임 번호와 구간은 A의 FinalBossPatterns_v1 README 기준이고 FPS는 시트 manifest 값(몸체 돌진 12·방사형/충격파 16)이다.
    /// 예고·돌진 중의 클립은 자체 길이로 패턴 시간을 늘리지 않는다(시간은 기존 코드 값 그대로).
    /// </summary>
    public static class FinalBossMotion
    {
        public readonly struct Clip
        {
            public Clip(string statePrefix, string sheet, int startFrame, int frameCount, float fps, bool loop)
            {
                StatePrefix = statePrefix;
                Sheet = sheet;
                StartFrame = startFrame;
                FrameCount = frameCount;
                Fps = fps;
                Loop = loop;
            }

            /// <summary>Animator 상태 이름 접두어(뒤에 방향 이름이 붙는다).</summary>
            public string StatePrefix { get; }

            /// <summary>몸체 시트 이름(hunter_{Sheet}_8dir.png의 {Sheet}).</summary>
            public string Sheet { get; }

            public int StartFrame { get; }
            public int FrameCount { get; }
            public float Fps { get; }
            public bool Loop { get; }
            public float Duration => FrameCount / Fps;
        }

        // 돌진: 예고(1~2번, 마지막 그림 유지) → 돌진 중(4~5번 반복) → 끝(6~7번 회복). 3번(시작 동작)은 쓰지 않는다(TBD).
        // 예고 클립 속도 4FPS는 임시값(TBD): 1번 0.25초 후 2번을 예고가 끝날 때까지 유지한다.
        public static readonly Clip ChargeWindup = new Clip("ChargeWindup_", "charge", 1, 2, 4f, false);
        public static readonly Clip ChargeRun = new Clip("ChargeRun_", "charge", 4, 2, 12f, true);
        public static readonly Clip ChargeRecover = new Clip("ChargeRecover_", "charge", 6, 2, 12f, false);

        // 방사형: Active 시작에 3번부터 7번까지 한 번.
        public static readonly Clip RadialCast = new Clip("RadialCast_", "radial", 3, 5, 16f, false);

        // 바닥 충격파: 예고 중 1~3번(마지막 그림 유지) → Active 시작에 4번부터 7번까지 한 번.
        public static readonly Clip ShockwaveWindup = new Clip("ShockwaveWindup_", "shockwave", 1, 3, 16f, false);
        public static readonly Clip ShockwaveStrike = new Clip("ShockwaveStrike_", "shockwave", 4, 4, 16f, false);

        public static readonly Clip[] All =
        {
            ChargeWindup, ChargeRun, ChargeRecover, RadialCast, ShockwaveWindup, ShockwaveStrike,
        };

        /// <summary>FX 시트(칸 8개, 20 FPS) 중 cast FX는 2번부터, 충격파 FX는 0번부터 재생한다.</summary>
        public const int RadialCastFxStartFrame = 2;
        public const int ShockwaveFxStartFrame = 0;
        public const float FxFps = 20f;
    }
}
