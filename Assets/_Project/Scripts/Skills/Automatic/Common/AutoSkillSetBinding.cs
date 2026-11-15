using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// Owns the wiring of all child player skills. Configure once on a persistent root;
    /// body changes and GameFlow pauses require no rebinding. Disabling this component
    /// detaches the children and clears effects; reenabling starts fresh cooldowns.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AutoSkillSetBinding : MonoBehaviour
    {
        [SerializeField] private SkillInventory inventory;
        [SerializeField] private AutoSkillSource source;
        [SerializeField, Tooltip("D가 지정한 적 전용 레이어. 0이면 연결하지 않습니다.")]
        private LayerMask targetLayers;
        private AutoSkillBehaviour[] boundSkills = Array.Empty<AutoSkillBehaviour>();
        private bool changing;
        private bool bound;

        public bool IsBound => bound && isActiveAndEnabled && inventory != null && source != null;
        public int BoundSkillCount => IsBound ? boundSkills.Length : 0;

        /// <summary>HUD read: cooldown of the bound child skill with this definition id.</summary>
        public bool TryGetCooldown(string skillId, out float remaining, out float interval)
        {
            remaining = 0f;
            interval = 0f;
            if (!IsBound || string.IsNullOrEmpty(skillId)) return false;
            foreach (var skill in boundSkills)
            {
                if (skill == null || skill.ConfiguredDefinition == null
                    || !string.Equals(skill.ConfiguredDefinition.Id, skillId, StringComparison.Ordinal)) continue;
                return skill.TryGetCooldown(out remaining, out interval);
            }
            return false;
        }

        private void OnEnable() => TryBind();
        private void OnDisable() => ClearBindings();
        private void OnDestroy() => ClearBindings();

        /// <summary>
        /// D calls after instantiation, or assigns the same three fields in the Inspector.
        /// Invalid/disabled configuration clears old bindings. A disabled set keeps the
        /// supplied references for its next OnEnable but returns false until actually bound.
        /// Do not call on possession or pause: rebinding intentionally resets all runtime effects.
        /// </summary>
        public bool Configure(SkillInventory ownerInventory, AutoSkillSource ownerSource, LayerMask layers)
        {
            if (changing) return false;
            inventory = ownerInventory;
            source = ownerSource;
            targetLayers = layers;
            return TryBind();
        }

        /// <summary>Explicitly apply Inspector or hierarchy changes made at runtime.</summary>
        public bool TryBind()
        {
            if (changing) return false;
            changing = true;
            try
            {
                ClearBindings();
                if (!isActiveAndEnabled || inventory == null || source == null
                    || source.UsesExternalSkillLevel || targetLayers.value == 0) return false;
                // Nested sets would compete for the same components. Each set owns its subtree.
                if (GetComponentsInChildren<AutoSkillSetBinding>(true).Length != 1) return false;
                var skills = GetComponentsInChildren<AutoSkillBehaviour>(true);
                if (skills.Length == 0) return false;
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var skill in skills)
                {
                    var definition = skill.ConfiguredDefinition;
                    if (definition == null || !definition.IsValid || !ids.Add(definition.Id)) return false;
                }

                boundSkills = skills;
                foreach (var skill in skills)
                {
                    if (!isActiveAndEnabled || inventory == null || source == null)
                    {
                        ClearBindings();
                        return false;
                    }
                    skill.Configure(inventory, source, skill.ConfiguredDefinition);
                    skill.SetTargetLayers(targetLayers);
                }
                bound = true;
                return true;
            }
            catch
            {
                ClearBindings();
                throw;
            }
            finally { changing = false; }
        }

        private void ClearBindings()
        {
            bound = false;
            // Detach the list first: cancelling an effect may reenter via external movement code.
            var previous = boundSkills;
            boundSkills = Array.Empty<AutoSkillBehaviour>();
            foreach (var skill in previous)
            {
                if (skill == null) continue;
                skill.Configure(null, null, skill.ConfiguredDefinition);
                skill.SetTargetLayers(0);
            }
        }
    }
}
