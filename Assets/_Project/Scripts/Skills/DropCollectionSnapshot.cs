using UnityEngine;

namespace SoulShift.Skills
{
    /// <summary>Immutable presentation data for one accepted drop collection.</summary>
    public readonly struct DropCollectionSnapshot
    {
        public DropKind Kind { get; }
        /// <summary>Accepted reward request amount; not the actual HP restored.</summary>
        public int Amount { get; }
        /// <summary>World position at collection, before payout callbacks or pool reuse.</summary>
        public Vector3 Position { get; }

        internal DropCollectionSnapshot(DropKind kind, int amount, Vector3 position)
        {
            Kind = kind;
            Amount = amount;
            Position = position;
        }
    }
}
