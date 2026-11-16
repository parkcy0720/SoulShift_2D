using System;
using System.Collections.Generic;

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
        Invalidated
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
        private IReadOnlyList<SkillDefinition> sourceCandidates = Empty;
        private long replacementRequestVersion;
        private bool executing;
        private bool disposed;

        /// <summary>AD-SK01(#428): 모든 후보가 만렙일 때 코인 지급액. 100에서 10으로 줄였다(시험값).</summary>
        public const int DefaultCoinReward = 10;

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
        {
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));
            if (emptyCandidateCoinReward <= 0)
                throw new ArgumentOutOfRangeException(nameof(emptyCandidateCoinReward));
            this.inventory = inventory;
            EmptyCandidateCoinReward = emptyCandidateCoinReward;
            inventory.Changed += OnInventoryChanged;
        }

        /// <summary>A new confirmed possession supersedes the old offer, never the owned skills.</summary>
        public bool TryBegin(string bodyId, BodySkillCandidateCatalog catalog)
        {
            if (disposed || executing || HasForeignReplacement()) return false;
            ClearOwnedReplacement();
            SessionId++;
            BodyId = bodyId;
            Candidates = Empty;
            sourceCandidates = Empty;
            IReadOnlyList<SkillDefinition> snapshot = Empty;
            LookupResult = catalog == null ? SkillCandidateLookupResult.InvalidConfiguration
                : catalog.GetCandidates(bodyId, out snapshot);
            sourceCandidates = snapshot;
            if (LookupResult == SkillCandidateLookupResult.Success)
            {
                var eligible = new List<SkillDefinition>();
                foreach (var definition in snapshot)
                    if (!IsAtMaxLevel(definition)) eligible.Add(definition);
                Candidates = eligible.AsReadOnly();
            }
            State = LookupResult != SkillCandidateLookupResult.Success ? SkillSelectionState.LookupFailed
                : Candidates.Count == 0 ? SkillSelectionState.EmptyCandidatesPolicyRequired
                : SkillSelectionState.Choosing;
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
                || State == SkillSelectionState.EmptyCandidatesPolicyRequired) Invalidate();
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
