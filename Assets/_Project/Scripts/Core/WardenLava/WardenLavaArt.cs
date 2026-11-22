using System;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.WardenLava
{
    [CreateAssetMenu(menuName = "SoulShift/Map/Warden Lava Art")]
    public sealed class WardenLavaArt : ScriptableObject
    {
        public EnemyDefinition wardenEnemy;
        public Sprite[] ground = Array.Empty<Sprite>();
        public Sprite[] lavaInterior = Array.Empty<Sprite>();
        public Sprite[] lavaByMask = new Sprite[256];
        public Sprite[] mossByMask = new Sprite[256];
        public Sprite[] slateByMask = new Sprite[256];
        public Landmark[] landmarks = Array.Empty<Landmark>();
        public Texture2D moltenMaterial;
        public Texture2D basaltMaterial;

        [Serializable]
        public sealed class Landmark
        {
            public Sprite sprite;
            public Vector2 normalizedPosition;
        }

        public bool Validate(out string error)
        {
            if (moltenMaterial == null || basaltMaterial == null || !moltenMaterial.isReadable || !basaltMaterial.isReadable)
            { error = "Readable v2 lava and basalt materials are required. Run Build and Install."; return false; }
            if (ground == null || ground.Length != 4 || lavaInterior == null || lavaInterior.Length != 4)
            { error = "Four ground and lava interior variations are required."; return false; }
            foreach (var sprite in ground) if (!ValidSprite(sprite)) { error = "Missing/invalid 32px ground sprite."; return false; }
            foreach (var sprite in lavaInterior) if (!ValidSprite(sprite)) { error = "Missing/invalid lava interior sprite."; return false; }
            foreach (var table in new[] { lavaByMask, mossByMask, slateByMask })
            {
                if (table == null || table.Length != 256) { error = "A 256-slot canonical mask table is required."; return false; }
                for (var m = 0; m < 256; m++)
                    if (LavaTileGeometry.NormalizeMask(m) == m && !ValidSprite(table[m]))
                    { error = "Missing/invalid canonical tile: " + m.ToString("X2"); return false; }
            }
            foreach (var landmark in landmarks)
                if (landmark == null || landmark.sprite == null) { error = "Missing landmark sprite."; return false; }
            error = null; return true;
        }

        private static bool ValidSprite(Sprite sprite) => sprite != null && Mathf.Approximately(sprite.pixelsPerUnit, 32) && sprite.rect.width == 32 && sprite.rect.height == 32;
    }
}
