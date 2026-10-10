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
