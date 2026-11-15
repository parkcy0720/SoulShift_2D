using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 분신 소환(#361, 제안, 팀 합의 대기)의 배치·돌진 방향 순수 계산(유니티 객체 없음).
    /// 분신은 보스가 플레이어를 보는 방향(forward)을 기준으로 양옆에 놓인다. 수치는 모두 임시값(TBD)이다.
    /// </summary>
    public static class BossShadowClonePlacement
    {
        public const int MinCount = 1;
        public const int MaxCount = 6;

        /// <summary>
        /// 보스 기준 분신 위치 오프셋. 2기면 forward에서 +sideAngle / -sideAngle(양옆) 방향으로 distance만큼 떨어진다.
        /// 3기 이상이면 +sideAngle에서 -sideAngle까지 같은 간격으로 퍼진다. 1기는 +sideAngle 쪽이다.
        /// forward가 0이면 오른쪽(+x)을 기준으로 한다. 개수는 1~6으로 자른다.
        /// </summary>
        public static Vector2[] Offsets(Vector2 forward, int count, float distance, float sideAngleDegrees)
        {
            count = Mathf.Clamp(count, MinCount, MaxCount);
            var basis = forward.sqrMagnitude < 0.0001f ? Vector2.right : forward.normalized;
            var offsets = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                var t = count == 1 ? 0f : i / (float)(count - 1);
                var angle = Mathf.Lerp(sideAngleDegrees, -sideAngleDegrees, t);
                offsets[i] = Rotate(basis, angle) * Mathf.Max(0f, distance);
            }

            return offsets;
        }

        /// <summary>분신 월드 위치 = 보스 위치 + 오프셋.</summary>
        public static Vector2[] Positions(Vector2 bossPosition, Vector2 forward, int count, float distance, float sideAngleDegrees)
        {
            var offsets = Offsets(forward, count, distance, sideAngleDegrees);
            for (int i = 0; i < offsets.Length; i++)
            {
                offsets[i] += bossPosition;
            }

            return offsets;
        }

        /// <summary>분신 → 목표 방향(정규화). 거의 같은 위치면 fallback(0이면 +x).</summary>
        public static Vector2 DashDirection(Vector2 from, Vector2 target, Vector2 fallback)
        {
            var delta = target - from;
            if (delta.sqrMagnitude >= 0.0001f)
            {
                return delta.normalized;
            }

            return fallback.sqrMagnitude < 0.0001f ? Vector2.right : fallback.normalized;
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            var rad = degrees * Mathf.Deg2Rad;
            var cos = Mathf.Cos(rad);
            var sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }
    }
}
