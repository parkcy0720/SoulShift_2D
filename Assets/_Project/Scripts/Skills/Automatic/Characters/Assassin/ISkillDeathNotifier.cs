using System;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Confirmed death only. Despawn, disable, reset, and body changes must not raise this event.</summary>
    public interface ISkillDeathNotifier
    {
        event Action<Vector2> SkillDied;
        /// <summary>End of the current target lifetime without death (disable, pooling, reset or body change).</summary>
        event Action SkillDeathInvalidated;
    }
}
