using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Optional A/B movement adapter. Multiplier 0.7 means 30% slow; receiver owns stacking and immunity.</summary>
    public interface ISkillSlowReceiver
    {
        bool TryApplySkillSlow(float speedMultiplier, float seconds, GameObject source);
    }
}
