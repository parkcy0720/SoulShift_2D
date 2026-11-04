using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 충돌체를 보이는 몸에 맞추는 순수 계산(임시값, TBD).
    /// 충돌체는 보이는 몸통(Idle 프레임 불투명 영역 높이와 폭의 평균)의 약 70% 지름이고, 접촉 공격 사거리(AttackRange)는
    /// 충돌체에 막힌 플레이어가 대각선으로 접근해도 사거리 안에 들어오도록 정한다.
    /// </summary>
    public static class BossBodyFit
    {
        /// <summary>보이는 몸통 지름 대비 충돌체 크기 비율(임시).</summary>
        public const float ColliderRatio = 0.7f;

        /// <summary>플레이어 충돌체(상자 0.85)의 절반.</summary>
        public const float PlayerHalfSize = 0.425f;

        /// <summary>사거리 여유(유닛, 임시).</summary>
        public const float AttackRangeMargin = 0.1f;

        /// <summary>보이는 몸통 지름에 맞춘 충돌체 한 변(월드 유닛).</summary>
        public static float ColliderSize(float visibleBodyDiameter) => visibleBodyDiameter > 0f ? visibleBodyDiameter * ColliderRatio : 0f;

        /// <summary>
        /// 상자 충돌체 두 개가 서로 막을 때 가장 멀리서 멈추는 중심 거리(대각선 접근 = 각 변 합 × √2)에 여유를 더하고 0.05 단위로 올린다.
        /// 보스 충돌체 한 변과 플레이어 반변을 받는다.
        /// </summary>
        public static float AttackRange(float bossColliderSize, float playerHalf = PlayerHalfSize)
        {
            if (!(bossColliderSize > 0f)) return 0f;

            var contact = (bossColliderSize * 0.5f + Mathf.Max(0f, playerHalf)) * Mathf.Sqrt(2f) + AttackRangeMargin;
            return Mathf.Ceil(contact / 0.05f - 0.0001f) * 0.05f;
        }

        /// <summary>
        /// 충돌체(중심 + 반폭 extents)가 area 안에 완전히 들어가는지. X·Y 양쪽 min/max를 모두 확인하므로
        /// 벽을 비스듬히 따라 돌진해도 충돌체 어느 면도 경계를 넘지 않는다(점 하나만 검사하던 것을 대체).
        /// </summary>
        public static bool IsInsideArea(Rect area, Vector2 center, Vector2 extents)
        {
            return center.x - extents.x >= area.xMin && center.x + extents.x <= area.xMax
                && center.y - extents.y >= area.yMin && center.y + extents.y <= area.yMax;
        }
    }
}
