using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>적이 대상에게 접근하는 경로의 모양. AD-Q10 임시안(제안, 팀 합의 대기) — 데이터로 고른다.</summary>
    public enum EnemyChaseStyle
    {
        /// <summary>대상을 향해 직선으로 이동한다(기존 동작, 기본값).</summary>
        Straight = 0,

        /// <summary>적마다 고정된 우회 각도로 곡선 접근하고, 수렴 거리 안에서는 직선으로 모인다.</summary>
        Detour = 1
    }

    /// <summary>추적 이동 방향 계산. 상태를 갖지 않아 EditMode에서 그대로 검증할 수 있다.</summary>
    public static class EnemyChaseMath
    {
        /// <summary>우회 각도 상한(도). 이 이상이면 대상에 가까워지지 못할 수 있어 항상 이 값 아래로 자른다.</summary>
        public const float MaxDetourAngle = 80f;

        /// <summary>안정적인 시드(예: 인스턴스 ID)에서 부호가 있는 우회 각도(도)를 만든다. 같은 시드는 항상 같은 각도.</summary>
        public static float AngleFromSeed(int seed, float minAngle, float maxAngle)
        {
            var lo = Mathf.Clamp(Mathf.Min(minAngle, maxAngle), 0f, MaxDetourAngle);
            var hi = Mathf.Clamp(Mathf.Max(minAngle, maxAngle), 0f, MaxDetourAngle);
            var h = Hash((uint)seed);
            var t = (h & 0xFFFFu) / 65535f;
            var sign = (h & 0x10000u) != 0u ? 1f : -1f;
            return sign * Mathf.Lerp(lo, hi, t);
        }

        /// <summary>
        /// 이동 방향(단위 벡터)을 돌려준다. offset이 0이면 Vector2.zero.
        /// 거리가 convergeDistance 이내면 직선, 그 바깥은 거리에 따라 fixedAngle까지 서서히 휜다.
        /// </summary>
        public static Vector2 Direction(Vector2 offset, EnemyChaseStyle style, float fixedAngle,
            float convergeDistance, float attackRange)
        {
            var distance = offset.magnitude;
            if (distance <= Mathf.Epsilon)
            {
                return Vector2.zero;
            }

            var straight = offset / distance;
            if (style == EnemyChaseStyle.Straight)
            {
                return straight;
            }

            var converge = Mathf.Max(convergeDistance, attackRange, 0.01f);
            if (distance <= converge)
            {
                return straight;
            }

            var weight = Mathf.Clamp01((distance - converge) / converge);
            var angle = Mathf.Clamp(fixedAngle, -MaxDetourAngle, MaxDetourAngle) * weight * Mathf.Deg2Rad;
            var cos = Mathf.Cos(angle);
            var sin = Mathf.Sin(angle);
            return new Vector2(straight.x * cos - straight.y * sin, straight.x * sin + straight.y * cos);
        }

        private static uint Hash(uint x)
        {
            x ^= x >> 16; x *= 0x7feb352dU;
            x ^= x >> 15; x *= 0x846ca68bU;
            x ^= x >> 16;
            return x;
        }
    }
}
