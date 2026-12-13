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
        public const int MaxLevel = 10;
        public const int EnemyMaxLevel = 3;

        [SerializeField, Tooltip("표시 이름과 별개로 판정에 사용하는 고유 ID입니다. 실행 중 변경하지 않습니다.")]
        private string id;
        [SerializeField] private string displayName;
        [SerializeField] private Sprite icon;
        [SerializeField, Tooltip("Element 0~9는 플레이어 레벨 1~10입니다.")]
        private SkillLevelData[] levels = CreateLevels();
        [SerializeField, Tooltip("적 전용 Lv1~3. 비어 있으면 공통 레벨 데이터를 사용합니다.")]
        private SkillLevelData[] enemyLevels = Array.Empty<SkillLevelData>();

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
                if (enemyLevels == null || (enemyLevels.Length != 0 && enemyLevels.Length != EnemyMaxLevel))
                    return false;
                foreach (var level in enemyLevels)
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

        public bool TryGetEnemyLevelData(int level, out SkillLevelData data)
        {
            data = null;
            if (!IsValid || level < 1 || level > EnemyMaxLevel) return false;
            if (enemyLevels.Length == 0) return TryGetLevelData(level, out data);
            data = enemyLevels[level - 1];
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
