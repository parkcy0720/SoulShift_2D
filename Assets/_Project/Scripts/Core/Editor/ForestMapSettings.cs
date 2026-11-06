using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// 숲 맵 생성 값. 코드 대신 이 에셋에서 조정하고 Tools 메뉴로 다시 생성한다.
    /// 같은 seed면 항상 같은 맵이 나오므로 팀원이 생성해도 결과가 같다.
    /// 아트는 SOUL SHIFT Forest Kit v6(Docs/Images)를 쓴다.
    /// </summary>
    [CreateAssetMenu(menuName = "SoulShift/Map/Forest Map Settings", fileName = "ForestMapSettings")]
    public class ForestMapSettings : ScriptableObject
    {
        /// <summary>소품 목록 형식이 바뀌면 올린다. 저장된 값이 이전 버전이면 생성기가 기본값으로 바꾼다.</summary>
        public const int CurrentArtVersion = 3;

        // 초기값을 두지 않는다. 이 칸이 없는 예전 에셋은 0으로 읽혀야 갱신 대상으로 잡힌다.
        [HideInInspector] public int artVersion;

        [Header("아트 키트 (Forest Kit v6)")]
        [Tooltip("키트의 게임용 PNG 폴더(프로젝트 루트 기준). 바닥 타일은 이 중 맵에 쓰는 것만 Art/Map/Forest로 복사한다.")]
        public string kitRoot = "Docs/Images/SOUL_SHIFT_Forest_Kit_Final_v6/SOUL_SHIFT_Forest_Kit_Final_v6/Assets/SoulShiftForest";

        [Header("크기 (단위: 타일 = 32px = 1유닛)")]
        [Tooltip("맵 전체 가로. 기획 미정 값이라 임시로 화면(20타일)의 4배를 쓴다.")]
        [Min(24)] public int width = 80;

        [Tooltip("맵 전체 세로. 화면(11.25타일)의 약 5배.")]
        [Min(16)] public int height = 56;

        [Tooltip("가장자리 숲 두께. 이 안쪽이 이동 가능 범위이고, 경계 충돌체가 그 바깥을 막는다.")]
        [Min(2)] public int forestBorder = 5;

        [Tooltip("같은 값이면 항상 같은 맵이 만들어진다.")]
        public int seed = 1006;

        [Tooltip("시작 위치(맵 중앙) 주변에 소품을 두지 않는 반지름(유닛).")]
        [Min(0f)] public float spawnClearRadius = 7f;

        [Header("바닥: 흙 반점")]
        [Tooltip("흙 덩어리 크기(타일). 클수록 넓고 완만하다.")]
        public float dirtNoiseScale = 4.5f;
        [Tooltip("값이 클수록 흙이 적다. 흙길이 주된 흙이므로 반점은 드물게 둔다.")]
        [Range(0f, 1f)] public float dirtThreshold = 0.74f;
        [Tooltip("숲 경계에서 이만큼 안쪽부터 흙을 둔다(타일).")]
        public float dirtEdgeMargin = 2f;

        [Header("바닥: 흙길 (랜드마크 연결)")]
        [Tooltip("이동 가능 범위 안 상대 위치를 차례로 잇는 흙길들. 같은 길 안의 점은 순서대로 연결된다.")]
        public List<DirtPath> dirtPaths = DefaultPaths();
        [Tooltip("흙길 폭(타일).")]
        [Min(0.5f)] public float pathWidth = 1.8f;
        [Tooltip("흙길 폭이 들쭉날쭉한 정도(타일).")]
        [Min(0f)] public float pathWobble = 1.2f;
        [Tooltip("흙길이 좌우로 굽이치는 정도(타일).")]
        [Min(0f)] public float pathMeander = 1.5f;

        [Header("장식 밀도")]
        [Tooltip("덤불·꽃·버섯이 몰리는 덩어리 크기(타일). 이 노이즈가 낮은 곳은 탁 트인 잔디가 된다.")]
        public float decorClusterScale = 7f;
        [Tooltip("숲 가장자리에서 이 거리(타일) 안쪽까지 장식을 더 빽빽하게 둔다.")]
        public float decorEdgeBand = 5f;

        [Header("가장자리 숲")]
        [Tooltip("가장자리 나무 사이 최소 반지름(유닛). 작을수록 수관이 많이 겹친다.")]
        [Min(0.3f)] public float borderTreeRadius = 1f;
        [Tooltip("가장자리 띠 면적 1타일당 배치 시도 횟수.")]
        [Min(1f)] public float borderTreeAttemptsPerTile = 8f;
        [Tooltip("가장자리 나무 크기 범위. 크기를 섞어 수관 높이가 달라 보이게 한다.")]
        public Vector2 borderTreeScale = new Vector2(0.85f, 1.25f);
        [Tooltip("숲 안쪽 경계가 이동 범위 쪽으로 들쭉날쭉 들어오는 최대 깊이(타일).")]
        [Min(0f)] public float borderRaggedness = 1.5f;
        [Tooltip("아래·왼쪽·오른쪽 가장자리 나무의 수관이 이동 범위 안으로 들어와도 되는 깊이(유닛). 0이면 이동 범위 끝에서도 플레이어가 수관에 가려지지 않는다. 위쪽 나무는 플레이어보다 뒤에 그려져 제한하지 않는다.")]
        [Min(0f)] public float edgeCanopyOverlap = 0f;
        [Tooltip("맵 바깥쪽 나무에 곱하는 색. 바깥으로 갈수록 어두워져 숲이 깊어 보인다.")]
        public Color borderOuterTint = new Color(0.4f, 0.47f, 0.52f);
        [Tooltip("가장자리 나무 밑 바닥 그늘 크기(나무 그림자 배수). 숲 바닥을 어둡게 한다.")]
        [Min(0f)] public float borderFloorShade = 2.4f;

        [Header("그림자 (빛은 왼쪽 위)")]
        [Tooltip("접지 그림자를 오른쪽 아래로 미는 거리(유닛). 모든 그림자가 같은 방향을 가리키게 한다.")]
        public Vector2 shadowDirection = new Vector2(0.18f, -0.06f);

        [Header("조명")]
        [Tooltip("맵 Prefab에 포함되는 Global Light 2D. 플레이어 빛과 소품 빛이 밝힌 곳이 잘 보이도록 낮게 둔다(#271, 임시값).")]
        public Color globalLightColor = new Color(0.5f, 0.62f, 0.78f);
        [Range(0f, 2f)] public float globalLightIntensity = 0.24f;

        [Header("소품")]
        public List<PropDefinition> props = DefaultProps();
        public List<Landmark> landmarks = DefaultLandmarks();
        [Tooltip("고정 랜드마크와 같은 종류의 무작위 소품을 이 거리(유닛) 안에 두지 않는다. 랜턴 두 개가 붙어 보이지 않게 한다.")]
        [Min(0f)] public float landmarkKindSpacing = 10f;

        [Header("고정 모듈 (연못·흙 단차·낮은 벽)")]
        public List<DepthModule> modules = DefaultModules();

        public PropDefinition FindProp(string id) => props.Find(p => p.id == id);

        /// <summary>이전 버전 값으로 저장된 에셋을 새 키트 기본값으로 바꾼다.</summary>
        public void ResetArtDefaults()
        {
            artVersion = CurrentArtVersion;
            props = DefaultProps();
            landmarks = DefaultLandmarks();
            modules = DefaultModules();
            dirtPaths = DefaultPaths();
            dirtNoiseScale = 4.5f;
            dirtThreshold = 0.74f;
            dirtEdgeMargin = 2f;
            pathWidth = 1.8f;
            pathWobble = 1.2f;
            pathMeander = 1.5f;
            decorClusterScale = 7f;
            decorEdgeBand = 5f;
            borderTreeRadius = 1f;
            borderTreeAttemptsPerTile = 8f;
            borderTreeScale = new Vector2(0.85f, 1.25f);
            borderRaggedness = 1.5f;
            borderOuterTint = new Color(0.4f, 0.47f, 0.52f);
            borderFloorShade = 2.4f;
            shadowDirection = new Vector2(0.18f, -0.06f);
            globalLightColor = new Color(0.5f, 0.62f, 0.78f);
            globalLightIntensity = 0.24f;
        }

        public enum ShadowKind
        {
            None,
            Small,
            Tree
        }

        [Serializable]
        public struct BoxShape
        {
            [Tooltip("피벗(스프라이트 발밑 중앙) 기준 중심 위치(유닛).")]
            public Vector2 offset;
            public Vector2 size;

            public BoxShape(float x, float y, float w, float h)
            {
                offset = new Vector2(x, y);
                size = new Vector2(w, h);
            }
        }

        [Serializable]
        public class PropDefinition
        {
            [Tooltip("키트 Props 폴더의 PNG 파일 이름. Prefab 이름으로도 쓴다.")]
            public string id;

            [Tooltip("다른 소품과 떨어질 최소 반지름(유닛).")]
            [Min(0f)] public float radius = 1f;

            [Tooltip("이동 가능 범위 몇 타일당 1개를 무작위 배치할지. 0이면 무작위 배치하지 않는다.")]
            [Min(0)] public int tilesPerProp;

            [Tooltip("이동을 막는 충돌 영역. 비우면 장식으로만 쓴다. 공격·투사체는 막지 않는다.")]
            public BoxShape[] colliders = Array.Empty<BoxShape>();

            [Tooltip("발밑 접지 그림자. 떠 보이지 않게 한다.")]
            public ShadowKind shadow;

            [Tooltip("그림자 크기 배수. 키 큰 구조물은 x를 늘려 오른쪽 아래로 길게 드리운 그림자로 만든다.")]
            public Vector2 shadowScale = Vector2.one;

            [Tooltip("공통 그림자 방향에 더할 거리(유닛). 키 큰 구조물일수록 그림자가 더 멀리 간다.")]
            public Vector2 shadowExtraOffset;

            [Header("조명 (선택)")]
            public bool hasLight;
            public Vector2 lightOffset;
            public Color lightColor = new Color(1f, 0.62f, 0.3f);
            public float lightRadius = 3f;
            public float lightIntensity = 1.2f;
        }

        [Serializable]
        public class Landmark
        {
            public string propId;

            [Tooltip("이동 가능 범위 안의 상대 위치. (0,0)=왼아래, (1,1)=오른위")]
            public Vector2 normalizedPosition;
        }

        [Serializable]
        public class DirtPath
        {
            [Tooltip("이동 가능 범위 안 상대 위치를 차례로 잇는다. (0,0)=왼아래, (1,1)=오른위")]
            public Vector2[] points = Array.Empty<Vector2>();
        }

        [Serializable]
        public class DepthModule
        {
            [Tooltip("키트 Tiles/Depth의 이름 앞부분. 예: depth_pond → depth_pond_행_열.png")]
            public string prefix;
            [Min(1)] public int columns = 1;
            [Min(1)] public int rows = 1;

            [Tooltip("모듈 왼쪽 위 칸의 이동 가능 범위 안 상대 위치. (0,0)=왼아래, (1,1)=오른위")]
            public Vector2 normalizedPosition;

            [Tooltip("모듈 전체를 막는다. 물·단차·벽은 올라가거나 건널 수 없다.")]
            public bool blocking = true;
        }

        // 충돌 크기는 스프라이트에서 발이 닿는 아랫부분만 잰 값이다(유닛). 캐노피·윗부분은 막지 않는다.
        // 조명 위치는 스프라이트의 불빛 픽셀 중심을 발밑 기준으로 잰 값이다.
        // 키 큰 구조물(기둥·아치·랜턴)은 그림자를 오른쪽 아래로 길게 늘여 서 있는 느낌을 준다.
        // 횃불·랜턴 빛은 주변 돌·풀까지 닿도록 넓게 두고, 버섯은 작은 포인트 빛만 준다.
        private static List<PropDefinition> DefaultProps() => new List<PropDefinition>
        {
            new PropDefinition { id = "forest_tree", radius = 1.8f, tilesPerProp = 380, shadow = ShadowKind.Tree, shadowScale = new Vector2(1.3f, 1.25f), colliders = new[] { new BoxShape(0f, 0.25f, 1f, 0.5f) } },
            new PropDefinition { id = "mossy_rock", radius = 0.8f, tilesPerProp = 160, shadow = ShadowKind.Small, shadowScale = new Vector2(1.1f, 1f), colliders = new[] { new BoxShape(0f, 0.2f, 1.1f, 0.4f) } },
            new PropDefinition { id = "tree_stump", radius = 1f, tilesPerProp = 600, shadow = ShadowKind.Small, shadowScale = new Vector2(1.4f, 1.2f), colliders = new[] { new BoxShape(0.1f, 0.2f, 1.3f, 0.45f) } },
            new PropDefinition { id = "fallen_log", radius = 1.4f, tilesPerProp = 800, shadow = ShadowKind.Small, shadowScale = new Vector2(1.6f, 1.1f), colliders = new[] { new BoxShape(0f, 0.2f, 2.1f, 0.45f) } },
            new PropDefinition { id = "mossy_pillar", radius = 1.2f, tilesPerProp = 900, shadow = ShadowKind.Small, shadowScale = new Vector2(2.2f, 1.3f), shadowExtraOffset = new Vector2(0.45f, -0.05f), colliders = new[] { new BoxShape(0f, 0.25f, 1.2f, 0.5f) } },
            new PropDefinition { id = "forest_shrub", radius = 0.9f, tilesPerProp = 110, shadow = ShadowKind.Small, shadowScale = new Vector2(1.2f, 1.1f) },
            new PropDefinition { id = "flower_grass", radius = 0.5f, tilesPerProp = 55 },
            new PropDefinition
            {
                id = "orange_mushrooms", radius = 0.5f, tilesPerProp = 110,
                hasLight = true, lightOffset = new Vector2(-0.09f, 0.5f), lightColor = new Color(1f, 0.55f, 0.25f), lightRadius = 1.6f, lightIntensity = 1.05f,
            },
            new PropDefinition
            {
                // 아치 가운데는 지나갈 수 있도록 양쪽 기둥만 막는다.
                id = "ruined_arch_torch", radius = 2.8f, shadow = ShadowKind.Tree, shadowScale = new Vector2(1.9f, 1.3f), shadowExtraOffset = new Vector2(0.4f, -0.05f),
                colliders = new[] { new BoxShape(-1.5f, 0.3f, 1.2f, 0.6f), new BoxShape(1.55f, 0.3f, 1.1f, 0.6f) },
                hasLight = true, lightOffset = new Vector2(1.51f, 2.07f), lightColor = new Color(1f, 0.55f, 0.22f), lightRadius = 6.5f, lightIntensity = 2.55f,
            },
            new PropDefinition
            {
                id = "lantern_post", radius = 1f, tilesPerProp = 1200, shadow = ShadowKind.Small, shadowScale = new Vector2(1.8f, 1.1f), shadowExtraOffset = new Vector2(0.35f, 0f),
                colliders = new[] { new BoxShape(-0.2f, 0.15f, 0.4f, 0.3f) },
                hasLight = true, lightOffset = new Vector2(0.4f, 1.52f), lightColor = new Color(1f, 0.6f, 0.28f), lightRadius = 5f, lightIntensity = 2.1f,
            },
            new PropDefinition { id = "wooden_fence", radius = 1.4f, shadow = ShadowKind.Small, shadowScale = new Vector2(1.8f, 1f), colliders = new[] { new BoxShape(0f, 0.2f, 2f, 0.35f) } },
            // 돌계단은 올라가는 기능이 없으므로 막는다(2026-10-27 결정).
            new PropDefinition { id = "stone_steps", radius = 1.8f, shadow = ShadowKind.Small, shadowScale = new Vector2(2.2f, 1.6f), shadowExtraOffset = new Vector2(0.2f, 0f), colliders = new[] { new BoxShape(0f, 0.6f, 2.3f, 1.2f) } },
        };

        // 유적 → 중앙 → 랜턴, 중앙 → 연못, 중앙 → 오른아래 기둥을 흙길로 잇는다.
        private static List<DirtPath> DefaultPaths() => new List<DirtPath>
        {
            new DirtPath { points = new[] { new Vector2(0.14f, 0.8f), new Vector2(0.3f, 0.66f), new Vector2(0.5f, 0.52f), new Vector2(0.7f, 0.62f), new Vector2(0.85f, 0.72f) } },
            new DirtPath { points = new[] { new Vector2(0.5f, 0.52f), new Vector2(0.34f, 0.38f), new Vector2(0.17f, 0.28f) } },
            new DirtPath { points = new[] { new Vector2(0.5f, 0.52f), new Vector2(0.64f, 0.32f), new Vector2(0.86f, 0.16f) } },
        };

        // 키트 예시 맵처럼 왼위 유적, 오른위 랜턴, 오른아래 기둥을 고정 배치한다.
        private static List<Landmark> DefaultLandmarks() => new List<Landmark>
        {
            new Landmark { propId = "ruined_arch_torch", normalizedPosition = new Vector2(0.12f, 0.86f) },
            new Landmark { propId = "wooden_fence", normalizedPosition = new Vector2(0.24f, 0.84f) },
            new Landmark { propId = "stone_steps", normalizedPosition = new Vector2(0.13f, 0.66f) },
            new Landmark { propId = "lantern_post", normalizedPosition = new Vector2(0.86f, 0.78f) },
            new Landmark { propId = "wooden_fence", normalizedPosition = new Vector2(0.84f, 0.62f) },
            new Landmark { propId = "mossy_pillar", normalizedPosition = new Vector2(0.85f, 0.1f) },
            new Landmark { propId = "mossy_pillar", normalizedPosition = new Vector2(0.92f, 0.1f) },
            new Landmark { propId = "fallen_log", normalizedPosition = new Vector2(0.08f, 0.44f) },
        };

        private static List<DepthModule> DefaultModules() => new List<DepthModule>
        {
            new DepthModule { prefix = "depth_pond", columns = 5, rows = 4, normalizedPosition = new Vector2(0.04f, 0.3f) },
            new DepthModule { prefix = "depth_ledge", columns = 4, rows = 3, normalizedPosition = new Vector2(0.7f, 0.92f) },
            new DepthModule { prefix = "depth_wall", columns = 3, rows = 1, normalizedPosition = new Vector2(0.4f, 0.2f) },
        };
    }
}
