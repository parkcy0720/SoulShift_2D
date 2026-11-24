using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.HunterRuins
{
    public enum HunterRuinsProp
    {
        AstralArch, ObeliskGate, MarbleColumn, BrokenColumn, Balustrade, BookshelfLectern, ArmillaryRing, CrystalPedestal,
        ColumnDrum, MarbleRubble, StoneFragments, BooksScrolls, FlagstonePatch,
        ConduitStraight, ConduitCorner, ConduitJunction,
    }

    /// <summary>Floor는 바닥 장식·마력 배선, Low는 낮게 지나갈 수 있는 소품, Tall은 캐릭터와 같은 순서로 Y 정렬되는 구조물이다.</summary>
    public enum HunterRuinsLayer { Floor, Low, Tall }

    public readonly struct HunterRuinsPlacement
    {
        public readonly HunterRuinsProp Prop;
        public readonly Vector2 Position;   // 전투 영역 중심 기준(월드 유닛)
        public readonly bool Flip;
        public readonly float Rotation;     // 도(마력 배선 방향)

        public HunterRuinsPlacement(HunterRuinsProp prop, Vector2 position, bool flip, float rotation)
        {
            Prop = prop; Position = position; Flip = flip; Rotation = rotation;
        }

        public HunterRuinsLayer Layer => HunterRuinsLayout.LayerOf(Prop);
        public bool IsSolid => HunterRuinsLayout.IsSolid(Prop);
    }

    /// <summary>
    /// 마력 유적 배치 규칙(#551). 승인 시안 04-ruins-white-astrarium-v2를 기준 전투 영역 40×28(기존 용암·발판 Hunter 맵과 같은 크기, 중심 원점)에서
    /// 손으로 놓은 좌표로 갖고, 다른 크기에서는 가장자리 기준 비율로 늘이거나 줄인다. 규칙:
    /// - 천문 아치·수정 오벨리스크 문·기둥·난간·서가·천문 고리 같은 막는 구조물(IsSolid)은 외곽에만 둔다. 중앙 28×16은 넓고 평평하게 비운다.
    /// - 높은 단상·막힌 복도·중앙 장애물은 없다. 바닥 균열 같은 마모(돌 조각·잔해·돌판)와 마력 배선은 충돌체가 없는 바닥 장식이다.
    /// - 공격 예고 문양은 이 배치에 없다(영구 바닥 장식이 아니라 회차마다 생성·소멸하는 별도 효과).
    /// </summary>
    public static class HunterRuinsLayout
    {
        public static readonly Vector2 ReferenceSize = new Vector2(40f, 28f);
        public static readonly Rect ReferenceOpenCenter = new Rect(-14f, -8f, 28f, 16f);

        public static HunterRuinsLayer LayerOf(HunterRuinsProp prop)
        {
            switch (prop)
            {
                case HunterRuinsProp.AstralArch:
                case HunterRuinsProp.ObeliskGate:
                case HunterRuinsProp.MarbleColumn:
                case HunterRuinsProp.BrokenColumn:
                case HunterRuinsProp.Balustrade:
                case HunterRuinsProp.BookshelfLectern:
                case HunterRuinsProp.ArmillaryRing:
                case HunterRuinsProp.CrystalPedestal:
                    return HunterRuinsLayer.Tall;
                case HunterRuinsProp.ConduitStraight:
                case HunterRuinsProp.ConduitCorner:
                case HunterRuinsProp.ConduitJunction:
                case HunterRuinsProp.FlagstonePatch:
                case HunterRuinsProp.StoneFragments:
                    return HunterRuinsLayer.Floor;
                default:
                    return HunterRuinsLayer.Low;
            }
        }

        public static bool IsSolid(HunterRuinsProp prop) => LayerOf(prop) == HunterRuinsLayer.Tall;

        /// <summary>막는 구조물의 충돌 상자(발밑 피벗 기준 폭·높이). 기단·몸통 아래쪽만 막는다.</summary>
        public static bool TryGetCollider(HunterRuinsProp prop, out Vector2 size)
        {
            switch (prop)
            {
                case HunterRuinsProp.AstralArch: size = new Vector2(4.2f, 1.2f); return true;
                case HunterRuinsProp.ObeliskGate: size = new Vector2(3.8f, 1.3f); return true;
                case HunterRuinsProp.BookshelfLectern: size = new Vector2(3.0f, 1.1f); return true;
                case HunterRuinsProp.ArmillaryRing: size = new Vector2(3.0f, 1.0f); return true;
                case HunterRuinsProp.Balustrade: size = new Vector2(2.8f, .7f); return true;
                case HunterRuinsProp.MarbleColumn:
                case HunterRuinsProp.BrokenColumn:
                case HunterRuinsProp.CrystalPedestal: size = new Vector2(1f, .6f); return true;
                default: size = Vector2.zero; return false;
            }
        }

        private static HunterRuinsPlacement P(HunterRuinsProp prop, float x, float y, bool flip = false, float rotation = 0f) =>
            new HunterRuinsPlacement(prop, new Vector2(x, y), flip, rotation);

        private static readonly HunterRuinsPlacement[] Reference =
        {
            // 외곽 대형 구조물: 천문 아치(북서)·수정 오벨리스크 문(북동)·서가와 독서대(남서)·부서진 천문 고리(남동).
            P(HunterRuinsProp.AstralArch, -13.8f, 8.8f),
            P(HunterRuinsProp.ObeliskGate, 15.6f, 8.4f),
            P(HunterRuinsProp.BookshelfLectern, -16.2f, -11.2f),
            P(HunterRuinsProp.ArmillaryRing, 15.2f, -10.8f, true),

            // 기둥: 좌우 가장자리와 북·남쪽 모서리 근처.
            P(HunterRuinsProp.MarbleColumn, -18.9f, 5.8f),
            P(HunterRuinsProp.MarbleColumn, -19.1f, -4.6f),
            P(HunterRuinsProp.MarbleColumn, -8.6f, 10.6f),
            P(HunterRuinsProp.MarbleColumn, 8.8f, 10.4f),
            P(HunterRuinsProp.MarbleColumn, 18.8f, 4.2f),
            P(HunterRuinsProp.MarbleColumn, 18.9f, -3.2f),
            P(HunterRuinsProp.MarbleColumn, -10.0f, -10.4f),
            P(HunterRuinsProp.MarbleColumn, 11.0f, -11.9f),
            P(HunterRuinsProp.MarbleColumn, 19.2f, -8.0f),

            // 부러진 기둥·난간·수정 받침.
            P(HunterRuinsProp.BrokenColumn, -7.6f, 12.3f),
            P(HunterRuinsProp.BrokenColumn, 11.8f, 11.8f, true),
            P(HunterRuinsProp.BrokenColumn, 13.5f, -12.6f),
            P(HunterRuinsProp.BrokenColumn, -18.4f, -9.4f, true),
            P(HunterRuinsProp.Balustrade, -3.6f, 12.4f),
            P(HunterRuinsProp.Balustrade, 3.6f, 12.7f, true),
            P(HunterRuinsProp.CrystalPedestal, -10.4f, 12.0f),
            P(HunterRuinsProp.CrystalPedestal, 7.4f, 11.4f),
            P(HunterRuinsProp.CrystalPedestal, -17.0f, 3.0f),
            P(HunterRuinsProp.CrystalPedestal, 17.8f, -5.2f),
            P(HunterRuinsProp.CrystalPedestal, -12.4f, -9.6f),

            // 통과할 수 있는 낮은 잔해(막지 않는다).
            P(HunterRuinsProp.ColumnDrum, -5.8f, -12.6f),
            P(HunterRuinsProp.ColumnDrum, 4.8f, -13.0f, true),
            P(HunterRuinsProp.ColumnDrum, 14.2f, 5.4f),
            P(HunterRuinsProp.ColumnDrum, -14.6f, 11.4f, true),
            P(HunterRuinsProp.MarbleRubble, -2.4f, 10.4f),
            P(HunterRuinsProp.MarbleRubble, 12.8f, 8.8f, true),
            P(HunterRuinsProp.MarbleRubble, 7.8f, -12.2f),
            P(HunterRuinsProp.MarbleRubble, -15.2f, -4.2f, true),
            P(HunterRuinsProp.MarbleRubble, 1.0f, 13.0f),
            P(HunterRuinsProp.MarbleRubble, 17.6f, 9.8f),
            P(HunterRuinsProp.BooksScrolls, -13.6f, -10.2f),
            P(HunterRuinsProp.BooksScrolls, -17.8f, -7.8f, true),
            P(HunterRuinsProp.BooksScrolls, -9.8f, 8.6f),

            // 마모된 석판과 돌 조각(통행 가능한 바닥 표현).
            P(HunterRuinsProp.FlagstonePatch, -11.2f, 5.0f),
            P(HunterRuinsProp.FlagstonePatch, 9.8f, 6.0f, true),
            P(HunterRuinsProp.FlagstonePatch, -6.2f, -3.4f),
            P(HunterRuinsProp.FlagstonePatch, 4.6f, -5.8f, true),
            P(HunterRuinsProp.FlagstonePatch, 12.6f, -2.2f),
            P(HunterRuinsProp.FlagstonePatch, -13.4f, -6.0f, true),
            P(HunterRuinsProp.StoneFragments, -3.8f, 6.8f),
            P(HunterRuinsProp.StoneFragments, 6.6f, 2.4f, true),
            P(HunterRuinsProp.StoneFragments, -9.0f, 1.2f),
            P(HunterRuinsProp.StoneFragments, 1.8f, -8.2f),
            P(HunterRuinsProp.StoneFragments, 14.4f, -7.0f, true),
            P(HunterRuinsProp.StoneFragments, -1.0f, 8.0f),
            P(HunterRuinsProp.StoneFragments, 10.2f, -4.6f),
            P(HunterRuinsProp.StoneFragments, -16.0f, 7.8f, true),

            // 은은한 마력 배선: 가장자리에서 중앙 쪽으로 꺾이며 이어지는 가는 선(공격 예고 문양과 구별된다).
            P(HunterRuinsProp.ConduitStraight, -16.4f, 1.0f, false, 90f),
            P(HunterRuinsProp.ConduitCorner, -15.0f, 3.0f),
            P(HunterRuinsProp.ConduitStraight, -13.2f, 3.4f),
            P(HunterRuinsProp.ConduitJunction, -11.6f, 3.2f),
            P(HunterRuinsProp.ConduitStraight, 16.2f, -1.4f, false, 90f),
            P(HunterRuinsProp.ConduitCorner, 14.8f, -3.4f, true),
            P(HunterRuinsProp.ConduitStraight, 12.8f, -3.8f),
            P(HunterRuinsProp.ConduitJunction, 11.4f, -3.6f),
            P(HunterRuinsProp.ConduitStraight, -2.0f, 12.0f, false, 90f),
            P(HunterRuinsProp.ConduitCorner, -3.0f, 10.0f, true),
            P(HunterRuinsProp.ConduitStraight, 6.4f, -10.6f, false, 90f),
            P(HunterRuinsProp.ConduitCorner, 7.6f, -9.0f),
            P(HunterRuinsProp.ConduitJunction, 10.0f, 9.2f),
            P(HunterRuinsProp.ConduitStraight, -18.0f, -2.0f),
        };

        /// <summary>영역 크기에 맞춘 배치(중심 원점). 기준 40×28이면 위 좌표 그대로다.</summary>
        public static IReadOnlyList<HunterRuinsPlacement> Build(Vector2 areaSize)
        {
            if (!(areaSize.x > 0f) || !(areaSize.y > 0f) || float.IsInfinity(areaSize.x) || float.IsInfinity(areaSize.y))
                throw new ArgumentOutOfRangeException(nameof(areaSize));
            var scale = new Vector2(areaSize.x / ReferenceSize.x, areaSize.y / ReferenceSize.y);
            var result = new List<HunterRuinsPlacement>(Reference.Length);
            foreach (var entry in Reference)
                result.Add(new HunterRuinsPlacement(entry.Prop, new Vector2(entry.Position.x * scale.x, entry.Position.y * scale.y), entry.Flip, entry.Rotation));
            return result;
        }
    }
}
