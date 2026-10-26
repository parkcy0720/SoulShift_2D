using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills
{
    public enum SkillCandidateLookupResult
    {
        Success,
        InvalidBodyId,
        BodyNotConfigured,
        InvalidConfiguration
    }

    [Serializable]
    public sealed class BodySkillCandidates
    {
        [SerializeField, Tooltip("A의 BodyDefinition.Id와 정확히 같은 고유 ID")]
        private string bodyId;
        [SerializeField, Tooltip("표시할 원본 후보 목록. 개수·추첨·부족 처리는 별도 정책입니다.")]
        private SkillDefinition[] candidates = Array.Empty<SkillDefinition>();

        public string BodyId => bodyId;

        internal bool IsValid
        {
            get
            {
                if (string.IsNullOrWhiteSpace(bodyId) || candidates == null) return false;
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var skill in candidates)
                    if (skill == null || !skill.IsValid || !ids.Add(skill.Id)) return false;
                return true;
            }
        }

        // Copy the array so later Inspector edits cannot change a returned list.
        internal IReadOnlyList<SkillDefinition> CreateSnapshot()
        {
            return Array.AsReadOnly((SkillDefinition[])candidates.Clone());
        }
    }

    /// <summary>
    /// C-owned source candidates indexed by A's stable body ID. Lookup never
    /// mutates inventory, samples candidates or resolves acquisition policies.
    /// </summary>
    [CreateAssetMenu(fileName = "BodySkillCandidates", menuName = "Soul Shift/Skills/Body Skill Candidate Catalog")]
    public sealed class BodySkillCandidateCatalog : ScriptableObject
    {
        [SerializeField] private BodySkillCandidates[] bodies = Array.Empty<BodySkillCandidates>();

        public bool IsValid
        {
            get
            {
                if (bodies == null) return false;
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var body in bodies)
                    if (body == null || !body.IsValid || !ids.Add(body.BodyId)) return false;
                return true;
            }
        }

        /// <summary>
        /// Returns all configured candidates in Inspector order, including owned
        /// and max-level skills. Success with an empty list means an explicitly
        /// empty entry, not permission to skip selection. All failures return an
        /// empty list. Invalid configuration anywhere rejects the whole catalog.
        /// </summary>
        public SkillCandidateLookupResult GetCandidates(
            string bodyId, out IReadOnlyList<SkillDefinition> candidates)
        {
            candidates = Array.AsReadOnly(Array.Empty<SkillDefinition>());
            if (string.IsNullOrWhiteSpace(bodyId)) return SkillCandidateLookupResult.InvalidBodyId;
            if (!IsValid) return SkillCandidateLookupResult.InvalidConfiguration;

            foreach (var body in bodies)
            {
                if (!string.Equals(body.BodyId, bodyId, StringComparison.Ordinal)) continue;
                candidates = body.CreateSnapshot();
                return SkillCandidateLookupResult.Success;
            }
            return SkillCandidateLookupResult.BodyNotConfigured;
        }
    }
}
