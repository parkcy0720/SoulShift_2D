using UnityEngine;

namespace SoulShift.Skills
{
    /// <summary>
    /// A implements recovery on the same player represented by DropCollectionSource.
    /// C does not own HP, the healing cap, or the full-HP consumption policy.
    /// </summary>
    public abstract class PotionReceiver : MonoBehaviour
    {
        /// <summary>
        /// Return true only after accepting this potion, false without changing HP.
        /// A false answer keeps the potion on the map without restarting its lifetime.
        /// All potions fade from spawn over DropSystem.potionFadeSeconds (default 10 s),
        /// then disappear. The potion stays collectable while it fades.
        /// The positive amount is the spawned reward snapshot, not a new HP value.
        /// Implementations must contain notification exceptions after committing recovery.
        /// If this call throws, the request is indeterminate and the drop is retired to
        /// prevent the same potion from healing twice.
        /// </summary>
        public abstract bool TryReceivePotion(int amount);
    }
}
