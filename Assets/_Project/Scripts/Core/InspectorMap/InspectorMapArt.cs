using System;
using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.InspectorMap
{
    [CreateAssetMenu(menuName = "SoulShift/Map/Inspector Observation Art")]
    public sealed class InspectorMapArt : ScriptableObject
    {
        public EnemyDefinition inspectorEnemy;
        public Sprite[] ground = Array.Empty<Sprite>();
        public Sprite treeA, treeB, crescentArch, eyeShrine;
        public Sprite stump, eyeStone, fern, rubble, leaves, pavingArc, root, column, moss;
        public Sprite plateDormant, plateActive, trackThree;
        [Tooltip("발판을 밟는 순간 눌림(plateActive) 전에 잠깐 보이는 '눌리는 중' 그림(#770). 비우면 바로 눌림 그림을 보인다.")]
        public Sprite platePressing;
        [Tooltip("Optional Hunter-only sensor visuals. Original Inspector art leaves this empty.")]
        public GameObject sensorPrefab;
        public Material spriteMaterial;

        [Tooltip("발판을 밟았을 때 머리 위에 띄우는 느낌표(#636). 비우면 고리만 보인다.")]
        public Sprite stepAlert;

        public bool Validate(out string error)
        {
            if (inspectorEnemy == null || ground == null || ground.Length != 256)
            { error = "Inspector enemy and 16x16 connected tile field are required."; return false; }
            foreach (var sprite in ground)
                if (sprite == null || sprite.rect.width != 32 || sprite.rect.height != 32 || sprite.pixelsPerUnit != 32)
                { error = "Every ground tile must be 32x32 at 32 PPU."; return false; }
            foreach (var sprite in new[] { treeA, treeB, crescentArch, eyeShrine, stump, eyeStone, fern, rubble,
                leaves, pavingArc, root, column, moss, plateDormant, plateActive, trackThree })
                if (sprite == null || sprite.pixelsPerUnit != 32)
                { error = "Observation forest sprites are missing or have invalid PPU."; return false; }
            error = null; return true;
        }
    }
}
