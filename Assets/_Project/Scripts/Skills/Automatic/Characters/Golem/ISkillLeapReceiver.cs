using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>A/B owns the actor movement, collision checks and landing decision.</summary>
    public interface ISkillLeapReceiver
    {
        bool TryBeginLeap(Vector2 destination, out ISkillLeapOperation operation);
    }

    /// <summary>Optional collision-aware planning before a destination warning is displayed.</summary>
    public interface ISkillLeapDestinationResolver
    {
        bool TryResolveLeapDestination(Vector2 requested, out Vector2 destination);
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
