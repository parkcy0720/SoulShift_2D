using UnityEngine;

namespace SoulShift.Skills
{
    /// <summary>The integration layer reads player/game state; Skills does not own it.</summary>
    public abstract class DropCollectionSource : MonoBehaviour
    {
        public abstract bool CanCollect { get; }
        public virtual bool CanCollectPotion => CanCollect;
        public virtual Vector3 Position => transform.position;
    }
}
