using System;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Read-only bridge to the owning player's/game's state. No HP or pause state is duplicated.</summary>
    public abstract class AutoSkillSource : MonoBehaviour
    {
        public abstract bool CanSimulate { get; }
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
