using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>기존 PNG의 GUID/internalID를 그대로 참조하는 환경 공격 표시 전용 목록.</summary>
    [CreateAssetMenu(menuName = "SOUL SHIFT/Art/Boss Hazard VFX")]
    public sealed class BossHazardVfxLibrary : ScriptableObject
    {
        public const string ResourcePath = "BossHazardVfxLibrary";
        public Sprite[] furnace;
        public Sprite[] beam;
        public Sprite beamLeft;
        public Sprite beamRight;
        public Sprite[] rift;
        [Min(1f)] public float furnaceFps = 16f;
        [Min(1f)] public float beamFps = 20f;
        [Min(1f)] public float riftFps = 16f;
    }
}
