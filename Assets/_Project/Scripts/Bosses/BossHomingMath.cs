using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>유도탄 살포(#357)의 순수 계산. 유도 방식은 회전 한계각(초당 최대 turnSpeed도)이라 급선회하지 못한다.</summary>
    public static class BossHomingMath
    {
        /// <summary>
        /// 현재 진행 방향을 toTarget 쪽으로 최대 turnSpeedDegrees × deltaTime만큼만 돌린 단위 방향.
        /// toTarget이 0이면(목표 위에 있음) 방향을 그대로 둔다. currentDirection이 0이면 toTarget을 쓴다.
        /// </summary>
        public static Vector2 Steer(Vector2 currentDirection, Vector2 toTarget, float turnSpeedDegrees, float deltaTime)
        {
            if (currentDirection.sqrMagnitude < 0.0001f)
            {
                return toTarget.sqrMagnitude < 0.0001f ? Vector2.right : toTarget.normalized;
            }

            if (toTarget.sqrMagnitude < 0.0001f)
            {
                return currentDirection.normalized;
            }

            float current = BossBeamMath.AngleDegrees(currentDirection);
            float target = BossBeamMath.AngleDegrees(toTarget);
            float next = BossBeamMath.RotateToward(current, target, Mathf.Max(0f, turnSpeedDegrees) * Mathf.Max(0f, deltaTime));
            return BossBeamMath.Direction(next);
        }

        /// <summary>centerDegrees를 가운데로 spreadDegrees 폭에 count개를 고르게 편 각도들. count 1이면 가운데 하나.</summary>
        public static List<float> FanAngles(int count, float spreadDegrees, float centerDegrees)
        {
            var result = new List<float>(Mathf.Max(0, count));
            if (count <= 0)
            {
                return result;
            }

            if (count == 1)
            {
                result.Add(centerDegrees);
                return result;
            }

            float spread = Mathf.Max(0f, spreadDegrees);
            float start = centerDegrees - spread * 0.5f;
            float step = spread / (count - 1);
            for (int i = 0; i < count; i++)
            {
                result.Add(start + step * i);
            }

            return result;
        }
    }
}
