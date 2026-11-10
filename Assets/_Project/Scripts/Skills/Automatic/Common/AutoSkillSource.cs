using System;
using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>Read-only bridge to the owning player's/game's state. No HP or pause state is duplicated.</summary>
    public abstract class AutoSkillSource : MonoBehaviour
    {
        /// <summary>Common progress gate: pause, owner alive and game running.</summary>
        public abstract bool CanSimulate { get; }
        /// <summary>Interrupt pending enemy warnings on pause/status, independently of new-cast distance.</summary>
        public virtual bool CanMaintainWarning => CanSimulate;
        public virtual bool IsEnemyCaster => false;
        public virtual MonoBehaviour ResolveLeapReceiver() => null;

        /// <summary>New casts and cooldown only. Action restrictions belong here; already-created effects keep running.</summary>
        public virtual bool CanStartNewCast => true;

        /// <summary>Existing effects. Defaults to the common progress gate.</summary>
        public virtual bool CanAdvanceEffects => CanSimulate;

        /// <summary>Confirmed end of the owner's lifetime, unlike a temporary pause or disable.</summary>
        public virtual bool IsTerminal => false;

        /// <summary>Opt in explicitly; a missing external level never falls back to player slots.</summary>
        public virtual bool UsesExternalSkillLevel => false;

        /// <summary>Read at execution time. The skill validates that its definition contains this level.</summary>
        public virtual bool TryGetSkillLevel(out int level)
        {
            level = 0;
            return false;
        }
        /// <summary>
        /// Ask the owner's HP owner to heal. The owner applies its own caps and state rules
        /// (soul, pause, max HP). Default: no healable owner (enemies, tests).
        /// </summary>
        public virtual bool TryHealOwner(float amount) => false;

        /// <summary>
        /// Ask the owner to apply a temporary basic-attack multiplier on behalf of <paramref name="effectOwner"/>.
        /// A value of 1 or less removes that owner's multiplier. Each owner keeps one value, so re-casting replaces
        /// instead of stacking. Default: no attacking owner (enemies, tests).
        /// </summary>
        public virtual bool TrySetOwnerAttackMultiplier(UnityEngine.Object effectOwner, float multiplier) => false;

        /// <summary>
        /// Multiplier applied to this owner's attack-skill "damage" values when a skill reads them (전장의 포효, 01 §16).
        /// Read at cast time, so an active cast keeps its snapshot. Enemy casters never use it. Default 1.
        /// </summary>
        public virtual float OwnerSkillDamageMultiplier => 1f;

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
