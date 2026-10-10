using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Core.EditorTools
{
    /// <summary>
    /// 숲 맵 생성 값. 코드 대신 이 에셋에서 조정하고 Tools 메뉴로 다시 생성한다.
    /// 같은 seed면 항상 같은 맵이 나오므로 팀원이 생성해도 결과가 같다.
    /// </summary>
    [CreateAssetMenu(menuName = "SoulShift/Map/Forest Map Settings", fileName = "ForestMapSettings")]
    public class ForestMapSettings : ScriptableObject
    {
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

        [Header("바닥: 어두운 풀 (가장자리와 군데군데)")]
        [Tooltip("숲 경계에서 안쪽으로 어두운 풀이 기본으로 들어오는 폭(타일).")]
        public float darkEdgeWidth = 2f;
        [Tooltip("어두운 풀 경계의 불규칙한 정도(타일).")]
        public float darkEdgeNoise = 4f;
        public float darkNoiseScale = 6f;
        public float darkPatchScale = 9f;
        [Range(0f, 1f)] public float darkPatchThreshold = 0.74f;

        [Header("바닥: 꽃 풀")]
        public float flowerNoiseScale = 5f;
        [Range(0f, 1f)] public float flowerThreshold = 0.7f;
        public float flowerEdgeMargin = 1f;

        [Header("바닥: 흙 패치")]
        public float dirtNoiseScale = 6f;
        [Tooltip("값이 클수록 흙이 적다.")]
        [Range(0f, 1f)] public float dirtThreshold = 0.66f;
        public float dirtEdgeMargin = 3f;

        [Header("가장자리 숲")]
        [Tooltip("가장자리 나무 사이 최소 반지름(유닛). 작을수록 빽빽하다.")]
        [Min(0.3f)] public float borderTreeRadius = 0.95f;
        [Tooltip("가장자리 띠 면적 1타일당 배치 시도 횟수.")]
        [Min(1f)] public float borderTreeAttemptsPerTile = 6f;
        [Range(0f, 1f)] public float twistedTreeRatio = 0.45f;

        [Header("조명")]
        [Tooltip("맵 Prefab에 포함되는 Global Light 2D. 붕괴 시야 효과 작업 때 함께 조정한다.")]
        public Color globalLightColor = new Color(0.86f, 0.95f, 0.9f);
        [Range(0f, 2f)] public float globalLightIntensity = 0.85f;

        [Header("소품")]
        public List<PropDefinition> props = DefaultProps();
        public List<Landmark> landmarks = DefaultLandmarks();

        public PropDefinition FindProp(string id) => props.Find(p => p.id == id);

        [Serializable]
        public struct BoxShape
        {
            [Tooltip("피벗(스프라이트 하단 중앙) 기준 중심 위치(유닛).")]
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
            [Tooltip("Art/Map/Props 아래 PNG 파일 이름. Prefab 이름으로도 쓴다.")]
            public string id;

            [Tooltip("다른 소품과 떨어질 최소 반지름(유닛).")]
            [Min(0f)] public float radius = 1f;

            [Tooltip("이동 가능 범위 몇 타일당 1개를 무작위 배치할지. 0이면 무작위 배치하지 않는다.")]
            [Min(0)] public int tilesPerProp;

            [Tooltip("이동을 막는 충돌 영역. 비우면 장식으로만 쓴다. 공격·투사체는 막지 않는다.")]
            public BoxShape[] colliders = Array.Empty<BoxShape>();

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

        // 충돌 크기는 스프라이트에서 줄기·기둥·바닥 부분만 잰 값이다. 캐노피는 막지 않는다.
        private static List<PropDefinition> DefaultProps() => new List<PropDefinition>
        {
            new PropDefinition { id = "Tree_Oak", radius = 1.5f, tilesPerProp = 520, colliders = new[] { new BoxShape(0f, 0.3f, 0.8f, 0.45f) } },
            new PropDefinition { id = "Tree_Twisted", radius = 1.5f, tilesPerProp = 520, colliders = new[] { new BoxShape(0f, 0.3f, 0.8f, 0.45f) } },
            new PropDefinition { id = "Rock_Mossy", radius = 1.3f, tilesPerProp = 220, colliders = new[] { new BoxShape(0f, 0.42f, 1.9f, 0.75f) } },
            new PropDefinition { id = "Bush_Mushroom", radius = 1f, tilesPerProp = 140 },
            new PropDefinition { id = "Flowers", radius = 0.8f, tilesPerProp = 110 },
            new PropDefinition { id = "Log_Stump", radius = 1.6f, tilesPerProp = 900, colliders = new[] { new BoxShape(0f, 0.4f, 2.2f, 0.65f) } },
            new PropDefinition { id = "Ruins_Column", radius = 1.4f, tilesPerProp = 1100, colliders = new[] { new BoxShape(0f, 0.4f, 1.6f, 0.7f) } },
            new PropDefinition
            {
                // 아치 가운데는 지나갈 수 있도록 양쪽 기둥만 막는다.
                id = "Ruins_Arch", radius = 2.2f, tilesPerProp = 0,
                colliders = new[] { new BoxShape(-0.9f, 0.35f, 0.75f, 0.55f), new BoxShape(0.9f, 0.35f, 0.75f, 0.55f) },
                hasLight = true, lightOffset = new Vector2(-0.81f, 1.42f),
            },
        };

        // 참고 이미지(map.png)처럼 왼위 유적, 오른아래 기둥, 왼쪽 통나무를 고정 배치한다.
        private static List<Landmark> DefaultLandmarks() => new List<Landmark>
        {
            new Landmark { propId = "Ruins_Arch", normalizedPosition = new Vector2(0.086f, 0.91f) },
            new Landmark { propId = "Ruins_Column", normalizedPosition = new Vector2(0.914f, 0.11f) },
            new Landmark { propId = "Log_Stump", normalizedPosition = new Vector2(0.07f, 0.43f) },
        };
    }
}
