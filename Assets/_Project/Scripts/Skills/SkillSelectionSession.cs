using System;
using System.Collections.Generic;
using Random = UnityEngine.Random;

namespace SoulShift.Skills
{
    public enum SkillSelectionState
    {
        Idle,
        Choosing,
        Replacing,
        Completed,
        Cancelled,
        LookupFailed,
        EmptyCandidatesPolicyRequired,
        MaxLevelPolicyRequired,
        Invalidated,
        /// <summary>스킬이 가득 찬 채 빙의했을 때, 선택창 전에 "버리시겠습니까?"를 묻는 상태. 버리면 Choosing, 취소하면 Cancelled.</summary>
        DiscardPromptRequired
    }

    /// <summary>
    /// C owns selection data and commands. D owns UI and pause reasons.
    /// Commands require the ID captured when the UI was opened, never a freshly read ID.
    /// Dispose when the owner is destroyed; disabling the UI must not discard a choice.
    /// </summary>
    public sealed class SkillSelectionSession : IDisposable
    {
        private static readonly IReadOnlyList<SkillDefinition> Empty =
            Array.AsReadOnly(Array.Empty<SkillDefinition>());
        private readonly SkillInventory inventory;
        private readonly int visibleCandidateCount;
        private IReadOnlyList<SkillDefinition> sourceCandidates = Empty;
        private readonly List<SkillDefinition> eligibleCandidates = new List<SkillDefinition>();
        private long replacementRequestVersion;
        private bool promptDiscardWhenFull;
        private bool executing;
        private bool disposed;

        /// <summary>AD-SK01(#428): 모든 후보가 만렙일 때 코인 지급액. 100에서 10으로 줄였다(시험값).</summary>
        public const int DefaultCoinReward = 10;
        public const int RerollCoinCost = 10;

        public long SessionId { get; private set; }
        public string BodyId { get; private set; }
        public SkillSelectionState State { get; private set; }
        public SkillCandidateLookupResult LookupResult { get; private set; }
        public IReadOnlyList<SkillDefinition> Candidates { get; private set; } = Empty;
        /// <summary>Positive reward configured by C, captured for this session owner.</summary>
        public int EmptyCandidateCoinReward { get; }
        /// <summary>Only a nonempty valid pool exhausted by owned Lv10 skills earns coins.</summary>
        public bool HasCoinReward => !disposed && inventory != null && State == SkillSelectionState.EmptyCandidatesPolicyRequired
            && AllSourceCandidatesAtMaxLevel();
        public event Action Changed;

        public SkillSelectionSession(SkillInventory inventory, int emptyCandidateCoinReward = DefaultCoinReward)
            : this(inventory, emptyCandidateCoinReward, int.MaxValue) { }

        public SkillSelectionSession(SkillInventory inventory, int emptyCandidateCoinReward, int visibleCandidateCount)
        {
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));
            if (emptyCandidateCoinReward <= 0)
                throw new ArgumentOutOfRangeException(nameof(emptyCandidateCoinReward));
            if (visibleCandidateCount <= 0)
                throw new ArgumentOutOfRangeException(nameof(visibleCandidateCount));
            this.inventory = inventory;
            this.visibleCandidateCount = visibleCandidateCount;
            EmptyCandidateCoinReward = emptyCandidateCoinReward;
            inventory.Changed += OnInventoryChanged;
        }

        /// <summary>
        /// A new confirmed possession supersedes the old offer, never the owned skills.
        /// <paramref name="promptDiscardWhenFull"/>이 true이고 스킬이 가득 찬 채 새 칸이 필요한 후보가 있으면,
        /// 선택창 전에 버릴지 먼저 묻는 DiscardPromptRequired로 시작한다(빙의 직후 경로 전용, 2026-12-04 결정).
        /// </summary>
        public bool TryBegin(string bodyId, BodySkillCandidateCatalog catalog, bool promptDiscardWhenFull = false)
        {
            if (disposed || executing || HasForeignReplacement()) return false;
            ClearOwnedReplacement();
            SessionId++;
            BodyId = bodyId;
            this.promptDiscardWhenFull = promptDiscardWhenFull;
            Candidates = Empty;
            sourceCandidates = Empty;
            eligibleCandidates.Clear();
            IReadOnlyList<SkillDefinition> snapshot = Empty;
            LookupResult = catalog == null ? SkillCandidateLookupResult.InvalidConfiguration
                : catalog.GetCandidates(bodyId, out snapshot);
            sourceCandidates = snapshot;
            if (LookupResult == SkillCandidateLookupResult.Success)
            {
                foreach (var definition in snapshot)
                    if (!IsAtMaxLevel(definition)) eligibleCandidates.Add(definition);
                Candidates = DrawCandidates();
            }
            State = LookupResult != SkillCandidateLookupResult.Success ? SkillSelectionState.LookupFailed
                : Candidates.Count == 0 ? SkillSelectionState.EmptyCandidatesPolicyRequired
                // 가득 찬 채 새 칸이 필요한 후보가 있으면 선택창 전에 버릴지 먼저 묻는다(2026-12-04 결정).
                : RequiresDiscardPrompt() ? SkillSelectionState.DiscardPromptRequired
                : SkillSelectionState.Choosing;
            Changed?.Invoke();
            return true;
        }

        public bool HasRerollChoices => State == SkillSelectionState.Choosing
            && eligibleCandidates.Count > visibleCandidateCount;

        public bool CanReroll(long sessionId, CoinWallet wallet) =>
            CanCommand(sessionId) && HasRerollChoices && !HasForeignReplacement()
            && wallet != null && wallet.Balance >= RerollCoinCost;

        /// <summary>Draws a fresh offer and invalidates clicks captured for the previous cards.</summary>
        public bool TryReroll(long sessionId, CoinWallet wallet)
        {
            if (!CanReroll(sessionId, wallet)) return false;

            executing = true;
            var paid = true;
            try
            {
                paid = wallet.TrySpend(RerollCoinCost);
                return paid;
            }
            finally
            {
                try
                {
                    if (paid)
                    {
                        // Wallet listeners run synchronously and may change the inventory.
                        eligibleCandidates.RemoveAll(IsAtMaxLevel);
                        Candidates = DrawCandidates(excludeCurrentOffer: true);
                        SessionId++;
                        if (Candidates.Count == 0)
                            State = SkillSelectionState.EmptyCandidatesPolicyRequired;
                        else if (RequiresDiscardPrompt())
                            State = SkillSelectionState.DiscardPromptRequired;
                    }
                }
                finally { executing = false; }
                if (paid) Changed?.Invoke();
            }
        }

        private IReadOnlyList<SkillDefinition> DrawCandidates(bool excludeCurrentOffer = false)
        {
            var pool = eligibleCandidates.ToArray();
            if (pool.Length <= visibleCandidateCount) return Array.AsReadOnly(pool);

            // Partial Fisher–Yates samples without replacement. Retry the previous set
            // during a reroll so a paid roll visibly changes at least one card.
            SkillDefinition[] offer;
            do
            {
                for (var i = 0; i < visibleCandidateCount; i++)
                {
                    var next = Random.Range(i, pool.Length);
                    (pool[i], pool[next]) = (pool[next], pool[i]);
                }
                offer = new SkillDefinition[visibleCandidateCount];
                Array.Copy(pool, offer, offer.Length);
            } while (excludeCurrentOffer && HasSameCards(offer));
            return Array.AsReadOnly(offer);
        }

        private bool HasSameCards(SkillDefinition[] offer)
        {
            if (offer.Length != Candidates.Count) return false;
            foreach (var candidate in Candidates)
                if (Array.IndexOf(offer, candidate) < 0) return false;
            return true;
        }

        private bool RequiresDiscardPrompt() => promptDiscardWhenFull && inventory.IsFull && AnyCandidateNeedsNewSlot();

        // 이미 가진 스킬은 칸 없이 레벨만 오르므로, 모두 가진 스킬이면 버릴 필요가 없다.
        private bool AnyCandidateNeedsNewSlot()
        {
            foreach (var definition in Candidates)
                if (inventory.FindSlotIndex(definition.Id) < 0) return true;
            return false;
        }

        /// <summary>
        /// 가득 참 확인에서 버릴 스킬 한 칸을 비우고 선택창(Choosing)으로 넘어간다. 후보는 그대로다.
        /// DiscardPromptRequired가 아니거나 빈 칸이면 false.
        /// </summary>
        public bool TryDiscardForSelection(long sessionId, int slotIndex, out SkillSlot discarded)
        {
            discarded = default;
            if (!CanCommand(sessionId) || State != SkillSelectionState.DiscardPromptRequired) return false;
            executing = true;
            try
            {
                if (!inventory.TryDiscardAt(slotIndex, out discarded)) return false;
                State = SkillSelectionState.Choosing;
            }
            finally { executing = false; }
            Changed?.Invoke();
            return true;
        }

        /// <summary>가득 참 확인에서 취소한다. 스킬을 버리지도 새로 받지도 않고, 같은 빙의에서는 선택창이 다시 열리지 않는다.</summary>
        public bool TryCancelDiscardPrompt(long sessionId)
        {
            if (!CanCommand(sessionId) || State != SkillSelectionState.DiscardPromptRequired) return false;
            State = SkillSelectionState.Cancelled;
            Changed?.Invoke();
            return true;
        }

        /// <summary>True means the offered choice was processed; inspect result and State for policy holds.</summary>
        public bool TrySelect(long sessionId, int candidateIndex,
            out SkillAcquisitionResult result, out int slotIndex)
        {
            result = SkillAcquisitionResult.InvalidDefinition;
            slotIndex = -1;
            if (!CanCommand(sessionId) || (State != SkillSelectionState.Choosing
                && State != SkillSelectionState.MaxLevelPolicyRequired)
                || candidateIndex < 0 || candidateIndex >= Candidates.Count || HasForeignReplacement())
                return false;

            executing = true;
            try
            {
                var selected = Candidates[candidateIndex];
                result = inventory.Acquire(selected, out slotIndex);
                switch (result)
                {
                    case SkillAcquisitionResult.Acquired:
                    case SkillAcquisitionResult.LeveledUp:
                        State = SkillSelectionState.Completed;
                        break;
                    case SkillAcquisitionResult.ReplacementRequired:
                        if (!inventory.TryBeginReplacement(selected)) return false;
                        replacementRequestVersion = inventory.ReplacementRequestVersion;
                        State = SkillSelectionState.Replacing;
                        break;
                    case SkillAcquisitionResult.MaxLevelPolicyRequired:
                        State = SkillSelectionState.MaxLevelPolicyRequired;
                        break;
                    default:
                        return false;
                }
            }
            finally { executing = false; }
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// D sends the ID captured when opening the screen and the C-owned wallet.
        /// Missing wallet/overflow preserves the offer for retry. Completion precedes wallet
        /// callbacks, so exceptions or reentrant clicks cannot pay the same offer twice.
        /// Wallet listener exceptions propagate after the session completion notification.
        /// </summary>
        public bool TrySelectCoinReward(long sessionId, CoinWallet wallet)
        {
            if (!CanCommand(sessionId) || !HasCoinReward || wallet == null
                || HasForeignReplacement()) return false;

            executing = true;
            State = SkillSelectionState.Completed;
            var accepted = true;
            try
            {
                accepted = wallet.TryAdd(EmptyCandidateCoinReward);
                return accepted;
            }
            finally
            {
                if (!accepted) State = SkillSelectionState.EmptyCandidatesPolicyRequired;
                executing = false;
                if (accepted) Changed?.Invoke();
            }
        }

        private bool IsAtMaxLevel(SkillDefinition definition)
        {
            if (definition == null || !definition.IsValid) return false;
            var index = inventory.FindSlotIndex(definition.Id);
            return index >= 0 && inventory.TryGetSlot(index, out var slot)
                && slot.Level == SkillDefinition.MaxLevel;
        }

        private bool AllSourceCandidatesAtMaxLevel()
        {
            if (sourceCandidates.Count == 0) return false;
            foreach (var definition in sourceCandidates)
                if (!IsAtMaxLevel(definition)) return false;
            return true;
        }

        public bool TryConfirmReplacement(long sessionId, int slotIndex, out SkillSlot removed)
        {
            removed = default;
            if (!CanCommand(sessionId) || State != SkillSelectionState.Replacing) return false;
            if (!OwnsPendingReplacement())
            {
                Invalidate();
                return false;
            }
            executing = true;
            try
            {
                if (!inventory.TryConfirmReplacement(slotIndex, out removed)) return false;
                replacementRequestVersion = 0;
                State = SkillSelectionState.Completed;
            }
            finally { executing = false; }
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// AD-SK02(#428): 일반 선택창(후보 1~5장)을 닫고 이번 선택만 포기한다. 스킬·코인 지급 없음, 빙의·보유 스킬 유지.
        /// 세션 상태가 Cancelled가 되므로 같은 빙의에서 선택창이 다시 열리지 않는다.
        /// 코인 선택지만 있는 화면(EmptyCandidatesPolicyRequired)은 취소할 수 없다(AD-SK01).
        /// 10슬롯 교체 화면의 취소(TryCancelReplacement)와는 별개다.
        /// </summary>
        public bool TryCancelSelection(long sessionId)
        {
            if (!CanCommand(sessionId) || State != SkillSelectionState.Choosing) return false;
            State = SkillSelectionState.Cancelled;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Replacement cancellation (FR-S04): drops only the new skill; kept separate from TryCancelSelection.</summary>
        public bool TryCancelReplacement(long sessionId)
        {
            if (!CanCommand(sessionId) || State != SkillSelectionState.Replacing) return false;
            if (!OwnsPendingReplacement())
            {
                Invalidate();
                return false;
            }
            ClearOwnedReplacement();
            State = SkillSelectionState.Cancelled;
            Changed?.Invoke();
            return true;
        }

        /// <summary>D calls for a new run, including when the inventory is already empty.</summary>
        public bool TryResetForNewRun()
        {
            if (disposed || executing) return false;
            executing = true;
            try
            {
                ClearOwnedReplacement();
                SessionId++;
                BodyId = null;
                Candidates = Empty;
                sourceCandidates = Empty;
                eligibleCandidates.Clear();
                LookupResult = default;
                State = SkillSelectionState.Idle;
                inventory.ResetInventory();
            }
            finally { executing = false; }
            Changed?.Invoke();
            return true;
        }

        /// <summary>Owner state changed (e.g. body lost or died). This grants no reward and clears no owned slot.</summary>
        public bool TryInvalidate(long sessionId)
        {
            if (!CanCommand(sessionId) || State == SkillSelectionState.Idle
                || State == SkillSelectionState.Completed || State == SkillSelectionState.Cancelled
                || State == SkillSelectionState.Invalidated) return false;
            Invalidate();
            return true;
        }

        private bool CanCommand(long sessionId) => !disposed && inventory != null && !executing && SessionId == sessionId;
        private bool OwnsPendingReplacement() => replacementRequestVersion != 0
            && inventory.PendingReplacement != null
            && inventory.ReplacementRequestVersion == replacementRequestVersion;
        private bool HasForeignReplacement() => inventory.PendingReplacement != null
            && !OwnsPendingReplacement();

        private void ClearOwnedReplacement()
        {
            if (OwnsPendingReplacement())
                inventory.CancelReplacement();
            replacementRequestVersion = 0;
        }

        private void OnInventoryChanged()
        {
            if (executing || disposed) return;
            if (State == SkillSelectionState.Choosing || State == SkillSelectionState.Replacing
                || State == SkillSelectionState.MaxLevelPolicyRequired
                || State == SkillSelectionState.EmptyCandidatesPolicyRequired
                || State == SkillSelectionState.DiscardPromptRequired) Invalidate();
        }

        private void Invalidate()
        {
            ClearOwnedReplacement();
            State = SkillSelectionState.Invalidated;
            Changed?.Invoke();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            inventory.Changed -= OnInventoryChanged;
            ClearOwnedReplacement();
            Changed = null;
        }
    }
}
