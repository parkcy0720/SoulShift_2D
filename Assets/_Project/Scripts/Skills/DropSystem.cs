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

        // D calls explicitly for a new run, including while this component is disabled.
        public void ResetForNewRun()
        {
            foreach (var item in spawned)
            {
                if (item == null) continue;
                item.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(item.gameObject);
                else DestroyImmediate(item.gameObject);
            }
            spawned.Clear();
        }

        private static bool IsFinite(Vector3 position) => IsFinite(position.x)
            && IsFinite(position.y) && IsFinite(position.z);
        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
