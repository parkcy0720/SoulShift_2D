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
        public SkillDefinition PendingReplacement { get; private set; }
        /// <summary>Increases on each successful new request, even for the same skill. Never reset per run.</summary>
        public long ReplacementRequestVersion { get; private set; }
        public event Action Changed;

        /// <summary>
        /// Copies current-level effects in slot/definition order. Empty effect lists
        /// contribute no entries. Invalid or destroyed owned definitions fail the
        /// whole query with an empty result. No state, events or policies are changed.
        /// Capture again after Changed; earlier results remain independent snapshots.
        /// </summary>
        public bool TryCaptureEffects(out IReadOnlyList<SkillEffectSnapshot> effects)
        {
            effects = Array.Empty<SkillEffectSnapshot>();
            var result = new List<SkillEffectSnapshot>();
            for (var i = 0; i < Capacity; i++)
            {
                var slot = slots[i];
                // A destroyed Unity asset compares equal to null but is still an owned slot.
                if (slot.Level == 0) continue;
                if (slot.Definition == null
                    || !slot.Definition.TryGetLevelData(slot.Level, out var data))
                    return false;

                foreach (var effect in data.Effects)
                    result.Add(new SkillEffectSnapshot(i, slot.Definition.Id, slot.Level,
                        effect.EffectId, effect.Value));
            }
            effects = result.AsReadOnly();
            return true;
        }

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
                NotifyInventoryChanged();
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
                NotifyInventoryChanged();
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
        /// Holds an unowned offer while D shows the replacement UI. No slot changes
        /// until confirmation. Cancel the current offer before starting another one.
        /// </summary>
        public bool TryBeginReplacement(SkillDefinition definition)
        {
            if (PendingReplacement != null || !IsFull || definition == null
                || !definition.IsValid || FindSlotIndex(definition.Id) >= 0)
                return false;

            checked { ReplacementRequestVersion++; }
            PendingReplacement = definition;
            return true;
        }

        /// <summary>
        /// Replaces one occupied slot with the pending skill at level 1 and returns
        /// the removed snapshot. Invalid requests preserve slots and the pending offer.
        /// Any successful inventory mutation invalidates the pending offer.
        /// </summary>
        public bool TryConfirmReplacement(int slotIndex, out SkillSlot replacedSkill)
        {
            replacedSkill = default;
            var definition = PendingReplacement;
            if (!IsFull || slotIndex < 0 || slotIndex >= Capacity
                || slots[slotIndex].IsEmpty || definition == null
                || !definition.IsValid || FindSlotIndex(definition.Id) >= 0)
                return false;

            replacedSkill = slots[slotIndex];
            slots[slotIndex] = new SkillSlot(definition, 1);
            NotifyInventoryChanged();
            return true;
        }

        /// <summary>Discards only the offered skill; does not undo possession or notify the HUD.</summary>
        public void CancelReplacement()
        {
            PendingReplacement = null;
        }

        private void NotifyInventoryChanged()
        {
            CancelReplacement();
            Changed?.Invoke();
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
                NotifyInventoryChanged();
                return true;
            }
            return false;
        }

        /// <summary>
        /// 스킬이 가득 찬 상태로 빙의했을 때 플레이어가 버리기로 고른 한 칸을 비운다(가득 참 확인 화면, 모든 빌드).
        /// 빈 칸이거나 범위 밖이면 false이고 아무것도 바꾸지 않는다. 세션이 호출하며 인벤토리 변경 알림은 평소대로 나간다.
        /// </summary>
        public bool TryDiscardAt(int slotIndex, out SkillSlot discarded)
        {
            discarded = default;
            if (slotIndex < 0 || slotIndex >= Capacity || slots[slotIndex].IsEmpty) return false;

            discarded = slots[slotIndex];
            slots[slotIndex] = default;
            Count--;
            NotifyInventoryChanged();
            return true;
        }

        /// <summary>
        /// Removes the skill in one occupied slot and returns the removed snapshot. Other slots keep
        /// their indices. Used by the QA developer window (#393); gameplay skill loss uses TryLoseRandomSkill.
        /// Active effects stop through the normal Changed path. Editor/development builds only.
        /// </summary>
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryRemoveAt(int slotIndex, out SkillSlot removedSkill)
        {
            removedSkill = default;
            if (slotIndex < 0 || slotIndex >= Capacity || slots[slotIndex].IsEmpty) return false;

            removedSkill = slots[slotIndex];
            slots[slotIndex] = default;
            Count--;
            NotifyInventoryChanged();
            return true;
        }

        /// <summary>
        /// Sets the level of one occupied slot. The level must be valid for the owned definition
        /// (1..MaxLevel). Used by the QA developer window (#393); pickups keep using Acquire. Editor/development builds only.
        /// </summary>
        public bool TrySetLevel(int slotIndex, int level)
        {
            if (slotIndex < 0 || slotIndex >= Capacity) return false;
            var slot = slots[slotIndex];
            if (slot.IsEmpty || slot.Level == level || !slot.Definition.TryGetLevelData(level, out _)) return false;

            slots[slotIndex] = new SkillSlot(slot.Definition, level);
            NotifyInventoryChanged();
            return true;
        }
#endif

        /// <summary>D calls this when starting a new run; body changes do not reset slots.</summary>
        public void ResetInventory()
        {
            CancelReplacement();
            if (Count == 0) return;
            Array.Clear(slots, 0, Capacity);
            Count = 0;
            NotifyInventoryChanged();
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
