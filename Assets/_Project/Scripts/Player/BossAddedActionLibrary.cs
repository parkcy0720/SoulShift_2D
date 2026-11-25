using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>신규 보스 행동의 표시 전용 데이터. 패턴 수치와 시간을 결정하지 않는다.</summary>
    public sealed class BossAddedActionLibrary : ScriptableObject
    {
        public const string ResourcePath = "BossAddedActionLibrary";
        public Sprite[] leapImpact;
        public Sprite[] mapFlash;
        public Sprite reversalMark;
        public Sprite mapFront;
        public Sprite leapShadow;
        public Sprite[] hunterPortal; // 기존 사냥꾼 등장 포탈 12프레임, 참조만 재사용
        public Material portalRimMaterial;
        [Min(0.02f)] public float portalRimWidth = 0.375f;
        [Min(0f)] public float portalStartRadius = 1.2f;
        [Min(0f)] public float portalJaggedness = 0.65f;
        public Color portalColor = new Color(0.66f,0.28f,0.9f,0.9f);
        [Min(0f)] public float leapLiftHeight = 1.4f;
        public Sprite[] hunterRaise; // 방향 S,SW,W,NW,N,NE,E,SE × 기존 1/2/3번 자세
        [Min(1)] public float impactFps = 20f;
        [Min(0.1f)] public float markerSize = 0.7f;
        public float markerHeight = 1.5f;
        [Range(0f,1f)] public float impactGain = 0.65f;
        [Range(0f,1f)] public float transitionGain = 0.55f;
        public Color lava = new Color(1f,0.38f,0.12f);
        public Color platform = new Color(0.48f,0.72f,1f);
        public Color graveyard = new Color(0.8f,0.35f,1f);
        public Color ruins = new Color(0.35f,0.85f,1f);
        public static BossAddedActionLibrary Load() => Resources.Load<BossAddedActionLibrary>(ResourcePath);
    }
}
