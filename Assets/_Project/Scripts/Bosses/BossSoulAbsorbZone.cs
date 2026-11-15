using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 영혼 흡수(#359, 제안, 팀 합의 대기)의 구역 계산만 모은 순수 함수. 보스 위치가 중심이고, 구역 안의 플레이어를 보스 쪽으로 끌어당긴다.
    /// 보스에 너무 가까워지면(stopDistance 이내) 더 끌지 않아 몸체에 붙어 떨리지 않게 한다. Unity 오브젝트 없이 EditMode 테스트로 확인한다.
    /// 반지름·끌림 거리 등의 수치는 호출하는 모듈의 Inspector 임시값(TBD)이다.
    /// </summary>
    public static class BossSoulAbsorbZone
    {
        /// <summary>점이 중심에서 radius 이내(경계 포함)인가. radius가 0 이하이거나 값이 유한하지 않으면 false.</summary>
        public static bool Contains(Vector2 center, Vector2 point, float radius)
        {
            if (!IsFinite(radius) || radius <= 0f || !IsFinite(center.x) || !IsFinite(center.y) || !IsFinite(point.x) || !IsFinite(point.y))
            {
                return false;
            }

            return (point - center).sqrMagnitude <= radius * radius;
        }

        /// <summary>구역 안이고 stopDistance보다 멀면 끌어당긴다. 중심과 같은 위치(거리 0)이거나 stopDistance 이내면 끌지 않는다.</summary>
        public static bool ShouldPull(Vector2 center, Vector2 point, float radius, float stopDistance)
        {
            if (!Contains(center, point, radius))
            {
                return false;
            }

            float stop = Mathf.Max(0f, stopDistance);
            return (point - center).sqrMagnitude > stop * stop;
        }

        /// <summary>점에서 중심 쪽으로 향하는 단위 방향. 같은 위치면 0 벡터.</summary>
        public static Vector2 PullDirection(Vector2 center, Vector2 point)
        {
            var offset = center - point;
            return offset.sqrMagnitude < 0.000001f ? Vector2.zero : offset.normalized;
        }

        /// <summary>
        /// 끌어당김 수신(IPlayerPullReceiver.BeginPull)에 넘길 목표 지점. 중심에서 point 방향으로 stopDistance만큼 떨어진 지점이라
        /// 도착(0.1 유닛 이내)하면 몸체 바로 앞에서 멈춘다. 같은 위치면 중심.
        /// </summary>
        public static Vector2 PullTarget(Vector2 center, Vector2 point, float stopDistance)
        {
            var away = point - center;
            if (away.sqrMagnitude < 0.000001f)
            {
                return center;
            }

            return center + away.normalized * Mathf.Max(0f, stopDistance);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
