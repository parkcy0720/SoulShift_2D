using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// Optional request to the target movement owner. A/B supplies its adapter;
    /// the skill never writes another system's transform, velocity, or movement state.
    /// </summary>
    public interface ISkillKnockbackReceiver
    {
        bool TryKnockback(Vector2 direction, float distance);
    }
}
