using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>원본 알파로 구한 발 위치와 육체별 안정된 발밑 중심. 걷는 발/방향에 따라 불꽃 중심을 흔들지 않는다.</summary>
    public sealed class PlayerSpriteFootAnchors : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public Sprite sprite;
            public Vector2 localPoint;
            public Vector2 stablePoint;
        }

        [SerializeField] private Entry[] entries = Array.Empty<Entry>();
        private Dictionary<Sprite, Vector2> lookup;

        public bool TryGet(Sprite sprite, out Vector2 point)
        {
            point = Vector2.zero;
            if (sprite == null) return false;
            if (lookup == null)
            {
                lookup = new Dictionary<Sprite, Vector2>();
                foreach (var entry in entries)
                    if (entry.sprite != null) lookup[entry.sprite] = entry.stablePoint;
            }
            return lookup.TryGetValue(sprite, out point);
        }

        private void OnEnable() => lookup = null;

#if UNITY_EDITOR
        public void SetEntriesForEditor(Entry[] value)
        {
            entries = value;
            lookup = null;
        }
#endif
    }
}
