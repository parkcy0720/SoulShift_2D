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

    /// <summary>
    /// 상자 한 개의 보상 생성 진행 상태. 일부만 만들어진 개봉을 다시 시도할 때 이미 만든 보상을 중복 생성하지 않도록
    /// 만든 개수를 기억한다. 상자가 하나씩 소유하고 어댑터가 갱신한다.
    /// </summary>
    public sealed class BossChestRewardProgress
    {
        public int CoinsSpawned;
        public bool PotionSpawned;
    }

    /// <summary>상자 보상 생성 요청 명세. 최초 개봉에서 만들어지고, 생성이 끝나지 않으면 재시도 때 다시 전달된다.</summary>
    public readonly struct BossChestOpenInfo
    {
        public readonly int SpawnIndex;
        public readonly Vector2 Position;
        public readonly BossChestTier Tier;

        /// <summary>이미 만든 보상 기록. null이면 처음부터 만든다(진행 기록 없음).</summary>
        public readonly BossChestRewardProgress Progress;

        public BossChestOpenInfo(int spawnIndex, Vector2 position, BossChestTier tier, BossChestRewardProgress progress = null)
        {
            SpawnIndex = spawnIndex;
            Position = position;
            Tier = tier;
            Progress = progress;
        }
    }

    /// <summary>
    /// 코인·물약 드롭을 실제로 만드는 쪽(C의 DropSystem 어댑터 등)이 구현하는 요청 계약.
    /// 반환값 true는 보상을 모두 만들었다는 뜻이다. false(전부 또는 일부 실패)이면 상자는 지급 완료로 기록하지 않고
    /// 다음 개봉에서 다시 호출한다. 이때 info.Progress에 이미 만든 만큼이 기록돼 있어 중복 생성하지 않아야 한다.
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

        /// <summary>보상 지급 완료로 기록할지. 생성 요청이 끝까지 성공했을 때만 true다(실패·예외면 다음 개봉에서 재시도).</summary>
        public static bool IsRewardDelivered(bool spawnCompleted) => spawnCompleted;

        /// <summary>
        /// 개봉 뒤 선택 상태를 고정할지. 선택창 구독자가 없으면 응답(완료·보류)이 올 수 없으므로 고정하지 않고
        /// 보류 상태로 둬서 E로 다시 열 수 있게 한다(§18.2).
        /// </summary>
        public static bool ShouldLockSelection(bool hasSelectionListener) => hasSelectionListener;

        /// <summary>
        /// 상자에서 줄 환경 공격 종류 id(#690, AD-Q44 TBD 임시 정책). None이거나 종류 수가 0 이하면 NoEnvironmentAttack.
        /// CycleBySpawnIndex는 spawnIndex % kindCount, Fixed는 fixedId(범위 밖이면 NoEnvironmentAttack).
        /// </summary>
        public static int PickEnvironmentAttackId(BossChestEnvironmentPolicy policy, int spawnIndex, int fixedId, int kindCount)
        {
            if (kindCount <= 0) return BossChestRewardContext.NoEnvironmentAttack;
            switch (policy)
            {
                case BossChestEnvironmentPolicy.CycleBySpawnIndex:
                    return ((spawnIndex % kindCount) + kindCount) % kindCount;
                case BossChestEnvironmentPolicy.Fixed:
                    return fixedId >= 0 && fixedId < kindCount ? fixedId : BossChestRewardContext.NoEnvironmentAttack;
                default:
                    return BossChestRewardContext.NoEnvironmentAttack;
            }
        }

        /// <summary>아직 지급할 보상만 화면에 넘긴다.</summary>
        public static BossChestRewardContext BuildRewardContext(BossChestOpenInfo info, int environmentAttackId)
        {
            var coinsGiven = Mathf.Clamp(info.Progress?.CoinsSpawned ?? 0, 0, Mathf.Max(0, info.Tier.coinCount));
            var coins = new BossChestTier(info.SpawnIndex, info.Tier.coinCount - coinsGiven, info.Tier.coinValue, 0).TotalCoins;
            var heal = info.Progress?.PotionSpawned == true ? 0 : Mathf.Max(0, info.Tier.potionHeal);
            return new BossChestRewardContext(info.SpawnIndex, info.Position, coins, heal, environmentAttackId);
        }
    }
}
