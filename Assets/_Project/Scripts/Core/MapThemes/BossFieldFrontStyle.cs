using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>보스 등장 필드 확장의 경계 모습 중 다른 맵 확산 연출이 같이 쓰는 값. 포탈 외곽선(#638)을 지운 뒤 석판 윤곽선 색·들쭉날쭉함·덮개 머티리얼만 읽기 전용으로 넘긴다.</summary>
    public struct BossFieldFrontStyle
    {
        public Material ShadowMaterial;
        public Color GlowColor;
        public float Jaggedness;
        public float JaggedFullRadius;
        public int Segments;

        /// <summary>테마 컨트롤러가 없는 장면(시험)에서 쓰는 기본 모습.</summary>
        public static BossFieldFrontStyle Fallback => new BossFieldFrontStyle
        {
            GlowColor = new Color(0.66f, 0.28f, 0.90f, 0.80f), Jaggedness = 1.1f, JaggedFullRadius = 6f, Segments = 128,
        };
    }
}
