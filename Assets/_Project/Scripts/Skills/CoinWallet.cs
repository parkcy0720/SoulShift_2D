using System;
using UnityEngine;

namespace SoulShift.Skills
{
    /// <summary>Owns coins for one run. Pickup eligibility belongs to the drop collector.</summary>
    [DisallowMultipleComponent]
    public sealed class CoinWallet : MonoBehaviour
    {
        public int Balance { get; private set; }

        /// <summary>Raised once after an actual balance change. Read Balance to refresh the HUD.</summary>
        public event Action Changed;

        /// <summary>
        /// Adds the entire positive amount or rejects it without changing the balance.
        /// int.MaxValue is a storage limit, not a gameplay cap; overflow never consumes a pickup.
        /// </summary>
        public bool TryAdd(int amount)
        {
            if (amount <= 0 || amount > int.MaxValue - Balance) return false;

            Balance += amount;
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Spends the whole positive amount or rejects it without changing the balance.
        /// A zero price is allowed and changes nothing.
        /// </summary>
        public bool TrySpend(int amount)
        {
            if (amount < 0 || amount > Balance) return false;
            if (amount == 0) return true;

            Balance -= amount;
            Changed?.Invoke();
            return true;
        }

        /// <summary>D calls this for a new run, including while the component is inactive.</summary>
        public void ResetForNewRun()
        {
            if (Balance == 0) return;

            Balance = 0;
            Changed?.Invoke();
        }
    }
}
