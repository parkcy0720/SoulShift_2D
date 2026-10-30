namespace SoulShift.Skills
{
    /// <summary>One copied effect value, without aggregation or application policy.</summary>
    public readonly struct SkillEffectSnapshot
    {
        public int SlotIndex { get; }
        public string SkillId { get; }
        public int Level { get; }
        public string EffectId { get; }
        public float Value { get; }

        internal SkillEffectSnapshot(int slotIndex, string skillId, int level,
            string effectId, float value)
        {
            SlotIndex = slotIndex;
            SkillId = skillId;
            Level = level;
            EffectId = effectId;
            Value = value;
        }
    }
}
