using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills
{
    [DisallowMultipleComponent]
    public sealed class DropSystem : MonoBehaviour
    {
        [SerializeField, Tooltip("루트가 비활성인 전용 DropItem Prefab. 초기화한 뒤 활성화합니다.")]
        private DropItem itemPrefab;
        private readonly List<DropItem> spawned = new List<DropItem>();

        public int Count
        {
            get
            {
                spawned.RemoveAll(item => item == null);
                return spawned.Count;
            }
        }

        public bool TrySpawn(DropDefinition definition, Vector3 position, out DropItem item)
        {
            item = null;
            if (!isActiveAndEnabled || definition == null || !definition.IsValid
                || itemPrefab == null || itemPrefab.gameObject.activeSelf || !IsFinite(position))
                return false;

            item = Instantiate(itemPrefab, position, Quaternion.identity, transform);
            item.Initialize(definition);
            spawned.Add(item);
            item.gameObject.SetActive(true);
            return true;
        }

        public bool TrySpawnFromSettings(DropSettings settings, float sample, Vector3 position,
            out DropItem item)
        {
            item = null;
            return settings != null && settings.TryChoose(sample, out var definition)
                && TrySpawn(definition, position, out item);
        }

        internal void CopyItemsTo(List<DropItem> destination)
        {
            destination.Clear();
            destination.AddRange(spawned);
        }

        internal bool TryCollectCoin(DropItem item, CoinWallet wallet)
        {
            if (!isActiveAndEnabled || item == null || wallet == null
                || !spawned.Contains(item) || item.Kind != DropKind.Coin || !item.TryClaim())
                return false;

            // Claim before Changed can call another collector. A rejected add keeps the reward.
            // CoinWallet invokes Changed after committing the balance: even a listener exception
            // must retire that paid reward rather than allow it to pay twice.
            var accepted = true;
            try
            {
                accepted = wallet.TryAdd(item.Amount);
                return accepted;
            }
            finally
            {
                if (accepted)
                {
                    spawned.Remove(item);
                    RemoveItem(item);
                }
                else if (item != null) item.ReleaseClaim();
            }
        }

        // D calls explicitly for a new run, including while this component is disabled.
        public void ResetForNewRun()
        {
            foreach (var item in spawned)
            {
                if (item == null) continue;
                RemoveItem(item);
            }
            spawned.Clear();
        }

        private static void RemoveItem(DropItem item)
        {
            if (item == null) return;
            item.Retire();
            item.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(item.gameObject);
            else DestroyImmediate(item.gameObject);
        }

        private static bool IsFinite(Vector3 position) => IsFinite(position.x)
            && IsFinite(position.y) && IsFinite(position.z);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
