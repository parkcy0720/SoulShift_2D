using System;
using UnityEngine;

namespace SoulShift.HunterCemetery
{
    /// <summary>영혼 사냥꾼 공포 묘지(#550)가 쓰는 PNG 스프라이트 모음. 규칙·위치는 갖지 않는다.</summary>
    [CreateAssetMenu(menuName = "SoulShift/Map/Hunter Cemetery Art")]
    public sealed class HunterCemeteryArt : ScriptableObject
    {
        [Tooltip("원본 행 우선(좌상단부터) 16×16 연결 필드. Unity Y-up 배치에서는 행을 뒤집어 쓴다.")]
        public Sprite[] ground = Array.Empty<Sprite>();
        public Sprite cryptDoor, bellArch, deadTreeA, deadTreeB, openSarcophagus, coffinSlab;
        public Sprite smallHeadstone, crossHeadstone, scytheHeadstone, brokenCross;
        public Sprite graveMound, graveRubble, flagstonePatch, funeralFlowers, thornBush, bones;
        [Tooltip("낮고 옅은 안개 프레임(알파는 PNG에 이미 반영).")]
        public Sprite[] mist = Array.Empty<Sprite>();
        [Tooltip("은빛 영혼 입자 프레임(알파는 PNG에 이미 반영).")]
        public Sprite[] motes = Array.Empty<Sprite>();

        public Sprite Get(HunterCemeteryProp prop)
        {
            switch (prop)
            {
                case HunterCemeteryProp.CryptDoor: return cryptDoor;
                case HunterCemeteryProp.BellArch: return bellArch;
                case HunterCemeteryProp.DeadTreeA: return deadTreeA;
                case HunterCemeteryProp.DeadTreeB: return deadTreeB;
                case HunterCemeteryProp.OpenSarcophagus: return openSarcophagus;
                case HunterCemeteryProp.CoffinSlab: return coffinSlab;
                case HunterCemeteryProp.SmallHeadstone: return smallHeadstone;
                case HunterCemeteryProp.CrossHeadstone: return crossHeadstone;
                case HunterCemeteryProp.ScytheHeadstone: return scytheHeadstone;
                case HunterCemeteryProp.BrokenCross: return brokenCross;
                case HunterCemeteryProp.GraveMound: return graveMound;
                case HunterCemeteryProp.GraveRubble: return graveRubble;
                case HunterCemeteryProp.FlagstonePatch: return flagstonePatch;
                case HunterCemeteryProp.FuneralFlowers: return funeralFlowers;
                case HunterCemeteryProp.ThornBush: return thornBush;
                case HunterCemeteryProp.Bones: return bones;
                default: return null;
            }
        }

        public bool Validate(out string error)
        {
            if (ground == null || ground.Length != 256)
            { error = "16x16 connected ground field (256 sprites) is required."; return false; }
            foreach (var sprite in ground)
                if (sprite == null || sprite.rect.width != 32 || sprite.rect.height != 32 || sprite.pixelsPerUnit != 32)
                { error = "Every ground tile must be 32x32 at 32 PPU."; return false; }
            foreach (HunterCemeteryProp prop in Enum.GetValues(typeof(HunterCemeteryProp)))
            {
                var sprite = Get(prop);
                if (sprite == null || sprite.pixelsPerUnit != 32) { error = "Missing or non-32PPU cemetery sprite: " + prop; return false; }
            }
            if (mist == null || mist.Length != 4 || motes == null || motes.Length != 4)
            { error = "Four mist frames and four mote frames are required."; return false; }
            foreach (var frame in mist) if (frame == null || frame.pixelsPerUnit != 32) { error = "Invalid mist frame."; return false; }
            foreach (var frame in motes) if (frame == null || frame.pixelsPerUnit != 32) { error = "Invalid mote frame."; return false; }
            error = null; return true;
        }
    }
}
