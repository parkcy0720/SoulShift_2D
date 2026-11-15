using UnityEngine;

namespace SoulShift.Combat
{
    /// <summary>끌어당김의 순수 계산(방향·속도·도착·인자 검사). Unity 오브젝트 없이 EditMode 테스트로 확인한다.</summary>
    public static class PlayerPullRules
    {
        /// <summary>목표와 이 거리 이내면 도착으로 본다(유닛). TBD.</summary>
        public const float DefaultArriveRadius = 0.1f;

        public static bool IsValid(Vector2 target, float speed, float maxSeconds) =>
            IsFinite(target.x) && IsFinite(target.y) && IsFinite(speed) && speed > 0f && IsFinite(maxSeconds) && maxSeconds > 0f;

        /// <summary>육체는 모든 종류, 영혼은 영혼 흡수만 받는다.</summary>
        public static bool Accepts(bool isBody, PullKind kind) => isBody || kind == PullKind.SoulAbsorb;

        /// <summary>
        /// 이번 물리 프레임의 끌림 속도. 한 프레임에 목표를 지나치지 않도록 남은 거리/deltaTime으로 제한한다.
        /// arriveRadius 이내면 속도 0과 도착(true)을 반환한다.
        /// </summary>
        public static Vector2 Velocity(Vector2 position, Vector2 target, float speed, float deltaTime, float arriveRadius, out bool arrived)
        {
            var toTarget = target - position;
            var distance = toTarget.magnitude;
            if (distance <= Mathf.Max(0f, arriveRadius) || speed <= 0f)
            {
                arrived = distance <= Mathf.Max(0f, arriveRadius);
                return Vector2.zero;
            }

            arrived = false;
            var step = deltaTime > 0f ? Mathf.Min(speed, distance / deltaTime) : speed;
            return toTarget / distance * step;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
