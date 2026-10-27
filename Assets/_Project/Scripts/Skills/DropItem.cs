using UnityEngine;

namespace SoulShift.Skills
{
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class DropItem : MonoBehaviour
    {
        // Runtime snapshots: editing a definition cannot change an already spawned reward.
        public DropKind Kind { get; private set; }
        public int Amount { get; private set; }
        public bool IsInitialized { get; private set; }

        internal void Initialize(DropDefinition definition)
        {
            Kind = definition.Kind;
            Amount = definition.Amount;
            GetComponent<SpriteRenderer>().sprite = definition.Sprite;
            IsInitialized = true;
        }
    }
}
