using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>영혼 폭탄(제안, 팀 합의 대기)의 배치·추격·폭발 판정 순수 계산(유니티 객체 없음). 수치는 모두 임시값(TBD)이다.</summary>
    public static class BossSoulBombMath
    {
        public const int MinCount = 1;
        public const int MaxCount = 6;

        /// <summary>
        /// 보스 기준 구체 위치. 보스를 중심으로 360도를 같은 간격으로 나눠 놓고(첫 구체는 forward에서 반 칸 비켜 시작),
        /// 반지름은 minRadius와 maxRadius를 번갈아 쓴다(한 줄로 겹치지 않게). 개수는 1~6으로 자른다.
        /// </summary>
        public static Vector2[] Positions(Vector2 bossPosition, Vector2 forward, int count, float minRadius, float maxRadius)
        {
            count = Mathf.Clamp(count, MinCount, MaxCount);
            var basis = forward.sqrMagnitude < 0.0001f ? Vector2.right : forward.normalized;
            float low = Mathf.Max(0f, Mathf.Min(minRadius, maxRadius));
            float high = Mathf.Max(0f, Mathf.Max(minRadius, maxRadius));
            float step = 360f / count;
            var result = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                float angle = step * 0.5f + step * i;
                float radius = i % 2 == 0 ? low : high;
                result[i] = bossPosition + Rotate(basis, angle) * radius;
            }

            return result;
        }

        /// <summary>
        /// 목표를 향해 한 걸음. stopDistance 안에서는 멈춘다(목표 위에서 떨리지 않게). 한 걸음이 남은 거리(stopDistance까지)를 넘기지 않는다.
        /// </summary>
        public static Vector2 ChaseStep(Vector2 position, Vector2 target, float speed, float deltaTime, float stopDistance)
        {
            var delta = target - position;
            float distance = delta.magnitude;
            float remaining = distance - Mathf.Max(0f, stopDistance);
            if (remaining <= 0f || distance < 0.0001f || speed <= 0f || deltaTime <= 0f)
            {
                return position;
            }

            return position + delta / distance * Mathf.Min(speed * deltaTime, remaining);
        }

        /// <summary>구체 체력 = 육체 기본 공격 피해 × 필요한 타수(임시값). 값이 0 이하면 1로 본다.</summary>
        public static float OrbHealth(float playerAttackDamage, float hitsToKill)
        {
            return Mathf.Max(0.01f, playerAttackDamage) * Mathf.Max(0.1f, hitsToKill);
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
