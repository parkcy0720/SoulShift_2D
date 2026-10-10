namespace SoulShift.Skills
{
    /// <summary>A read-only snapshot of one slot. The default value is an empty slot.</summary>
    public readonly struct SkillSlot
    {
        public SkillDefinition Definition { get; }
        public int Level { get; }
        public bool IsEmpty => Definition == null;

        internal SkillSlot(SkillDefinition definition, int level)
        {
            Definition = definition;
            Level = level;
        }
    }
}
