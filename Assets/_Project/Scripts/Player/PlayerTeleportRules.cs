using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>순간이동 거리 계산 규칙(01 §18.1). 물리 없이 값만 다뤄 Editor 점검으로 검증한다.</summary>
    internal static class PlayerTeleportRules
    {
        /// <summary>
        /// 최대 거리와 가장 가까운 벽까지의 거리로 실제 이동 거리를 정한다.
        /// 벽이 없으면(무한대) 최대 거리, 벽이 있으면 벽 앞 여유(skin)를 둔 거리이며 0 아래로 내려가지 않는다.
        /// </summary>
        public static float ClearDistance(float maxDistance, float wallDistance, float skin)
        {
            if (!(maxDistance > 0f) || float.IsNaN(wallDistance)) return 0f;
            if (float.IsPositiveInfinity(wallDistance) || wallDistance >= maxDistance + skin) return maxDistance;
            return Mathf.Clamp(wallDistance - Mathf.Max(0f, skin), 0f, maxDistance);
        }
    }
}
