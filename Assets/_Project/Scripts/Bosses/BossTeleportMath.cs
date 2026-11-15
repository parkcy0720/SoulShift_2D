using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 순간이동(#356) 도착 위치 계산. 플레이어 둘레(minDistance~maxDistance)에서 무작위로 고르되
    /// 몸체(중심 + 반폭 extents)가 맵 안(hasBounds일 때)에 완전히 들어가고 isBlocked(장애물)에 걸리지 않는 첫 위치를 쓴다.
    /// 조건을 맞추는 위치를 끝내 못 찾으면 false를 돌려주고 호출한 쪽은 움직이지 않는다(맵 밖·장애물 안에는 절대 놓지 않는다).
    /// </summary>
    public static class BossTeleportMath
    {
        public const int Attempts = 30;

        public static bool TryPickDestination(bool hasBounds, Rect playable, Vector2 playerPosition, float minDistance, float maxDistance,
            Vector2 extents, Func<Vector2, bool> isBlocked, System.Random random, out Vector2 destination)
        {
            destination = default;
            if (random == null)
            {
                return false;
            }

            float lo = Mathf.Max(0f, Mathf.Min(minDistance, maxDistance));
            float hi = Mathf.Max(lo, maxDistance);
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                double angle = random.NextDouble() * Math.PI * 2.0;
                float distance = lo + (float)random.NextDouble() * (hi - lo);
                var candidate = playerPosition + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * distance;
                if (hasBounds && !BossBodyFit.IsInsideArea(playable, candidate, extents))
                {
                    continue;
                }

                if (isBlocked != null && isBlocked(candidate))
                {
                    continue;
                }

                destination = candidate;
                return true;
            }

            return false;
        }
    }
}
