using UnityEngine;

namespace SoulShift.Player
{
    [CreateAssetMenu(menuName = "SoulShift/Audio/Soft SFX Settings")]
    public sealed class SoulSfxSettings : ScriptableObject
    {
        [Range(0f, 1f)] public float masterVolume = .9f; // #614: 배경음에 묻히지 않게 0.65에서 올린 임시값
        [Range(1, 24)] public int maxVoices = 12;
        [Range(800f, 10000f)] public float lowPassHz = 6000f;
        [Min(0f)] public float repeatInterval = .14f;
        [Range(0f, .2f)] public float windVolume = .035f;
        [Range(0f, .2f)] public float leavesVolume = .018f;
    }
}
