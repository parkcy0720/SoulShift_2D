using System;
using UnityEngine;

namespace SoulShift.HunterRuins
{
    /// <summary>영혼 사냥꾼 마력 유적(#551)이 쓰는 PNG 스프라이트 모음. 규칙·위치는 갖지 않는다.</summary>
    [CreateAssetMenu(menuName = "SoulShift/Map/Hunter Ruins Art")]
    public sealed class HunterRuinsArt : ScriptableObject
    {
        [Tooltip("원본 행 우선(좌상단부터) 16×16 연결 필드. Unity Y-up 배치에서는 행을 뒤집어 쓴다.")]
        public Sprite[] ground = Array.Empty<Sprite>();
        public Sprite astralArch, obeliskGate, marbleColumn, brokenColumn, balustrade, bookshelfLectern, armillaryRing, crystalPedestal;
        public Sprite columnDrum, marbleRubble, stoneFragments, booksScrolls, flagstonePatch;
        public Sprite conduitStraight, conduitCorner, conduitJunction;
        [Tooltip("생성 예고 문양 프레임(영구 바닥 장식이 아니라 회차마다 만들고 지우는 효과).")]
        public Sprite[] telegraph = Array.Empty<Sprite>();
        [Tooltip("폭발·소멸 프레임.")]
        public Sprite[] burst = Array.Empty<Sprite>();

        public Sprite Get(HunterRuinsProp prop)
        {
            switch (prop)
            {
                case HunterRuinsProp.AstralArch: return astralArch;
                case HunterRuinsProp.ObeliskGate: return obeliskGate;
                case HunterRuinsProp.MarbleColumn: return marbleColumn;
                case HunterRuinsProp.BrokenColumn: return brokenColumn;
                case HunterRuinsProp.Balustrade: return balustrade;
                case HunterRuinsProp.BookshelfLectern: return bookshelfLectern;
                case HunterRuinsProp.ArmillaryRing: return armillaryRing;
                case HunterRuinsProp.CrystalPedestal: return crystalPedestal;
                case HunterRuinsProp.ColumnDrum: return columnDrum;
                case HunterRuinsProp.MarbleRubble: return marbleRubble;
                case HunterRuinsProp.StoneFragments: return stoneFragments;
                case HunterRuinsProp.BooksScrolls: return booksScrolls;
                case HunterRuinsProp.FlagstonePatch: return flagstonePatch;
                case HunterRuinsProp.ConduitStraight: return conduitStraight;
                case HunterRuinsProp.ConduitCorner: return conduitCorner;
                case HunterRuinsProp.ConduitJunction: return conduitJunction;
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
            foreach (HunterRuinsProp prop in Enum.GetValues(typeof(HunterRuinsProp)))
            {
                var sprite = Get(prop);
                if (sprite == null || sprite.pixelsPerUnit != 32) { error = "Missing or non-32PPU ruins sprite: " + prop; return false; }
            }

            if (telegraph == null || telegraph.Length != 4 || burst == null || burst.Length != 4)
            { error = "Four telegraph frames and four burst frames are required."; return false; }
            foreach (var frame in telegraph) if (frame == null || frame.pixelsPerUnit != 32) { error = "Invalid telegraph frame."; return false; }
            foreach (var frame in burst) if (frame == null || frame.pixelsPerUnit != 32) { error = "Invalid burst frame."; return false; }
            error = null; return true;
        }
    }
}
