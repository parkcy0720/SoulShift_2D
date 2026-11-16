using System;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 상자 한 단계의 드롭 사양(#421). 코인 합계는 CoinCount × CoinValue다. 수치는 모두 시험값(TBD)이며
    /// BossChestSettings(Inspector)로 바꾼다. SpawnIndex는 BossDefinition.SpawnIndex와 같다(0: 1차 중간, 1: 2차 중간).
    /// </summary>
    [Serializable]
    public struct BossChestTier
    {
        [Min(0)] public int spawnIndex;
        [Min(0), Tooltip("코인 드롭 개수.")] public int coinCount;
        [Min(0), Tooltip("코인 1개의 지급량.")] public int coinValue;
        [Min(0), Tooltip("회복 물약 1개의 회복량. 0이면 물약을 만들지 않는다.")] public int potionHeal;

        public int TotalCoins => Mathf.Max(0, coinCount) * Mathf.Max(0, coinValue);

        public BossChestTier(int spawnIndex, int coinCount, int coinValue, int potionHeal)
        {
            this.spawnIndex = spawnIndex;
            this.coinCount = coinCount;
            this.coinValue = coinValue;
            this.potionHeal = potionHeal;
        }
    }

    /// <summary>상자가 최초 개봉될 때 한 번 전달되는 드롭 명세.</summary>
    public readonly struct BossChestOpenInfo
    {
        public readonly int SpawnIndex;
        public readonly Vector2 Position;
        public readonly BossChestTier Tier;

        public BossChestOpenInfo(int spawnIndex, Vector2 position, BossChestTier tier)
        {
            SpawnIndex = spawnIndex;
            Position = position;
            Tier = tier;
        }
    }

    /// <summary>
    /// 코인·물약 드롭을 실제로 만드는 쪽(C의 DropSystem 어댑터 등)이 구현하는 요청 계약.
    /// 상자는 최초 개봉에서 한 번만 호출한다. 반환값 false(만들지 못함)는 재시도하지 않는다.
    /// </summary>
    public interface IBossChestRewardSpawner
    {
        bool SpawnRewards(BossChestOpenInfo info);
    }

    /// <summary>보스 상자 규칙. 씬과 무관한 순수 로직이다.</summary>
    public static class BossChestRules
    {
        /// <summary>E로 상자를 열 수 있는 거리(유닛). 빙의 거리와 같다. 실제 판정은 PossessionSystem.possessRange가 한다.</summary>
        public const float OpenRange = 2f;

        /// <summary>시험값 기본 사양: 1차 코인 10×10 + 물약 30, 2차 코인 10×50 + 물약 50.</summary>
        public static BossChestTier[] DefaultTiers() => new[]
        {
            new BossChestTier(0, 10, 10, 30),
            new BossChestTier(1, 50, 10, 50),
        };

        /// <summary>이 보스가 상자를 남기는지, 남긴다면 사양은 무엇인지. 최종 보스와 사양이 없는 번호는 false.</summary>
        public static bool TryGetTier(BossChestTier[] tiers, int spawnIndex, bool isFinal, out BossChestTier tier)
        {
            tier = default;
            if (isFinal || tiers == null) return false;
            foreach (var candidate in tiers)
            {
                if (candidate.spawnIndex != spawnIndex) continue;
                tier = candidate;
                return true;
            }

            return false;
        }

        /// <summary>제곱 거리가 개봉 거리 안인지.</summary>
        public static bool IsInOpenRange(float sqrDistance) => sqrDistance <= OpenRange * OpenRange;

        /// <summary>드롭은 최초 개봉 때만 만든다. 선택을 미뤘다가 다시 여는 경우는 이미 열린 상자다.</summary>
        public static bool ShouldGenerateDrops(bool alreadyOpened) => !alreadyOpened;

        /// <summary>
        /// 개봉 뒤 선택 상태를 고정할지. 선택창 구독자가 없으면 응답(완료·보류)이 올 수 없으므로 고정하지 않고
        /// 보류 상태로 둬서 E로 다시 열 수 있게 한다(§18.2).
        /// </summary>
        public static bool ShouldLockSelection(bool hasSelectionListener) => hasSelectionListener;
    }
}
