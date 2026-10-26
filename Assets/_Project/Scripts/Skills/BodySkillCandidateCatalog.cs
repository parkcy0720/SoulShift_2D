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

        internal static bool IsValidBodyId(string value)
        {
            return !string.IsNullOrWhiteSpace(value)
                && string.Equals(value, value.Trim(), StringComparison.Ordinal);
        }

        internal bool IsValid => GetValidationError() == null;

        internal string GetValidationError()
        {
            if (!IsValidBodyId(bodyId)) return "Body Id가 비었거나 앞뒤 공백이 있습니다.";
            if (candidates == null) return "Candidates 배열이 null입니다.";
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < candidates.Length; i++)
            {
                var skill = candidates[i];
                if (skill == null || !skill.IsValid)
                    return $"Candidates[{i}]의 스킬 참조 또는 정의가 잘못되었습니다.";
                if (!ids.Add(skill.Id)) return $"Candidates[{i}]의 스킬 ID '{skill.Id}'가 중복됩니다.";
            }
            return null;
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
        /// empty list. Only the requested entry is validated; duplicate matching IDs
        /// are rejected. IsValid and OnValidate inspect the complete catalog.
        /// </summary>
        public SkillCandidateLookupResult GetCandidates(
            string bodyId, out IReadOnlyList<SkillDefinition> candidates)
        {
            candidates = Array.AsReadOnly(Array.Empty<SkillDefinition>());
            if (!BodySkillCandidates.IsValidBodyId(bodyId)) return SkillCandidateLookupResult.InvalidBodyId;
            if (bodies == null) return SkillCandidateLookupResult.InvalidConfiguration;

            BodySkillCandidates match = null;

            foreach (var body in bodies)
            {
                if (body == null || !string.Equals(body.BodyId, bodyId, StringComparison.Ordinal)) continue;
                if (match != null) return SkillCandidateLookupResult.InvalidConfiguration;
                match = body;
            }
            if (match == null) return SkillCandidateLookupResult.BodyNotConfigured;
            if (!match.IsValid) return SkillCandidateLookupResult.InvalidConfiguration;
            candidates = match.CreateSnapshot();
            return SkillCandidateLookupResult.Success;
        }

        private void OnValidate()
        {
            if (bodies == null)
            {
                Debug.LogWarning($"{name}: Bodies 배열이 null입니다.", this);
                return;
            }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (var i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i];
                var error = body == null ? "육체 항목이 null입니다." : body.GetValidationError();
                if (body != null && !ids.Add(body.BodyId))
                    error = $"Body Id '{body.BodyId}'가 중복됩니다.";
                if (error != null)
                    Debug.LogWarning($"{name}: Bodies[{i}] ({body?.BodyId}): {error}", this);
            }
        }
    }
}
