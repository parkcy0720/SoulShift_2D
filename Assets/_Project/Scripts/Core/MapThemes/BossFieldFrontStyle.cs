using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>보스 등장 필드 확장의 경계 모습(빛 테두리·그림자 띠·불티). 다른 맵 확산 연출이 같은 에셋과 값을 쓰도록 읽기 전용으로 넘긴다.</summary>
    public struct BossFieldFrontStyle
    {
        public Material RimMaterial;
        public Material ShadowMaterial;
        public float RimWidth;
        public float ShadowWidth;
        public Color ShadowColor;
        public Color GlowColor;
        public float Jaggedness;
        public float JaggedFullRadius;
        public int Segments;
        public Sprite[] SparkleFrames;

        /// <summary>테마 컨트롤러가 없는 장면(시험)에서 쓰는 기본 모습.</summary>
        public static BossFieldFrontStyle Fallback => new BossFieldFrontStyle
        {
            RimWidth = 0.375f, ShadowWidth = 1.5f, ShadowColor = new Color(0.04f, 0.01f, 0.07f, 0.85f),
            GlowColor = new Color(0.66f, 0.28f, 0.90f, 0.80f), Jaggedness = 1.1f, JaggedFullRadius = 6f, Segments = 128,
            SparkleFrames = System.Array.Empty<Sprite>(),
        };
    }
}
