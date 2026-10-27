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
        private long replacementRequestVersion;
        private bool executing;
        private bool disposed;

        public long SessionId { get; private set; }
        public string BodyId { get; private set; }
        public SkillSelectionState State { get; private set; }
        public SkillCandidateLookupResult LookupResult { get; private set; }
        public IReadOnlyList<SkillDefinition> Candidates { get; private set; } = Empty;
        public event Action Changed;

        public SkillSelectionSession(SkillInventory inventory)
        {
            if (inventory == null) throw new ArgumentNullException(nameof(inventory));
            this.inventory = inventory;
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
            IReadOnlyList<SkillDefinition> snapshot = Empty;
            LookupResult = catalog == null ? SkillCandidateLookupResult.InvalidConfiguration
                : catalog.GetCandidates(bodyId, out snapshot);
            Candidates = snapshot;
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

        /// <summary>Only replacement cancellation is a settled game rule. No generic skip-selection policy.</summary>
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

        private bool CanCommand(long sessionId) => !disposed && !executing && SessionId == sessionId;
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
                || State == SkillSelectionState.MaxLevelPolicyRequired) Invalidate();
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
