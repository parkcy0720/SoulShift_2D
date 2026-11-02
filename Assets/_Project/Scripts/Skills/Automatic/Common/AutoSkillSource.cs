using System;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Read-only bridge to the owning player's/game's state. No HP or pause state is duplicated.</summary>
    public abstract class AutoSkillSource : MonoBehaviour
    {
        /// <summary>Legacy combined gate. New integrations should put action restrictions in CanCast.</summary>
        public abstract bool CanSimulate { get; }

        /// <summary>New casts and their cooldown clock. Stun, knockback and activation range belong here.</summary>
        public virtual bool CanCast => CanSimulate;

        /// <summary>Existing effects only. Common pause, owner lifetime and reset policy belong here.</summary>
        public virtual bool CanAdvanceEffects => CanSimulate;

        /// <summary>Opt in explicitly; a missing external level never falls back to player slots.</summary>
        public virtual bool UsesExternalSkillLevel => false;

        /// <summary>Read at execution time. The skill validates that its definition contains this level.</summary>
        public virtual bool TryGetSkillLevel(out int level)
        {
            level = 0;
            return false;
        }
        public event Action ResetRequested;

        /// <summary>Optional read-only world-space map limit supplied by the integration adapter.</summary>
        public virtual bool TryGetPlayableArea(out Rect area)
        {
            area = default;
            return false;
        }

        /// <summary>D's explicit new-run request. Also deliver this while the source is disabled.</summary>
        public void RequestReset()
        {
            // A broken optional observer must not leave other skills from the previous run alive.
            var handlers = ResetRequested;
            if (handlers == null) return;
            foreach (Action handler in handlers.GetInvocationList())
            {
                try { handler(); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
        }
    }
}
