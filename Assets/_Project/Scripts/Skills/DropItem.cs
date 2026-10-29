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
        private bool claimed;
        internal bool IsClaimed => claimed;
        internal ulong Version { get; private set; }
        internal DropItem Template { get; set; }
        internal bool IsAvailable => IsInitialized && !claimed && isActiveAndEnabled;

        internal bool TryClaim()
        {
            if (!IsAvailable) return false;
            claimed = true;
            return true;
        }

        internal void ReleaseClaim() => claimed = false;
        internal void Retire() { claimed = true; IsInitialized = false; }

        internal void Initialize(DropDefinition definition)
        {
            unchecked { Version++; }
            Kind = definition.Kind;
            Amount = definition.Amount;
            GetComponent<SpriteRenderer>().sprite = definition.Sprite;
            IsInitialized = true;
            claimed = false;
        }
    }
}
