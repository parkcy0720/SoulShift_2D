using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>A/B adapter owns immunity, stun timing, movement and attack interruption.</summary>
    public interface ISkillStunReceiver
    {
        bool TryStun(float seconds, GameObject source);
    }
}
