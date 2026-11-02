using System;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Read-only bridge to the owning player's/game's state. No HP or pause state is duplicated.</summary>
    public abstract class AutoSkillSource : MonoBehaviour
    {
        /// <summary>Common progress gate (pause, owner alive, game running). False freezes cooldown and every in-flight effect.</summary>
        public abstract bool CanSimulate { get; }
        public virtual bool IsRuntimeValid => true;
        /// <summary>Interrupt pending enemy warnings on pause/status, independently of new-cast distance.</summary>
        public virtual bool CanMaintainWarning => CanSimulate;
        public virtual bool IsEnemyCaster => false;
        public virtual MonoBehaviour ResolveLeapReceiver() => null;

        /// <summary>
        /// Gate for starting a new cast only. While false, the cooldown timer is held and no new cast starts, but effects already
        /// in flight keep advancing (while <see cref="CanSimulate"/> is true). Default true, so the player path is unchanged.
        /// </summary>
        public virtual bool CanStartNewCast => true;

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
