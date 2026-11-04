namespace SoulShift.Bosses
{
    /// <summary>
    /// 먼지·돌진 보조 FX(BossCompletion_v1)의 시트 규격과 순수 계산. 값은 A의 manifest 기준이다:
    /// dash_launch/dash_brake는 6열×8행(행 = 방향 S,SW,W,NW,N,NE,E,SE, 이미 그 방향으로 그려져 있어 회전하지 않는다), 18 FPS, 중앙 피벗, 기준점은 발(anchor feet).
    /// 걸음 먼지는 6프레임 1행 18 FPS이며 실제 발이 닿는 위치에 한 번만 만든다.
    /// </summary>
    public static class BossDustFxMath
    {
        public const int Columns = 6;
        public const int Rows = 8;
        public const float Fps = 18f;

        /// <summary>집행관 등장 시트에서 무거운 걸음이 닿는 프레임(0부터, manifest wardenStepFrame). 등장 12FPS 기준.</summary>
        public const int WardenStepFrame = 7;

        /// <summary>방향 행의 첫 프레임이 평평한 배열(행 우선, 방향×열)에서 시작하는 위치. 방향은 0~7로 맞춘다(음수·8 이상은 순환).</summary>
        public static int RowStart(int direction)
        {
            var row = ((direction % Rows) + Rows) % Rows;
            return row * Columns;
        }

        /// <summary>등장 시작 후 걸음 먼지를 만들 시각(초). 프레임 번호 ÷ FPS.</summary>
        public static float StepTime(int frame, float entranceFps)
        {
            return entranceFps <= 0f || frame <= 0 ? 0f : frame / entranceFps;
        }

        /// <summary>
        /// 이벤트가 이번 갱신에서 처음 지나갔는지(한 번만 만들기 위한 판정). 경과 시간이 이벤트 시각에 도달했고 아직 만들지 않았을 때만 true.
        /// </summary>
        public static bool ShouldFire(bool alreadyFired, float elapsed, float eventTime)
        {
            return !alreadyFired && elapsed + 1e-5f >= eventTime;
        }
    }
}
