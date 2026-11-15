using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 나선형 탄막(#360)의 각도 계산. 유니티 객체를 몰라 EditMode에서 그대로 시험한다.
    /// 각도는 도(degree), 0도 = +X, 반시계가 +. 팔(arm)이 여러 개면 360 ÷ 팔 수 간격으로 벌어진다.
    /// </summary>
    public static class BossSpiralMath
    {
        public const int MinArms = 1;
        public const int MaxArms = 8;

        /// <summary>팔 수를 허용 범위(1~8)로 맞춘다.</summary>
        public static int ClampArms(int arms) => Mathf.Clamp(arms, MinArms, MaxArms);

        /// <summary>
        /// volleyIndex번째 발사에서 armIndex번째 팔의 각도(도). 시작 각도에서 발사마다 stepDegrees씩 회전한다.
        /// clockwise면 각도가 줄어드는 방향(시계 방향)으로 돈다.
        /// </summary>
        public static float ArmAngle(float startDegrees, int volleyIndex, float stepDegrees, int armIndex, int armCount, bool clockwise)
        {
            int arms = ClampArms(armCount);
            float sign = clockwise ? -1f : 1f;
            return startDegrees + sign * stepDegrees * volleyIndex + armIndex * (360f / arms);
        }

        public static Vector2 Direction(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        /// <summary>시작 방향 벡터의 각도(도). 방향이 0이면 0.</summary>
        public static float AngleOf(Vector2 direction)
        {
            return direction.sqrMagnitude < 0.0001f ? 0f : Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }

        /// <summary>회전 속도(도/초) = 한 번에 도는 각도 ÷ 발사 간격. 간격이 0 이하면 0.</summary>
        public static float RotationSpeed(float stepDegrees, float intervalSeconds)
        {
            return intervalSeconds > 0f ? stepDegrees / intervalSeconds : 0f;
        }

        /// <summary>한 번의 패턴에서 쏘는 탄 수 = 발사 횟수 × 팔 수.</summary>
        public static int TotalShots(int volleyCount, int armCount) => Mathf.Max(0, volleyCount) * ClampArms(armCount);
    }
}
