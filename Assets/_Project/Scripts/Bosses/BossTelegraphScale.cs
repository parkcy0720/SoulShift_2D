using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 공격 예고 프리팹(Art/CombatFeedback/v1, sprite-manifest.json)의 루트 스케일을 정하는 순수 계산.
    /// PNG는 투명 여백이 있어 판정 크기를 그대로 스케일로 쓰면 안 되므로 보이는 외곽(알파 0.5 이상) 기준 값으로 나눈다.
    /// 길이·반경·폭이 0 이하이면 표시하지 않도록 0 벡터를 돌려준다.
    /// </summary>
    public static class BossTelegraphScale
    {
        /// <summary>Telegraph_Area의 보이는 반경(유닛). 88px 폭 ÷ 2 ÷ 32 PPU.</summary>
        public const float AreaVisibleRadius = 1.375f;

        /// <summary>Telegraph_Charge의 보이는 폭(유닛). 28px ÷ 32 PPU.</summary>
        public const float ChargeVisibleWidth = 0.875f;

        /// <summary>Telegraph_Charge의 보이는 길이(유닛). 115px ÷ 32 PPU. 기본 진행 방향은 +Y.</summary>
        public const float ChargeVisibleLength = 3.59375f;

        /// <summary>충격파 반경에 맞는 Telegraph_Area 루트 스케일(XY 동일).</summary>
        public static Vector2 Area(float radius)
        {
            if (!IsPositive(radius))
            {
                return Vector2.zero;
            }

            float scale = radius / AreaVisibleRadius;
            return new Vector2(scale, scale);
        }

        /// <summary>돌진 폭(X)과 거리(Y)에 맞는 Telegraph_Charge 루트 스케일.</summary>
        public static Vector2 Charge(float width, float length)
        {
            if (!IsPositive(width) || !IsPositive(length))
            {
                return Vector2.zero;
            }

            return new Vector2(width / ChargeVisibleWidth, length / ChargeVisibleLength);
        }

        /// <summary>+Y를 진행 방향으로 쓰는 프리팹을 direction으로 돌리는 Z 회전(도). 방향이 0이면 0.</summary>
        public static float ChargeRotationDegrees(Vector2 direction)
        {
            if (direction.sqrMagnitude < 0.0001f)
            {
                return 0f;
            }

            return Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        }

        private static bool IsPositive(float value) => value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
