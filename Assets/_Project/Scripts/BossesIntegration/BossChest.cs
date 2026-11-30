using System;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 중간 보스 처치 위치에 남는 보물상자(#421). Trigger Collider2D와 함께 두면 PossessionSystem이 IOpenableChest로 읽고 E로 연다(#422).
    /// 최초 개봉에서 보상 지급 요청(IBossChestRewardSpawner, #627부터 코인·HP를 플레이어에게 바로 넣음)을 보내고(지급이 끝나야 지급 완료, 실패하면 다음 개봉에서 이어서 재시도) 선택창 요청 이벤트를 발행한다. 선택창 UI는 D가 만든다.
    /// 선택을 미룬 상자(DeferSelection)는 다시 열 수 있고, 이때는 보상 없이 선택창 요청만 다시 보낸다. 선택이 끝나면(CompleteSelection) 더는 열리지 않는다.
    /// 상자는 열 때까지 유지되고, 선택이 끝나면(Consumed) 서서히 사라지며 지워진다. 런 리셋 때는 BossChestSpawner가 남은 상자를 지운다.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public sealed class BossChest : MonoBehaviour, IOpenableChest
    {
        private IBossChestRewardSpawner rewardSpawner;
        private bool selectionActive;
        private bool selectionDeferred;
        private readonly BossChestRewardProgress rewardProgress = new BossChestRewardProgress();

        public int SpawnIndex { get; private set; }
        public BossChestTier Tier { get; private set; }

        /// <summary>보상 지급이 끝난 최초 개봉이 일어났는지. 보상 생성에 실패한 개봉은 기록하지 않는다.</summary>
        public bool IsOpened { get; private set; }

        /// <summary>선택까지 끝나 더 열리지 않는지.</summary>
        public bool IsConsumed { get; private set; }

        /// <summary>선택창 요청이 나간 뒤 아직 선택(완료·보류)이 오지 않았는지.</summary>
        public bool IsSelectionActive => selectionActive;

        public Vector2 Position => transform.position;
        public bool CanOpen => !IsConsumed && !selectionActive && (!IsOpened || selectionDeferred);

        /// <summary>최초 개봉 때 한 번 발행된다(드롭 명세).</summary>
        public event Action<BossChest, BossChestOpenInfo> Opened;

        /// <summary>선택이 끝나 상자가 소비될 때 한 번 발행된다. 상자 그림을 치우는 쪽(BossChestSpawner)이 구독한다.</summary>
        public event Action<BossChest> Consumed;

        /// <summary>개봉(최초·재개봉)마다 발행된다. D의 선택창이 구독한다.</summary>
        public event Action<BossChest> SelectionRequested;

        private void Reset() => GetComponent<Collider2D>().isTrigger = true;

        public void Initialize(int spawnIndex, BossChestTier tier, IBossChestRewardSpawner spawner)
        {
            SpawnIndex = spawnIndex;
            Tier = tier;
            rewardSpawner = spawner;
        }

        public bool TryOpen()
        {
            if (!CanOpen) return false;

            if (BossChestRules.ShouldGenerateDrops(IsOpened))
            {
                // 보상 생성이 끝까지 성공했을 때만 지급 완료로 기록한다. 실패·예외면 상자는 그대로 두고 다음 E에서 다시 시도한다.
                // 일부만 만들어졌으면 rewardProgress에 기록돼 있어 어댑터가 이미 만든 만큼은 건너뛴다.
                var info = new BossChestOpenInfo(SpawnIndex, Position, Tier, rewardProgress);
                var completed = true;
                try { completed = rewardSpawner == null || rewardSpawner.SpawnRewards(info); }
                catch (Exception exception) { completed = false; Debug.LogException(exception, this); }

                if (!BossChestRules.IsRewardDelivered(completed)) return false;
                IsOpened = true;
                Opened?.Invoke(this, info);
            }

            // 구독자가 없으면 선택 상태를 고정하지 않고 보류로 둬서 다시 열 수 있게 한다.
            selectionActive = BossChestRules.ShouldLockSelection(SelectionRequested != null);
            selectionDeferred = !selectionActive;

            SelectionRequested?.Invoke(this);
            return true;
        }

        /// <summary>선택이 끝났다(슬롯을 채웠거나 포기). 이 상자는 다시 열리지 않는다.</summary>
        public void CompleteSelection()
        {
            selectionActive = false;
            selectionDeferred = false;
            if (IsConsumed) return;
            IsConsumed = true;
            Consumed?.Invoke(this);
        }

        /// <summary>새 종류를 받을 슬롯이 없어 선택을 미뤘다. 상자는 남고 다시 열 수 있다(§18.2).</summary>
        public void DeferSelection()
        {
            if (!selectionActive) return;
            selectionActive = false;
            selectionDeferred = true;
        }
    }
}
