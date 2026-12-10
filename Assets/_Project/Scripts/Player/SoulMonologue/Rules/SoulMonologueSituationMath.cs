using System;

namespace SoulShift.Player.Monologue
{
    /// <summary>
    /// 상황 판정 대사(포위·원거리 위협·근접 접근)의 순수 계산. Unity 객체를 쓰지 않아 EditMode에서 확인한다.
    /// 숫자(구역 수·반경 등)는 모두 임시값이며 SoulMonologueSituationSettings에서 정한다.
    /// </summary>
    public static class SoulMonologueSituationMath
    {
        public const int SectorCount = 8;

        /// <summary>플레이어에서 적을 향한 방향(dx, dy)을 8개 구역(0~7, 동쪽부터 반시계, 구역 폭 45도) 중 하나로 바꾼다.</summary>
        public static int SectorIndex(float dx, float dy)
        {
            if (float.IsNaN(dx) || float.IsNaN(dy) || (dx == 0f && dy == 0f)) return 0;
            var turns = (float)(Math.Atan2(dy, dx) / (2.0 * Math.PI)); // -0.5 ~ 0.5
            if (turns < 0f) turns += 1f;
            var index = (int)(turns * SectorCount);
            return index >= SectorCount ? SectorCount - 1 : index;
        }

        public static int BitCount(int mask)
        {
            var count = 0;
            for (var bits = (uint)mask; bits != 0; bits &= bits - 1) count++;
            return count;
        }

        /// <summary>
        /// 포위: 적 수와 적이 있는 구역 수가 모두 기준 이상이어야 한다. 적 수만 세면 한쪽에 몰린 적도 포위로 오인한다.
        /// </summary>
        public static bool IsSurrounded(int enemyCount, int sectorMask, int minEnemies, int minSectors) =>
            enemyCount >= Math.Max(1, minEnemies) && BitCount(sectorMask) >= Math.Max(1, minSectors);

        /// <summary>
        /// 적 자신의 이동으로 플레이어에게 가까워진 거리. 이전 위치와 현재 위치를 <b>같은(현재) 플레이어 위치</b>에서 재므로
        /// 플레이어가 혼자 움직여 줄어든 거리는 들어가지 않는다. 양수면 다가온 것이다.
        /// </summary>
        public static float EnemyApproach(float previousEnemyX, float previousEnemyY, float enemyX, float enemyY, float playerX, float playerY)
        {
            var before = Distance(previousEnemyX - playerX, previousEnemyY - playerY);
            var after = Distance(enemyX - playerX, enemyY - playerY);
            return before - after;
        }

        /// <summary>
        /// 포위가 발동했을 때 골렘 대사(체력 낮음)로 바꿀지 정한다: 최대 HP를 알고, 현재 몸을 알고, 골렘이 아니며, HP 비율이 임계 이하(경계 포함)일 때만 참.
        /// 하나라도 모르면 거짓이라 기존 포위 대사를 그대로 낸다.
        /// </summary>
        public static bool UseLowHpSurroundLine(float hp, float maxHp, float lowHpRatio, bool bodyKnown, bool bodyIsGolem) =>
            maxHp > 0f && bodyKnown && !bodyIsGolem && hp / maxHp <= lowHpRatio;

        public static float Distance(float dx, float dy) => (float)Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>한 번에 하나만 큐에 넣는 우선순위: 포위 &gt; 원거리 위협 &gt; 근접 접근.</summary>
    [Flags]
    public enum SoulMonologueSituationMask
    {
        None = 0, Surrounded = 1, RangedThreat = 2, MeleeApproach = 4, All = 7
    }
}
