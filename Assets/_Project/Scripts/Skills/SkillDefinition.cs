using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills
{
    [Serializable]
    public struct SkillEffectValue
    {
        [SerializeField] private string effectId;
        [SerializeField] private float value;

        public string EffectId => effectId;
        public float Value => value;
    }

    [Serializable]
    public sealed class SkillLevelData
    {
        [SerializeField, TextArea] private string description;
        [SerializeField] private SkillEffectValue[] effects = Array.Empty<SkillEffectValue>();

        public string Description => description;
        public IReadOnlyList<SkillEffectValue> Effects => Array.AsReadOnly(effects);

        internal bool IsValid
        {
            get
            {
                if (effects == null) return false;
                var ids = new HashSet<string>(StringComparer.Ordinal);
                foreach (var effect in effects)
                {
                    if (string.IsNullOrWhiteSpace(effect.EffectId)
                        || !ids.Add(effect.EffectId)
                        || float.IsNaN(effect.Value) || float.IsInfinity(effect.Value))
                        return false;
                }
                return true;
            }
        }
    }

    [CreateAssetMenu(fileName = "SkillDefinition", menuName = "Soul Shift/Skills/Skill Definition")]
    public sealed class SkillDefinition : ScriptableObject
    {
        public const int MaxLevel = 5;

        [SerializeField, Tooltip("표시 이름과 별개로 판정에 사용하는 고유 ID입니다. 실행 중 변경하지 않습니다.")]
        private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite icon;
        [SerializeField, Tooltip("Element 0~4는 레벨 1~5입니다. 효과 단위와 수치는 팀 합의에 맞춰 입력합니다.")]
        private SkillLevelData[] levels = CreateLevels();

        public string Id => id;
        public string DisplayName => displayName;
        public Sprite Icon => icon;

        // Empty effect lists are allowed for data-only placeholders; no effect is applied here.
        public bool IsValid
        {
            get
            {
                if (string.IsNullOrWhiteSpace(id) || levels == null || levels.Length != MaxLevel)
                    return false;
                foreach (var level in levels)
                    if (level == null || !level.IsValid) return false;
                return true;
            }
        }

        public bool TryGetLevelData(int level, out SkillLevelData data)
        {
            data = null;
            if (level < 1 || level > MaxLevel || !IsValid) return false;
            data = levels[level - 1];
            return true;
        }

        private void OnValidate()
        {
            if (levels == null) levels = CreateLevels();
            if (levels.Length != MaxLevel) Array.Resize(ref levels, MaxLevel);
            for (var i = 0; i < MaxLevel; i++)
                if (levels[i] == null) levels[i] = new SkillLevelData();
        }

        private static SkillLevelData[] CreateLevels()
        {
            var result = new SkillLevelData[MaxLevel];
            for (var i = 0; i < MaxLevel; i++) result[i] = new SkillLevelData();
            return result;
        }
    }
}
