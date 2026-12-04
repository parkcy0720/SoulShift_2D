using SoulShift.Player;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 상자 개봉 보상을 플레이어에게 바로 넣는 어댑터(#627). 바닥에는 아무것도 만들지 않는다(구 DropSystemBossChestRewardSpawner 폐지).
    /// 코인은 사양의 합계(개수×개당 값)를 CoinWallet.TryAdd로 한 번에 넣고, HP는 PlayerStateController.Heal로 회복한다.
    /// Heal이 false(영혼 상태·이미 최대 HP·일시정지 등)인 것은 오류가 아니라 회복할 게 없다는 뜻이라 지급 완료로 본다.
    /// 코인 지갑이나 플레이어를 못 찾으면 false를 돌려줘 상자가 지급 완료로 기록되지 않고 다음 개봉에서 이어서 재시도한다.
    /// 재시도에서 이미 넣은 코인이 중복되지 않도록 진행 기록(Progress.CoinsSpawned = 지급한 코인 개수 단위, PotionSpawned = HP 회복 시도 끝)을 쓴다.
    /// </summary>
    public sealed class ImmediateBossChestRewardSpawner : IBossChestRewardSpawner
    {
        private CoinWallet wallet;
        private PlayerStateController player;

        public ImmediateBossChestRewardSpawner(CoinWallet wallet = null, PlayerStateController player = null)
        {
            this.wallet = wallet;
            this.player = player;
        }

        public bool SpawnRewards(BossChestOpenInfo info)
        {
            var progress = info.Progress ?? new BossChestRewardProgress();
            var tier = info.Tier;
            var complete = true;

            var coins = tier.TotalCoins;
            if (coins > 0 && progress.CoinsSpawned < tier.coinCount)
            {
                if (wallet == null) wallet = Object.FindFirstObjectByType<CoinWallet>();
                if (wallet == null)
                {
                    Debug.LogWarning("[BossChest] Scene에 CoinWallet이 없어 상자 코인을 지급하지 못했습니다.");
                    complete = false;
                }
                else if (wallet.TryAdd(coins)) progress.CoinsSpawned = tier.coinCount;
                else
                {
                    Debug.LogWarning($"[BossChest] 코인 {coins}을 지갑에 넣지 못했습니다.");
                    complete = false;
                }
            }

            if (tier.potionHeal > 0 && !progress.PotionSpawned)
            {
                if (player == null) player = Object.FindFirstObjectByType<PlayerStateController>();
                if (player == null)
                {
                    Debug.LogWarning("[BossChest] Scene에 PlayerStateController가 없어 상자 HP 회복을 하지 못했습니다.");
                    complete = false;
                }
                else
                {
                    // Heal의 반환값을 반영한다. 영혼 상태·이미 최대 HP는 회복할 게 없는 것이라 시도 끝으로 기록하지만,
                    // 정지(선택 화면 등) 때문에 거부된 것은 지급이 안 된 것이므로 기록하지 않고 미완료로 돌려 정지가 풀린 뒤 다시 지급한다.
                    var healed = player.Heal(tier.potionHeal);
                    var refusedByPause = !healed && PlayerPauseRule.IsGamePaused()
                        && player.Form == PlayerForm.Body && player.CurrentHp > 0f && player.CurrentHp < player.MaxHp;
                    if (refusedByPause)
                    {
                        Debug.LogWarning("[BossChest] 정지 중이라 상자 HP 회복이 거부됐습니다. 정지가 풀린 뒤 다시 지급합니다.");
                        complete = false;
                    }
                    else progress.PotionSpawned = true;
                }
            }

            return complete;
        }
    }
}
