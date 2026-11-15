using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 감시안(#355) 설치 위치 계산. 플레이어 둘레(minRadius~maxRadius)에서 무작위로 고르되
    /// 맵 안(hasBounds일 때), 보스에서 bossClearance 이상, 이미 고른 눈알에서 minSpacing 이상 떨어진 곳만 쓴다.
    /// 조건을 맞추는 자리를 찾지 못하면 그 눈알은 건너뛰어 요청보다 적게 돌려줄 수 있다(항상 count 이하).
    /// 장애물 안에 놓는지는 따지지 않는다(맵 소품은 충돌체가 없다는 GAME_SPEC §68 기준, 임시, TBD).
    /// </summary>
    public static class BossEyePlacement
    {
        public const int AttemptsPerEye = 30;

        public static List<Vector2> Pick(bool hasBounds, Rect playable, Vector2 playerPosition, Vector2 bossPosition, int count,
            float minRadius, float maxRadius, float minSpacing, float bossClearance, float edgeMargin, System.Random random)
        {
            var result = new List<Vector2>(Mathf.Max(0, count));
            if (count <= 0 || random == null)
            {
                return result;
            }

            float lo = Mathf.Max(0f, Mathf.Min(minRadius, maxRadius));
            float hi = Mathf.Max(lo, maxRadius);
            for (int i = 0; i < count; i++)
            {
                for (int attempt = 0; attempt < AttemptsPerEye; attempt++)
                {
                    double angle = random.NextDouble() * Math.PI * 2.0;
                    float radius = lo + (float)random.NextDouble() * (hi - lo);
                    var point = playerPosition + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * radius;
                    if (hasBounds)
                    {
                        // 맵 밖이면 가장자리로 당기지 않고 버린다(당기면 한쪽 벽에 몰린다).
                        if (point.x < playable.xMin + edgeMargin || point.x > playable.xMax - edgeMargin
                            || point.y < playable.yMin + edgeMargin || point.y > playable.yMax - edgeMargin)
                        {
                            continue;
                        }
                    }

                    if (Vector2.Distance(point, bossPosition) < bossClearance || TooClose(result, point, minSpacing))
                    {
                        continue;
                    }

                    result.Add(point);
                    break;
                }
            }

            return result;
        }

        private static bool TooClose(List<Vector2> placed, Vector2 point, float minSpacing)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                if (Vector2.Distance(placed[i], point) < minSpacing)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
