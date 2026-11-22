using System;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace SoulShift.HunterMapAssets
{
    /// <summary>Art-only catalog. No encounter rules, random selection or scene registration.</summary>
    [CreateAssetMenu(menuName = "SoulShift/Map/Hunter Art Catalog")]
    public sealed class HunterMapArt : ScriptableObject
    {
        public string mapKind;
        public Vector2Int groundGrid = new Vector2Int(16, 16);
        [Tooltip("PNG row-major order: top-left first. Flip row index when painting Unity's Y-up cells.")]
        public Sprite[] ground = Array.Empty<Sprite>();
        public Tile[] groundTiles = Array.Empty<Tile>();
        public NamedSprite[] props = Array.Empty<NamedSprite>();
        public Texture2D moltenMaterial, bankMaterial;
        public Sprite[] molten = Array.Empty<Sprite>();
        public Tile[] moltenTiles = Array.Empty<Tile>();
        [Tooltip("Canonical neighbor masks only. Normalize using LavaTileGeometry before lookup.")]
        public Sprite[] shoreByMask = new Sprite[256];
        public Sprite[] haloFrames = Array.Empty<Sprite>(), wispFrames = Array.Empty<Sprite>();
        public AnimationClip haloLoop, wispLoop;
        public Material spriteMaterial;

        [Serializable]
        public sealed class NamedSprite
        {
            public string key;
            public Sprite sprite;
            public GameObject prefab;
        }

        public Sprite Find(string key)
        {
            foreach (var prop in props) if (prop.key == key) return prop.sprite;
            return null;
        }
    }
}
