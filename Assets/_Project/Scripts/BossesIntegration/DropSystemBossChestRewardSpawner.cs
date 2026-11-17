using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 상자 개봉 드롭 요청을 C의 DropSystem.TrySpawn으로 옮기는 어댑터(#421). 드롭 생성·획득 규칙은 C 코드가 그대로 맡는다.
    /// 코인은 개수만큼 상자 둘레에, 물약 1개는 상자 위치에 만든다. 정의를 못 찾거나 DropSystem이 없거나 생성이 실패하면 false를 돌려주고, 이미 만든 개수는 info.Progress에 남겨 재시도 때 중복 생성하지 않는다.
    /// </summary>
    public sealed class DropSystemBossChestRewardSpawner : IBossChestRewardSpawner
    {
        private readonly BossChestSettings settings;
        private DropSystem dropSystem;

        public DropSystemBossChestRewardSpawner(BossChestSettings settings) => this.settings = settings;

        public bool SpawnRewards(BossChestOpenInfo info)
        {
            if (dropSystem == null) dropSystem = Object.FindFirstObjectByType<DropSystem>();
            if (dropSystem == null)
            {
                Debug.LogWarning("[BossChest] Scene에 DropSystem이 없어 상자 드롭을 만들지 못했습니다.");
                return false;
            }

            var progress = info.Progress ?? new BossChestRewardProgress();
            var complete = true;
            var tier = info.Tier;
            if (tier.coinCount > 0 && tier.coinValue > 0)
            {
                var coin = Find(DropKind.Coin, tier.coinValue);
                if (coin == null) { Warn("코인", tier.coinValue); complete = false; }
                else
                {
                    var radius = settings != null ? settings.ScatterRadius : 0.8f;
                    // 이미 만든 개수(progress.CoinsSpawned)부터 이어서 만든다. 실패하면 거기서 멈춰 다음 개봉에서 재시도한다.
                    for (var i = progress.CoinsSpawned; i < tier.coinCount; i++)
                    {
                        var angle = i * 2.39996323f; // 황금각: 개수가 많아도 겹침이 고르게 퍼진다
                        var distance = radius * Mathf.Sqrt((i + 1f) / tier.coinCount);
                        var at = info.Position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                        if (!dropSystem.TrySpawn(coin, at, out _)) { complete = false; break; }
                        progress.CoinsSpawned++;
                    }
                }
            }

            if (tier.potionHeal > 0 && !progress.PotionSpawned)
            {
                var potion = Find(DropKind.Potion, tier.potionHeal);
                if (potion == null) { Warn("물약", tier.potionHeal); complete = false; }
                else if (dropSystem.TrySpawn(potion, info.Position, out _, true)) progress.PotionSpawned = true; // 상자 물약은 소멸하지 않는다(§18.6)
                else complete = false;
            }

            return complete;
        }

        private DropDefinition Find(DropKind kind, int amount)
        {
            if (settings == null) return null;
            foreach (var definition in settings.DropDefinitions)
            {
                if (definition != null && definition.IsValid && definition.Kind == kind && definition.Amount == amount) return definition;
            }

            return null;
        }

        private static void Warn(string label, int amount) =>
            Debug.LogWarning($"[BossChest] BossChestSettings에 {label} {amount}짜리 DropDefinition이 없어 건너뜁니다.");
    }
}
