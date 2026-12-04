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
        private IBossChestEnvironmentGrant environmentGrant;
        private int environmentAttackId = BossChestRewardContext.NoEnvironmentAttack;
        private bool autoClaimWithoutScreen;
        private bool environmentGranted;
        private bool rewardsClaimed;
        private BossChestRewardSession currentSession;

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

        /// <summary>
        /// #690 새 흐름. 구독자가 있으면 개봉 때 코인·HP·환경 공격을 바로 주지 않고 세션을 발행한다. 화면이 세션의 Confirm()을 부르면
        /// 3종을 한 번만 지급한다(확인 전 상자 잠김). 이 이벤트에 구독자가 있으면 SelectionRequested(기존 선택 흐름)는 발행하지 않는다.
        /// </summary>
        public event Action<BossChest, BossChestRewardSession> RewardOffered;

        /// <summary>이 상자가 줄 환경 공격 종류 id(없으면 -1).</summary>
        public int EnvironmentAttackId => environmentAttackId;

        /// <summary>새 흐름으로 3종 지급을 마쳤는지.</summary>
        public bool RewardsClaimed => rewardsClaimed;

        private void Reset() => GetComponent<Collider2D>().isTrigger = true;

        public void Initialize(int spawnIndex, BossChestTier tier, IBossChestRewardSpawner spawner)
        {
            SpawnIndex = spawnIndex;
            Tier = tier;
            rewardSpawner = spawner;
        }

        /// <summary>#690: 환경 공격 지급 접점, 줄 환경 공격 id, 화면이 없을 때 자동 수령할지를 정한다. BossChestSpawner가 부른다.</summary>
        public void ConfigureRewardFlow(IBossChestEnvironmentGrant grant, int environmentAttackIdToGrant, bool autoClaimWhenNoScreen)
        {
            environmentGrant = grant;
            environmentAttackId = environmentAttackIdToGrant;
            autoClaimWithoutScreen = autoClaimWhenNoScreen;
        }

        public bool TryOpen()
        {
            if (!CanOpen) return false;

            // 새 흐름: 확인 화면이 구독했거나, 화면(새·기존)이 하나도 없고 자동 수령이 켜져 있을 때.
            if (RewardOffered != null || (autoClaimWithoutScreen && SelectionRequested == null)) return OpenOffered();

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

        private bool OpenOffered()
        {
            var info = new BossChestOpenInfo(SpawnIndex, Position, Tier, rewardProgress);
            var context = BossChestRules.BuildRewardContext(info, environmentAttackId);
            BossChestRewardSession session = null;
            session = new BossChestRewardSession(context, () => ConfirmOffered(session, info, context), () => DismissOffered(session));
            currentSession = session;
            selectionActive = true;
            selectionDeferred = false;

            if (RewardOffered != null)
            {
                RewardOffered.Invoke(this, session);
                return true;
            }

            // 화면 없음: 자동 수령. 코인·HP 지급이 실패하면 상자를 잠근 채로 두지 않는다(세션이 밖에 없어 다시 열 수 없기 때문).
            // 잠금(selectionActive)을 풀고 세션을 버려 E로 다시 열 수 있게 한다. IsOpened가 false라 CanOpen이 true로 돌아가고,
            // 이미 넣은 코인·HP는 rewardProgress에 남아 있어 재시도에서 어댑터가 건너뛴다(중복 지급 없음).
            // 재시도는 E 입력 한 번에 한 번뿐이라 반복·로그 폭주가 없다. 환경 공격만 막힌 경우(EnvironmentBlocked)는 ConfirmOffered가 이미 보류 처리했다.
            var result = ConfirmOffered(session, info, context);
            if (result == BossChestConfirmResult.RewardFailed)
            {
                currentSession = null;
                selectionActive = false;
                selectionDeferred = false;
                return false;
            }

            return true;
        }

        private BossChestConfirmResult ConfirmOffered(BossChestRewardSession session, BossChestOpenInfo info, BossChestRewardContext context)
        {
            if (this == null) return BossChestConfirmResult.NotActive; // 새 판 등으로 상자가 지워진 뒤 늦은 확인
            if (rewardsClaimed) return BossChestConfirmResult.AlreadyClaimed;
            if (IsConsumed || session != currentSession || !selectionActive) return BossChestConfirmResult.NotActive;

            if (!IsOpened)
            {
                // 코인·HP. 일부만 성공하면 진행 기록으로 이미 넣은 만큼 건너뛰고 다시 Confirm할 수 있다.
                var completed = true;
                try { completed = rewardSpawner == null || rewardSpawner.SpawnRewards(info); }
                catch (Exception exception) { completed = false; Debug.LogException(exception, this); }
                if (!BossChestRules.IsRewardDelivered(completed)) return BossChestConfirmResult.RewardFailed;

                IsOpened = true;
                Opened?.Invoke(this, info);
            }

            if (context.HasEnvironmentAttack && !environmentGranted)
            {
                var granted = false;
                try { granted = environmentGrant != null && environmentGrant.TryGrant(context.EnvironmentAttackId); }
                catch (Exception exception) { Debug.LogException(exception, this); }

                if (!granted)
                {
                    // 환경 공격만 못 넣었다. 코인·HP는 이미 지급됐으므로 보류해 두고 E로 다시 열면 환경 공격만 다시 시도한다.
                    selectionActive = false;
                    selectionDeferred = true;
                    currentSession = null;
                    return BossChestConfirmResult.EnvironmentBlocked;
                }

                environmentGranted = true;
            }

            rewardsClaimed = true;
            currentSession = null;
            CompleteSelection();
            return BossChestConfirmResult.Claimed;
        }

        private void DismissOffered(BossChestRewardSession session)
        {
            if (session != currentSession || !selectionActive || rewardsClaimed) return;
            currentSession = null;
            selectionActive = false;
            selectionDeferred = true;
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
