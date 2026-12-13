using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace SoulShift.Skills
{
    internal readonly struct DropSnapshot
    {
        internal readonly DropItem Item;
        private readonly ulong version;
        internal DropSnapshot(DropItem item) { Item = item; version = item.Version; }
        internal bool IsCurrent => Item != null && Item.Version == version && Item.IsAvailable;
    }

    [DisallowMultipleComponent]
    public sealed class DropSystem : MonoBehaviour
    {
        [SerializeField, Tooltip("루트가 비활성인 전용 DropItem Prefab. 초기화한 뒤 활성화합니다.")]
        private DropItem itemPrefab;
        private readonly List<DropItem> spawned = new List<DropItem>();
        private readonly List<DropItem> pooled = new List<DropItem>();
        private readonly List<DropItem> fading = new List<DropItem>();

        [FormerlySerializedAs("rejectedPotionFadeSeconds")]
        [SerializeField, Min(0.01f), Tooltip("물약이 생성된 순간부터 이 시간(게임 초) 동안 선형으로 투명해진 뒤 사라집니다. 사라지기 전에는 회복 가능한 육체가 획득할 수 있습니다.")]
        private float potionFadeSeconds = 10f;
        private bool resetting;
        private ulong runVersion;

        /// <summary>
        /// Raised after a successful collection and pool return. Carries copied values,
        /// never a pooled item reference. Rejected/throwing requests and old runs do not notify.
        /// Listener failures are logged independently and cannot undo a collection.
        /// </summary>
        public event Action<DropCollectionSnapshot> Collected;

        // Inactive storage is retained across runs; destroying this owner destroys its children.
        public int PooledCount
        {
            get { pooled.RemoveAll(item => item == null); return pooled.Count; }
        }

        public int Count
        {
            get
            {
                spawned.RemoveAll(item => item == null);
                return spawned.Count;
            }
        }

        private void Update() => AdvanceFading(Time.deltaTime);

        /// <summary>
        /// Advances the fade-out of spawned potions by scaled game seconds. Alpha falls linearly
        /// from 1 to 0 and the potion is returned to the pool (not collected) at 0. Zero or
        /// invalid time, and a reset in progress, change nothing.
        /// </summary>
        public void AdvanceFading(float deltaSeconds)
        {
            if (!(deltaSeconds > 0f) || float.IsInfinity(deltaSeconds) || resetting) return;
            var duration = potionFadeSeconds > 0f && !float.IsInfinity(potionFadeSeconds)
                ? potionFadeSeconds : 10f;
            for (var i = fading.Count - 1; i >= 0; i--)
            {
                if (i >= fading.Count) continue;
                var item = fading[i];
                if (item == null || !item.IsFading) { fading.RemoveAt(i); continue; }
                if (item.IsClaimed) continue; // a pickup request is in progress
                if (!item.AdvanceFade(deltaSeconds, duration)) continue;
                spawned.Remove(item);
                ReturnItem(item); // also removes it from the fading list
            }
        }

        private void BeginFade(DropItem item)
        {
            if (item == null || item.IsFading || !item.IsInitialized || !spawned.Contains(item)) return;
            item.BeginFade();
            fading.Add(item);
        }

        public bool TrySpawn(DropDefinition definition, Vector3 position, out DropItem item)
            => TrySpawn(definition, position, out item, false);

        /// <summary>
        /// persistent가 true이면 물약도 페이드·소멸하지 않는다(보스 상자 보상, §18.6). 기본 오버로드는 false라 기존 동작 그대로다.
        /// </summary>
        public bool TrySpawn(DropDefinition definition, Vector3 position, out DropItem item, bool persistent)
        {
            item = null;
            if (resetting || !isActiveAndEnabled || definition == null || !definition.IsValid
                || itemPrefab == null || itemPrefab.gameObject.activeSelf || !IsFinite(position))
                return false;

            item = TakeItem();
            item.transform.SetParent(transform, false);
            item.transform.SetPositionAndRotation(position, Quaternion.identity);
            item.transform.localScale = itemPrefab.transform.localScale;
            item.enabled = itemPrefab.enabled;
            item.Initialize(definition);
            spawned.Add(item);
            if (item.Kind == DropKind.Potion && !persistent) BeginFade(item);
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

        /// <summary>
        /// Creates the configured rewards, primary first, and returns the successful spawn count.
        /// CoinAndOptionalPotion always plans a coin and may additionally plan a potion.
        /// A new run started by a spawn callback suppresses remaining rewards from the old run.
        /// </summary>
        public int SpawnRewardsFromSettings(DropSettings settings, float sample, Vector3 position)
        {
            if (settings == null || !settings.TryChooseRewards(sample, out var first, out var second)) return 0;
            var version = runVersion;
            if (!TrySpawn(first, position, out _)) return 0;
            if (second != null && version == runVersion && TrySpawn(second, position, out _)) return 2;
            return 1;
        }

        private DropItem TakeItem()
        {
            for (var i = pooled.Count - 1; i >= 0; i--)
            {
                var candidate = pooled[i];
                if (candidate == null) { pooled.RemoveAt(i); continue; }
                if (candidate.Template != itemPrefab) continue;
                pooled.RemoveAt(i);
                return candidate;
            }
            var item = Instantiate(itemPrefab, transform);
            item.Template = itemPrefab;
            return item;
        }

        internal void CopyItemsTo(List<DropSnapshot> destination, Plane[] awakePlanes = null,
            float margin = 0f)
        {
            destination.Clear();
            foreach (var item in spawned)
            {
                if (item == null) continue;
                // Conservative world-space padding around the drop origin, including depth.
                // Camera movement is evaluated again next pass; no stale sleeping flag survives
                // a reset or pooled reuse. This scan remains O(N), without per-item Updates.
                if (awakePlanes != null && !GeometryUtility.TestPlanesAABB(awakePlanes,
                    new Bounds(item.transform.position, Vector3.one * margin * 2f))) continue;
                destination.Add(new DropSnapshot(item));
            }
        }

        internal bool TryCollectCoin(DropItem item, CoinWallet wallet)
        {
            if (!isActiveAndEnabled || item == null || wallet == null
                || !spawned.Contains(item) || item.Kind != DropKind.Coin || !item.TryClaim())
                return false;

            // Claim before Changed can call another collector. A rejected add keeps the reward.
            // CoinWallet invokes Changed after committing the balance: even a listener exception
            // must retire that paid reward rather than allow it to pay twice.
            var collected = new DropCollectionSnapshot(item.Kind, item.Amount, item.transform.position);
            var collectionRun = runVersion;
            var accepted = true;
            try
            {
                accepted = wallet.TryAdd(item.Amount);
            }
            finally
            {
                if (accepted)
                {
                    spawned.Remove(item);
                    ReturnItem(item);
                }
                else if (item != null)
                {
                    item.ReleaseClaim();
                    // A reset can retire the item while a payout is in progress.
                    if (!item.IsInitialized) ReturnItem(item);
                }
            }
            if (accepted) NotifyCollected(collected, collectionRun);
            return accepted;
        }

        internal bool TryCollectPotion(DropItem item, PotionReceiver receiver)
        {
            if (!isActiveAndEnabled || item == null || receiver == null
                || !receiver.isActiveAndEnabled || !spawned.Contains(item)
                || item.Kind != DropKind.Potion || !item.TryClaim()) return false;

            // Reserve through recovery callbacks, including reset and another collector.
            // As with committed coin callbacks, an indeterminate throwing request must
            // not be replayed. Explicit rejection alone releases the reward for retry.
            var collected = new DropCollectionSnapshot(item.Kind, item.Amount, item.transform.position);
            var collectionRun = runVersion;
            var accepted = true;
            try
            {
                accepted = receiver.TryReceivePotion(item.Amount);
            }
            finally
            {
                if (accepted)
                {
                    spawned.Remove(item);
                    ReturnItem(item);
                }
                else if (item != null)
                {
                    item.ReleaseClaim();
                    if (!item.IsInitialized) ReturnItem(item);
                    // Rejection preserves the potion's original spawn-time expiry.
                }
            }
            if (accepted) NotifyCollected(collected, collectionRun);
            return accepted;
        }

        private void NotifyCollected(DropCollectionSnapshot collected, ulong collectionRun)
        {
            var listeners = Collected;
            if (listeners == null) return;
            foreach (Action<DropCollectionSnapshot> listener in listeners.GetInvocationList())
            {
                // A payout, pool callback or earlier listener may have started a new run.
                if (this == null || collectionRun != runVersion) break;
                try { listener(collected); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
        }

        // D calls explicitly for a new run, including while this component is disabled.
        public void ResetForNewRun()
        {
            if (resetting) return;
            resetting = true;
            unchecked { runVersion++; }
            try
            {
                // Detach the list before OnDisable callbacks. Claimed items stay reserved
                // until collection exits, so its finally cannot retire a reused reward.
                var previous = spawned.ToArray();
                spawned.Clear();
                fading.Clear();
                foreach (var item in previous)
                {
                    if (item == null) continue;
                    if (item.IsClaimed)
                    {
                        item.Retire();
                        item.gameObject.SetActive(false);
                    }
                    else ReturnItem(item);
                }
            }
            finally { resetting = false; }
        }

        private void ReturnItem(DropItem item)
        {
            if (item == null) return;
            fading.Remove(item);
            item.Retire();
            item.gameObject.SetActive(false);
            if (item != null) pooled.Add(item);
        }

        private static bool IsFinite(Vector3 position) => IsFinite(position.x)
            && IsFinite(position.y) && IsFinite(position.z);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
