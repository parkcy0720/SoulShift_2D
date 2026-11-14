using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 돌진 한 스텝의 순수 계산(유니티 객체 없음). 보스 연속 돌진(#358)과 후속 분신 돌진(#361)이 같이 쓴다.
    /// 기존 돌진(BossPatternController 내장)과 같은 식이며, 기존 돌진 코드의 정리는 후속이다.
    /// </summary>
    public static class BossChargeStepMath
    {
        /// <summary>다음 위치를 볼 때 얹는 여유 거리(유닛). 벽에 닿기 직전에 멈춘다.</summary>
        public const float Margin = 0.1f;

        /// <summary>돌진 속도 = 방향 × (이속 × 속도 배율 × 둔화 배율).</summary>
        public static Vector2 Velocity(Vector2 direction, float moveSpeed, float speedMultiplier, float slowMultiplier)
        {
            return direction * (moveSpeed * speedMultiplier * slowMultiplier);
        }

        /// <summary>다음 물리 스텝에서 확인할 이동량(여유 포함).</summary>
        public static Vector2 NextOffset(Vector2 direction, float moveSpeed, float speedMultiplier, float fixedDeltaTime)
        {
            var speed = moveSpeed * speedMultiplier;
            return direction * (speed * fixedDeltaTime + Margin);
        }

        /// <summary>
        /// 다음 스텝 위치가 이동 가능 범위(area) 안인지. 충돌체가 있으면 충돌체 bounds를 옮겨 X·Y 양쪽을 모두 보고(BossBodyFit.IsInsideArea),
        /// 없으면 중심점만 본다. position은 몸체 위치, colliderCenter·colliderExtents는 현재 충돌체 bounds.
        /// </summary>
        public static bool IsStepInside(Rect area, Vector2 position, Vector2 direction, float moveSpeed, float speedMultiplier,
            float fixedDeltaTime, bool hasCollider, Vector2 colliderCenter, Vector2 colliderExtents)
        {
            var offset = NextOffset(direction, moveSpeed, speedMultiplier, fixedDeltaTime);
            if (!hasCollider)
            {
                return area.Contains(position + offset);
            }

            return BossBodyFit.IsInsideArea(area, colliderCenter + offset, colliderExtents);
        }
    }
}
