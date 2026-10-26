using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills
{
    [DisallowMultipleComponent]
    public sealed class SkillInventory : MonoBehaviour
    {
        public const int Capacity = 10;

        // Runtime state belongs to this component, never to the shared definition asset.
        private readonly SkillSlot[] slots = new SkillSlot[Capacity];

        public int Count { get; private set; }
        public bool IsFull => Count == Capacity;
        public IReadOnlyList<SkillSlot> Slots => Array.AsReadOnly(slots);
        public event Action Changed;

        public bool TryGetSlot(int slotIndex, out SkillSlot slot)
        {
            slot = default;
            if (slotIndex < 0 || slotIndex >= Capacity) return false;
            slot = slots[slotIndex];
            return true;
        }

        public int FindSlotIndex(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return -1;
            for (var i = 0; i < Capacity; i++)
                if (!slots[i].IsEmpty
                    && string.Equals(slots[i].Definition.Id, skillId, StringComparison.Ordinal))
                    return i;
            return -1;
        }

        /// <summary>
        /// Stores a new skill in the first empty slot. This is a storage operation,
        /// not a pickup/level-up policy. Failures leave the inventory unchanged.
        /// </summary>
        public bool TryStore(SkillDefinition definition, int level, out int slotIndex)
        {
            slotIndex = -1;
            if (definition == null || !definition.TryGetLevelData(level, out _)
                || FindSlotIndex(definition.Id) >= 0 || IsFull)
                return false;

            for (var i = 0; i < Capacity; i++)
            {
                if (!slots[i].IsEmpty) continue;
                slots[i] = new SkillSlot(definition, level);
                Count++;
                slotIndex = i;
                Changed?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Acquires a new skill at level 1 or upgrades an owned skill in place.
        /// An owned ID keeps its original definition. Replacement and max-level
        /// decisions are returned to the caller without consuming the offered skill.
        /// slotIndex is the affected/owned slot, or -1 when no slot is selected.
        /// </summary>
        public SkillAcquisitionResult Acquire(SkillDefinition definition, out int slotIndex)
        {
            slotIndex = -1;
            if (definition == null || !definition.IsValid)
                return SkillAcquisitionResult.InvalidDefinition;

            var ownedIndex = FindSlotIndex(definition.Id);
            if (ownedIndex >= 0)
            {
                var owned = slots[ownedIndex];
                // Shared assets may be edited while playing. Do not mutate invalid data.
                if (!owned.Definition.TryGetLevelData(owned.Level, out _))
                    return SkillAcquisitionResult.InvalidDefinition;

                slotIndex = ownedIndex;
                if (owned.Level == SkillDefinition.MaxLevel)
                    return EvaluateMaxLevelReacquisition();

                slots[ownedIndex] = new SkillSlot(owned.Definition, owned.Level + 1);
                Changed?.Invoke();
                return SkillAcquisitionResult.LeveledUp;
            }

            if (IsFull) return SkillAcquisitionResult.ReplacementRequired;

            return TryStore(definition, 1, out slotIndex)
                ? SkillAcquisitionResult.Acquired
                : SkillAcquisitionResult.InvalidDefinition;
        }

        // Team decision pending: no automatic discard, replacement or compensation.
        // Keep max-level reacquisition policy isolated here until it is agreed.
        private static SkillAcquisitionResult EvaluateMaxLevelReacquisition()
        {
            return SkillAcquisitionResult.MaxLevelPolicyRequired;
        }

        /// <summary>
        /// Removes one uniformly selected occupied slot, regardless of its level.
        /// A calls this once after confirming a body-to-soul transition, never for
        /// direct body changes. Returns the removed snapshot and its former index.
        /// An empty inventory returns false, -1 and an empty snapshot without notification.
        /// </summary>
        public bool TryLoseRandomSkill(out int slotIndex, out SkillSlot lostSkill)
        {
            slotIndex = -1;
            lostSkill = default;
            if (Count == 0) return false;

            var occupiedIndex = UnityEngine.Random.Range(0, Count);
            for (var i = 0; i < Capacity; i++)
            {
                if (slots[i].IsEmpty) continue;
                if (occupiedIndex-- != 0) continue;

                slotIndex = i;
                lostSkill = slots[i];
                slots[i] = default;
                Count--;
                Changed?.Invoke();
                return true;
            }
            return false;
        }

        /// <summary>D calls this when starting a new run; body changes do not reset slots.</summary>
        public void ResetInventory()
        {
            if (Count == 0) return;
            Array.Clear(slots, 0, Capacity);
            Count = 0;
            Changed?.Invoke();
        }

        [ContextMenu("Log Skill Slots")]
        private void LogSkillSlots()
        {
            for (var i = 0; i < Capacity; i++)
            {
                var slot = slots[i];
                Debug.Log(slot.IsEmpty ? $"Slot {i}: Empty"
                    : $"Slot {i}: {slot.Definition.Id}, Level {slot.Level}", this);
            }
        }
    }
}
