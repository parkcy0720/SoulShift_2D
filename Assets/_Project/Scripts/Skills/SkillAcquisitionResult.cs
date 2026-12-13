namespace SoulShift.Skills
{
    /// <summary>Only Acquired and LeveledUp mutate the inventory.</summary>
    public enum SkillAcquisitionResult
    {
        InvalidDefinition,
        Acquired,
        LeveledUp,
        ReplacementRequired,
        MaxLevelPolicyRequired
    }
}
