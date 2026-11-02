using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>A/B owns the actor movement, collision checks and landing decision.</summary>
    public interface ISkillLeapReceiver
    {
        bool TryBeginLeap(Vector2 destination, out ISkillLeapOperation operation);
    }

    public enum SkillLeapProgress { Pending, Landed, Cancelled }

    /// <summary>
    /// C advances only during simulation and cancels on reset/loss/disable. The owner
    /// must return the actual landing location and distinguish cancellation from landing.
    /// </summary>
    public interface ISkillLeapOperation
    {
        SkillLeapProgress Advance(float deltaTime, out Vector2 landingPosition);
        void Cancel();
    }
}
