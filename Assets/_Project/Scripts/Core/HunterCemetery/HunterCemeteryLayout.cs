using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.HunterCemetery
{
    public enum HunterCemeteryProp
    {
        CryptDoor, BellArch, DeadTreeA, DeadTreeB, OpenSarcophagus, CoffinSlab,
        SmallHeadstone, CrossHeadstone, ScytheHeadstone, BrokenCross,
        GraveMound, GraveRubble, FlagstonePatch, FuneralFlowers, ThornBush, Bones,
    }

    /// <summary>화면 정렬 묶음. Floor는 바닥 장식, Low는 낮게 지나갈 수 있는 소품, Tall은 캐릭터와 같은 순서로 Y 정렬되는 구조물이다.</summary>
    public enum HunterCemeteryLayer { Floor, Low, Tall }

    public readonly struct HunterCemeteryPlacement
    {
        public readonly HunterCemeteryProp Prop;
        public readonly Vector2 Position;   // 전투 영역 중심 기준(월드 유닛). 발밑/중앙 피벗은 스프라이트 설정을 따른다.
        public readonly bool Flip;

        public HunterCemeteryPlacement(HunterCemeteryProp prop, Vector2 position, bool flip)
        {
            Prop = prop; Position = position; Flip = flip;
        }

        public HunterCemeteryLayer Layer => HunterCemeteryLayout.LayerOf(Prop);
        public bool IsSolid => HunterCemeteryLayout.IsSolid(Prop);
    }

    /// <summary>
    /// 공포 묘지 배치 규칙(#550). 승인 시안 03-cemetery-silent-burial-v2를 기준 전투 영역 40×28(기존 용암·발판 Hunter 맵과 같은 크기,
    /// 중심 원점)에서 손으로 놓은 좌표로 갖고, 다른 크기의 영역에서는 가장자리 기준 비율로 늘이거나 줄인다. 규칙:
    /// - 큰 건축물·고목·석관·큰 묘비 같은 막는 구조물(IsSolid)은 가장자리에만 둔다. 중앙은 넓게 이어진 전투 공간이다.
    /// - 평평한 묘판·흙더미·돌판·꽃·뼈·돌무더기와 낮은 소품은 충돌체가 없어 이동을 막지 않는다.
    /// - 묘비와 무덤은 줄 세우지 않고 간격·높이·방향을 어긋나게 놓는다.
    /// </summary>
    public static class HunterCemeteryLayout
    {
        public static readonly Vector2 ReferenceSize = new Vector2(40f, 28f);

        /// <summary>기준 영역에서 막는 구조물이 들어가지 않는 중앙 전투 공간(가로 28 × 세로 16).</summary>
        public static readonly Rect ReferenceOpenCenter = new Rect(-14f, -8f, 28f, 16f);

        public static HunterCemeteryLayer LayerOf(HunterCemeteryProp prop)
        {
            switch (prop)
            {
                case HunterCemeteryProp.CryptDoor:
                case HunterCemeteryProp.BellArch:
                case HunterCemeteryProp.DeadTreeA:
                case HunterCemeteryProp.DeadTreeB:
                case HunterCemeteryProp.OpenSarcophagus:
                case HunterCemeteryProp.CrossHeadstone:
                case HunterCemeteryProp.ScytheHeadstone:
                    return HunterCemeteryLayer.Tall;
                case HunterCemeteryProp.CoffinSlab:
                case HunterCemeteryProp.GraveMound:
                case HunterCemeteryProp.FlagstonePatch:
                case HunterCemeteryProp.GraveRubble:
                case HunterCemeteryProp.Bones:
                case HunterCemeteryProp.FuneralFlowers:
                    return HunterCemeteryLayer.Floor;
                default:
                    return HunterCemeteryLayer.Low;
            }
        }

        /// <summary>실제로 이동을 막는 구조물만 true. 작은 묘비·부러진 십자가·가시덤불·평평한 장식은 지나갈 수 있다.</summary>
        public static bool IsSolid(HunterCemeteryProp prop) => LayerOf(prop) == HunterCemeteryLayer.Tall;

        /// <summary>막는 구조물의 충돌 상자(스프라이트 발밑 피벗 기준 폭·높이). 몸통 아래쪽만 막고 뿌리·가지·장식은 통과한다.</summary>
        public static bool TryGetCollider(HunterCemeteryProp prop, out Vector2 size)
        {
            switch (prop)
            {
                case HunterCemeteryProp.CryptDoor: size = new Vector2(4.2f, 1.3f); return true;
                case HunterCemeteryProp.BellArch: size = new Vector2(3.2f, 1.1f); return true;
                case HunterCemeteryProp.DeadTreeA:
                case HunterCemeteryProp.DeadTreeB: size = new Vector2(1.3f, .8f); return true;
                case HunterCemeteryProp.OpenSarcophagus: size = new Vector2(2.6f, 1f); return true;
                case HunterCemeteryProp.CrossHeadstone: size = new Vector2(.8f, .4f); return true;
                case HunterCemeteryProp.ScytheHeadstone: size = new Vector2(1f, .5f); return true;
                default: size = Vector2.zero; return false;
            }
        }

        private static HunterCemeteryPlacement P(HunterCemeteryProp prop, float x, float y, bool flip = false) =>
            new HunterCemeteryPlacement(prop, new Vector2(x, y), flip);

        private static readonly HunterCemeteryPlacement[] Reference =
        {
            // 외곽 대형 구조물: 뿌리에 감긴 묘실문(북서)·종루(북동)·잎 없는 고목(남서·남동).
            P(HunterCemeteryProp.CryptDoor, -15.2f, 9.0f),
            P(HunterCemeteryProp.BellArch, 16.2f, 8.8f),
            P(HunterCemeteryProp.DeadTreeA, -16.6f, -9.2f),
            P(HunterCemeteryProp.DeadTreeB, 16.8f, -8.8f, true),

            // 석관: 북쪽·남서·남동 가장자리.
            P(HunterCemeteryProp.OpenSarcophagus, -6.8f, 11.2f),
            P(HunterCemeteryProp.OpenSarcophagus, -11.6f, -12.4f, true),
            P(HunterCemeteryProp.OpenSarcophagus, 11.8f, -11.4f),

            // 낫이 새겨진 큰 묘비: 서쪽·동쪽 가장자리.
            P(HunterCemeteryProp.ScytheHeadstone, -18.0f, 1.0f),
            P(HunterCemeteryProp.ScytheHeadstone, 17.8f, 1.9f, true),

            // 북쪽 가장자리 묘비: 간격·높이·종류가 불규칙하다.
            P(HunterCemeteryProp.CrossHeadstone, -10.9f, 12.7f),
            P(HunterCemeteryProp.SmallHeadstone, -4.1f, 12.9f),
            P(HunterCemeteryProp.CrossHeadstone, -1.4f, 12.1f, true),
            P(HunterCemeteryProp.CrossHeadstone, 3.0f, 12.8f),
            P(HunterCemeteryProp.SmallHeadstone, 5.3f, 12.0f, true),
            P(HunterCemeteryProp.CrossHeadstone, 8.4f, 12.6f, true),
            P(HunterCemeteryProp.BrokenCross, 11.0f, 12.2f),
            P(HunterCemeteryProp.CrossHeadstone, 13.6f, 11.0f),

            // 서쪽 가장자리.
            P(HunterCemeteryProp.CrossHeadstone, -18.7f, 6.0f),
            P(HunterCemeteryProp.CrossHeadstone, -18.5f, -1.8f, true),
            P(HunterCemeteryProp.SmallHeadstone, -19.0f, -4.1f),
            P(HunterCemeteryProp.BrokenCross, -18.2f, -6.2f),

            // 동쪽 가장자리.
            P(HunterCemeteryProp.CrossHeadstone, 18.7f, 5.4f, true),
            P(HunterCemeteryProp.SmallHeadstone, 18.3f, -0.9f),
            P(HunterCemeteryProp.CrossHeadstone, 18.8f, -4.4f),

            // 남쪽 가장자리.
            P(HunterCemeteryProp.CrossHeadstone, -7.6f, -12.7f),
            P(HunterCemeteryProp.SmallHeadstone, -3.4f, -13.2f),
            P(HunterCemeteryProp.BrokenCross, -1.0f, -12.4f),
            P(HunterCemeteryProp.CrossHeadstone, 1.1f, -13.0f, true),
            P(HunterCemeteryProp.SmallHeadstone, 4.6f, -12.2f),
            P(HunterCemeteryProp.CrossHeadstone, 7.2f, -12.9f),
            P(HunterCemeteryProp.SmallHeadstone, 9.3f, -13.3f, true),

            // 평평한 묘판·돌판(이동을 막지 않는 바닥 장식).
            P(HunterCemeteryProp.FlagstonePatch, -11.8f, 5.9f),
            P(HunterCemeteryProp.FlagstonePatch, -5.6f, 2.1f, true),
            P(HunterCemeteryProp.FlagstonePatch, -2.6f, -2.3f),
            P(HunterCemeteryProp.FlagstonePatch, 3.8f, 5.2f, true),
            P(HunterCemeteryProp.FlagstonePatch, 5.9f, -4.4f),
            P(HunterCemeteryProp.FlagstonePatch, 11.2f, -1.4f, true),
            P(HunterCemeteryProp.FlagstonePatch, -9.8f, -6.4f, true),
            P(HunterCemeteryProp.FlagstonePatch, 9.6f, 5.0f),
            P(HunterCemeteryProp.FlagstonePatch, -1.2f, -7.6f),
            P(HunterCemeteryProp.CoffinSlab, 8.2f, 5.4f),
            P(HunterCemeteryProp.CoffinSlab, -8.9f, -2.2f, true),
            P(HunterCemeteryProp.CoffinSlab, 9.5f, -7.5f),
            P(HunterCemeteryProp.CoffinSlab, -5.8f, -10.8f, true),
            P(HunterCemeteryProp.CoffinSlab, -14.2f, -4.4f),

            // 무덤 흙더미.
            P(HunterCemeteryProp.GraveMound, 4.7f, 6.6f),
            P(HunterCemeteryProp.GraveMound, -12.6f, -2.0f, true),
            P(HunterCemeteryProp.GraveMound, 12.0f, 2.6f),
            P(HunterCemeteryProp.GraveMound, -3.1f, -6.8f),
            P(HunterCemeteryProp.GraveMound, 7.4f, -9.4f, true),
            P(HunterCemeteryProp.GraveMound, -8.2f, 8.4f),
            P(HunterCemeteryProp.GraveMound, 1.9f, -3.6f, true),
            P(HunterCemeteryProp.GraveMound, 14.8f, -5.9f),
            P(HunterCemeteryProp.GraveMound, -15.9f, 3.9f),

            // 돌무더기·뼈·장례꽃·가시덤불.
            P(HunterCemeteryProp.GraveRubble, -16.2f, 3.4f),
            P(HunterCemeteryProp.GraveRubble, 15.4f, -4.7f, true),
            P(HunterCemeteryProp.GraveRubble, 0.3f, 10.2f),
            P(HunterCemeteryProp.GraveRubble, -10.8f, -10.6f),
            P(HunterCemeteryProp.Bones, -6.3f, 10.3f),
            P(HunterCemeteryProp.Bones, 14.6f, 9.6f, true),
            P(HunterCemeteryProp.Bones, -13.2f, -7.4f),
            P(HunterCemeteryProp.Bones, 12.2f, -9.8f),
            P(HunterCemeteryProp.FuneralFlowers, -9.7f, 12.2f),
            P(HunterCemeteryProp.FuneralFlowers, 3.6f, 12.5f, true),
            P(HunterCemeteryProp.FuneralFlowers, 11.8f, 11.9f),
            P(HunterCemeteryProp.FuneralFlowers, -18.0f, -0.3f),
            P(HunterCemeteryProp.FuneralFlowers, 17.9f, 0.6f, true),
            P(HunterCemeteryProp.FuneralFlowers, -4.9f, -12.0f),
            P(HunterCemeteryProp.FuneralFlowers, 7.7f, -12.1f, true),
            P(HunterCemeteryProp.FuneralFlowers, -17.2f, -10.4f),
            P(HunterCemeteryProp.ThornBush, -19.0f, -7.8f),
            P(HunterCemeteryProp.ThornBush, 19.0f, 7.4f, true),
            P(HunterCemeteryProp.ThornBush, 6.2f, 13.0f),
            P(HunterCemeteryProp.ThornBush, -13.4f, 12.8f, true),
        };

        /// <summary>영역 크기에 맞춘 배치(중심 원점). 기준 40×28이면 위 좌표 그대로다.</summary>
        public static IReadOnlyList<HunterCemeteryPlacement> Build(Vector2 areaSize)
        {
            if (!(areaSize.x > 0f) || !(areaSize.y > 0f) || float.IsInfinity(areaSize.x) || float.IsInfinity(areaSize.y))
                throw new ArgumentOutOfRangeException(nameof(areaSize));
            var scale = new Vector2(areaSize.x / ReferenceSize.x, areaSize.y / ReferenceSize.y);
            var result = new List<HunterCemeteryPlacement>(Reference.Length);
            foreach (var entry in Reference)
                result.Add(new HunterCemeteryPlacement(entry.Prop, new Vector2(entry.Position.x * scale.x, entry.Position.y * scale.y), entry.Flip));
            return result;
        }

        /// <summary>안개 자리(영역 중심 기준 기준 40×28). 모두 가장자리 띠에 두어 중앙 시야를 가리지 않는다.</summary>
        public static readonly Vector2[] MistSpots =
        {
            new Vector2(-17.6f, 7.2f), new Vector2(-6.4f, 12.6f), new Vector2(7.0f, 12.2f), new Vector2(17.4f, 3.4f),
            new Vector2(18.0f, -9.6f), new Vector2(5.4f, -12.8f), new Vector2(-8.8f, -12.6f), new Vector2(-18.2f, -3.8f),
        };

        /// <summary>은빛 영혼 입자 자리(기준 40×28). 가장자리 띠에만 둔다.</summary>
        public static readonly Vector2[] MoteSpots =
        {
            new Vector2(-16.0f, 11.6f), new Vector2(14.8f, 11.4f), new Vector2(-18.4f, -10.8f),
            new Vector2(17.2f, -11.8f), new Vector2(-1.8f, 13.0f), new Vector2(2.6f, -13.2f),
        };
    }
}
