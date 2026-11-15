using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>추적 광선(#354)의 각도 계산. 순수 함수라 EditMode에서 확인한다. 각도는 도(degree), +X가 0도, 반시계 방향이 +다.</summary>
    public static class BossBeamMath
    {
        public static float AngleDegrees(Vector2 direction)
        {
            return direction.sqrMagnitude < 0.0001f ? 0f : Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }

        public static Vector2 Direction(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        /// <summary>current에서 target 쪽으로 최대 maxDelta(도, 0 이상)만큼만 돌린 각도. 항상 가까운 쪽(최대 180도)으로 돈다.</summary>
        public static float RotateToward(float current, float target, float maxDelta)
        {
            return Mathf.MoveTowardsAngle(current, target, Mathf.Max(0f, maxDelta));
        }

        /// <summary>두 각도의 차(−180~180).</summary>
        public static float Difference(float from, float to) => Mathf.DeltaAngle(from, to);

        /// <summary>
        /// 빔이 지나는 길이. 시작점에서 direction으로 limit까지 가되 playable(월드) 안에서만 간다.
        /// hasBounds가 false면 limit 그대로다. 시작점이 이미 밖이면 0이다.
        /// </summary>
        public static float Length(bool hasBounds, Rect playable, Vector2 start, Vector2 direction, float limit)
        {
            if (limit <= 0f)
            {
                return 0f;
            }

            return hasBounds ? BossHazardMath.MaxLengthInside(playable, start, direction, limit) : limit;
        }
    }
}
