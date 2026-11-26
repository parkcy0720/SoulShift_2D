using System;

namespace SoulShift.HunterMapChange
{
    /// <summary>
    /// 맵 확산 연출(#552)의 계산만 모은 순수 규칙. 진행도는 <see cref="HunterMapChangeRules.SpreadProgress"/>를 그대로 쓰므로
    /// 승인된 확산 시간(1.5초)은 바뀌지 않는다.
    /// </summary>
    public static class HunterMapSpreadRules
    {
        /// <summary>화면 안을 덮는 데 쓰는 진행도 비율. 나머지 구간에서 화면 밖 전투 영역까지 마저 덮는다.</summary>
        public const float OnScreenPortion = 0.75f;

        /// <summary>연출 중 한 프레임에 흐를 수 있는 최대 시간(초).</summary>
        public const float MaxCinematicStep = 0.05f;

        /// <summary>
        /// 연출에 더할 프레임 시간. 맵을 만드느라 길어진 프레임(용암은 수백 ms)이 확산 앞부분을 건너뛰지 않게 상한을 둔다.
        /// </summary>
        public static float CinematicStep(float frameSeconds) => Math.Min(frameSeconds, MaxCinematicStep);

        /// <summary>경계 반지름: 보스 발밑에서 시작해 점점 빨라지며 화면 끝(viewRadius)에 닿고, 마지막에 farRadius까지 덮는다.</summary>
        public static float FrontRadius(float progress, float startRadius, float viewRadius, float farRadius)
        {
            var view = Math.Max(startRadius, viewRadius);
            var far = Math.Max(view, farRadius);
            if (!(progress > 0f)) return startRadius;
            if (progress >= 1f) return far;
            if (progress <= OnScreenPortion)
                return startRadius + (view - startRadius) * (float)Math.Pow(progress / OnScreenPortion, 1.5);
            return view + (far - view) * ((progress - OnScreenPortion) / (1f - OnScreenPortion));
        }

        /// <summary>한 칸이 뒤집힌 정도. 경계가 아직 안 왔으면 0, 경계가 band만큼 지나갔으면 1.</summary>
        public static float FlipProgress(float distance, float radius, float band) =>
            Math.Max(0f, Math.Min(1f, (radius - distance) / Math.Max(0.001f, band)));

        /// <summary>옛 맵 면의 폭(1→0). 앞 절반에서 접혀 사라진다.</summary>
        public static float OldFace(float flip) => flip < 0.5f ? (float)Math.Cos(Math.Max(0f, flip) * Math.PI) : 0f;

        /// <summary>새 맵 면의 폭(0→1). 뒤 절반에서 펼쳐진다.</summary>
        public static float NewFace(float flip) => flip > 0.5f ? (float)-Math.Cos(Math.Min(1f, flip) * Math.PI) : 0f;
    }
}
