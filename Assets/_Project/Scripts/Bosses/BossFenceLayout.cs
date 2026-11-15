using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>울타리를 이루는 직선 조각 하나(링의 접선 방향 상자). 위치·회전·길이만 가진다.</summary>
    public readonly struct BossFenceSegment
    {
        public BossFenceSegment(Vector2 center, float rotationDegrees, float length)
        {
            Center = center;
            RotationDegrees = rotationDegrees;
            Length = length;
        }

        public Vector2 Center { get; }

        /// <summary>조각의 긴 변(X축)이 링의 접선을 향하도록 하는 Z 회전(도).</summary>
        public float RotationDegrees { get; }

        /// <summary>긴 변 길이(월드 유닛). 이웃 조각과 겹치도록 현(chord)보다 조금 길다.</summary>
        public float Length { get; }
    }

    /// <summary>
    /// 철쇄 집행관 창살 가두기(#353, 제안, 팀 합의 대기)의 울타리 위치·반지름·세그먼트 계산(순수 C#, 물리·씬 없음).
    /// 울타리는 플레이어 주위의 링(원)이다. 링 중심은 맵 안쪽(PlayableArea)으로 보정하되, 보정 때문에 플레이어가 링 밖으로 나가게 되면
    /// 보정하지 않고 플레이어 위치를 중심으로 두고 맵 밖으로 나가는 조각만 뺀다(맵 경계 충돌체가 그 자리를 이미 막는다).
    /// 링 안쪽 여유(플레이어 충돌체 반지름)가 없으면 가두지 않는다(끼이지 않게 하는 안전장치).
    /// </summary>
    public static class BossFenceLayout
    {
        public const int MinSegments = 6;
        public const int MaxSegments = 48;

        /// <summary>이웃 조각과 겹치게 하는 길이 배율(링 바깥쪽 틈 방지).</summary>
        public const float SegmentOverlap = 1.2f;

        public static int ClampSegmentCount(int count) => Mathf.Clamp(count, MinSegments, MaxSegments);

        /// <summary>링 안쪽 면의 반지름(울타리 두께의 절반만큼 안쪽).</summary>
        public static float InnerRadius(float radius, float thickness) => Mathf.Max(0f, radius - Mathf.Max(0f, thickness) * 0.5f);

        /// <summary>한 조각의 길이: 현 길이 × 겹침 배율.</summary>
        public static float SegmentLength(float radius, int count)
        {
            count = ClampSegmentCount(count);
            return 2f * Mathf.Max(0f, radius) * Mathf.Sin(Mathf.PI / count) * SegmentOverlap;
        }

        /// <summary>반지름 pointRadius인 점(플레이어 충돌체)이 링 안쪽 면에 닿지 않고 완전히 들어 있는가.</summary>
        public static bool Contains(Vector2 center, float radius, float thickness, Vector2 point, float pointRadius)
        {
            float room = InnerRadius(radius, thickness) - Mathf.Max(0f, pointRadius);
            if (room <= 0f)
            {
                return false;
            }

            return (point - center).sqrMagnitude <= room * room;
        }

        public static bool InsideArea(Rect area, Vector2 point) => area.Contains(point);

        /// <summary>
        /// 링 중심을 정한다. desired(플레이어 위치)를 링 바깥 가장자리가 PlayableArea 안에 들어오도록 안쪽으로 당긴다.
        /// 당긴 결과가 플레이어를 가두지 못하면(플레이어가 벽에 붙은 경우) 당기지 않고 desired를 쓴다. 영역이 링보다 좁은 축은 영역 중앙으로 둔다.
        /// </summary>
        public static Vector2 ResolveCenter(Vector2 desired, float radius, float thickness, bool hasArea, Rect area, float playerRadius)
        {
            if (!hasArea)
            {
                return desired;
            }

            float margin = Mathf.Max(0f, radius) + Mathf.Max(0f, thickness) * 0.5f;
            var clamped = new Vector2(ClampAxis(desired.x, area.xMin, area.xMax, margin), ClampAxis(desired.y, area.yMin, area.yMax, margin));
            return Contains(clamped, radius, thickness, desired, playerRadius) ? clamped : desired;
        }

        /// <summary>
        /// 링 조각을 만든다. hasArea이면 조각 중심이 PlayableArea 밖인 것은 뺀다(맵 경계가 이미 막는 자리). 만든 조각 수를 돌려준다.
        /// 조각 i는 각도 360°×i/count 위치에 있고 접선 방향으로 놓인다.
        /// </summary>
        public static int Build(Vector2 center, float radius, float thickness, int count, bool hasArea, Rect area, List<BossFenceSegment> output)
        {
            output.Clear();
            if (radius <= 0f || thickness <= 0f)
            {
                return 0;
            }

            count = ClampSegmentCount(count);
            float length = SegmentLength(radius, count);
            for (int i = 0; i < count; i++)
            {
                float angle = 360f * i / count;
                float rad = angle * Mathf.Deg2Rad;
                var position = center + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * radius;
                if (hasArea && !area.Contains(position))
                {
                    continue;
                }

                output.Add(new BossFenceSegment(position, angle + 90f, length));
            }

            return output.Count;
        }

        private static float ClampAxis(float value, float min, float max, float margin)
        {
            if (max - min < margin * 2f)
            {
                return (min + max) * 0.5f;
            }

            return Mathf.Clamp(value, min + margin, max - margin);
        }
    }
}
