using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.HunterRuins
{
    /// <summary>
    /// 마력 유적 문양 규칙(#551, 기획서 §19.2·명세서 AD-MP05). 시간·위치·피해 판정만 다루는 순수 규칙이라 Unity 장면 없이 시험한다.
    /// - 3초마다 새 회차, 회차마다 정확히 GlyphsPerRound개(#792: 5 → 12, Inspector에서 조정)를 같은 순간에 만든다.
    /// - 위치는 생성 순간 카메라 화면과 실제 전투 영역의 교집합 안에서 무작위로 고르고, 문양 전체가 보이도록 반경 여백을 둔다(불가능하면 줄인다).
    /// - 1초 예고 뒤 가로 1.5·세로 0.81유닛 타원 폭발(#792), 고정 피해 20. 같은 회차에서 여러 문양에 맞아도 회차당 최대 20.
    /// </summary>
    public static class HunterRuinsGlyphRules
    {
        public const float IntervalSeconds = 3f;
        public const int GlyphsPerRound = 12;
        public const float TelegraphSeconds = 1f;
        public const float BlastRadius = 1.5f;
        public const float Damage = 20f;
        /// <summary>같은 회차의 문양 중심끼리 이 거리 이상 떨어뜨린다(시험값). 겹쳐도 피해는 회차당 한 번이라 안전상 제한은 아니다.</summary>
        public const float MinSeparation = 2.2f;

        // 문양 PNG(HunterRuins_Burst_v2, 256×256, #792)의 보이는 바닥 원은 타원이다: 가로 반지름 약 48px(바깥 50px), 세로 반지름 약 26px,
        // 중심은 캔버스 중심에서 6px 아래다. 예고와 폭발이 같은 그림 묶음을 쓰며, 피해 범위는 이 타원과 같다.
        public const float PixelsPerUnit = 32f;
        public const float VisibleRingRadiusPixels = 48f;
        public const float VisibleRingHalfHeightPixels = 26f;
        public static readonly Vector2 RingCenterOffsetPixels = new Vector2(0f, -6f);

        /// <summary>피해 타원의 세로 반지름(유닛). 가로 반지름은 BlastRadius다.</summary>
        public const float BlastHalfHeight = BlastRadius * VisibleRingHalfHeightPixels / VisibleRingRadiusPixels;

        /// <summary>보이는 원 반지름이 폭발 반경(1.5)과 같아지는 스프라이트 배율. 측정값 그대로면 1.0이다.</summary>
        public static float SpriteScale => BlastRadius * PixelsPerUnit / VisibleRingRadiusPixels;

        /// <summary>스프라이트 중심에서 보이는 원 중심까지의 월드 오프셋(배율 적용). 스프라이트를 문양 중심 − 이 값에 놓는다.</summary>
        public static Vector2 RingCenterOffset => RingCenterOffsetPixels / PixelsPerUnit * SpriteScale;

        /// <summary>카메라 화면(월드 사각형)과 전투 영역의 교집합. 겹치지 않으면 빈 사각형(너비 0).</summary>
        public static Rect Intersect(Rect a, Rect b)
        {
            var xMin = Mathf.Max(a.xMin, b.xMin); var xMax = Mathf.Min(a.xMax, b.xMax);
            var yMin = Mathf.Max(a.yMin, b.yMin); var yMax = Mathf.Min(a.yMax, b.yMax);
            return xMax > xMin && yMax > yMin ? Rect.MinMaxRect(xMin, yMin, xMax, yMax) : default;
        }

        /// <summary>정사영 카메라가 보는 월드 사각형.</summary>
        public static Rect CameraRect(Vector2 center, float orthographicSize, float aspect)
        {
            var height = orthographicSize * 2f;
            var width = height * aspect;
            return new Rect(center.x - width * .5f, center.y - height * .5f, width, height);
        }

        /// <summary>
        /// 문양 중심을 놓을 수 있는 영역: 교집합에서 문양 전체가 보이도록 반경만큼 안쪽으로 줄인 사각형.
        /// 교집합이 반경 여백을 두기에 작으면 가능한 만큼만 줄이고, 교집합이 없으면 빈 사각형이다.
        /// </summary>
        public static Rect PlacementArea(Rect cameraView, Rect playable, float margin = BlastRadius)
        {
            var common = Intersect(cameraView, playable);
            if (common.width <= 0f || common.height <= 0f) return default;
            var mx = Mathf.Min(margin, common.width * .5f - .01f);
            var my = Mathf.Min(margin, common.height * .5f - .01f);
            mx = Mathf.Max(0f, mx); my = Mathf.Max(0f, my);
            return Rect.MinMaxRect(common.xMin + mx, common.yMin + my, common.xMax - mx, common.yMax - my);
        }

        /// <summary>
        /// 한 회차의 문양 중심 count개를 고른다. 모두 area 안(경계 포함)이고, 가능하면 서로 minSeparation 이상 떨어진다.
        /// 고정된 대칭·미리 정한 지점이 아니라 rng로 매번 새로 뽑는다. area가 비면 빈 목록이다.
        /// </summary>
        public static List<Vector2> PickPositions(Rect area, int count, System.Random rng, float minSeparation = MinSeparation)
        {
            var result = new List<Vector2>(count);
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (count <= 0 || (area.width <= 0f && area.height <= 0f)) return result;
            for (var i = 0; i < count; i++)
            {
                Vector2 pick = default;
                for (var attempt = 0; attempt < 60; attempt++)
                {
                    pick = new Vector2(area.xMin + (float)rng.NextDouble() * area.width, area.yMin + (float)rng.NextDouble() * area.height);
                    var clear = true;
                    foreach (var other in result)
                        if ((other - pick).sqrMagnitude < minSeparation * minSeparation) { clear = false; break; }
                    if (clear) break;
                }

                result.Add(pick);   // 영역이 너무 좁아 간격을 못 지켜도 마지막 뽑기를 쓴다(항상 정확히 count개).
            }

            return result;
        }

        /// <summary>폭발 범위(보이는 바닥 타원: 가로 BlastRadius, 세로 BlastHalfHeight) 안인지. 경계는 포함한다.</summary>
        public static bool IsInsideBlast(Vector2 glyphCenter, Vector2 target)
        {
            var offset = target - glyphCenter;
            var x = offset.x / BlastRadius; var y = offset.y / BlastHalfHeight;
            return x * x + y * y <= 1f;
        }

        /// <summary>
        /// 한 회차의 피해: 어느 문양이든 폭발 반경 안이면 Damage 한 번, 아니면 0. 여러 문양에 겹쳐 맞아도 회차당 최대 Damage다.
        /// 면역이면 항상 0이다.
        /// </summary>
        public static float RoundDamage(IReadOnlyList<Vector2> centers, Vector2 target, bool immune)
        {
            if (immune || centers == null) return 0f;
            foreach (var center in centers)
                if (IsInsideBlast(center, target)) return Damage;
            return 0f;
        }
    }
}
