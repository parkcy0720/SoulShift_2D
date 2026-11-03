using UnityEngine;
namespace SoulShift.Skills.Automatic
{
    /// <summary>C-owned presentation settings. Shared by enemy skills only.</summary>
    [CreateAssetMenu(menuName = "SoulShift/Skills/Enemy Telegraph Settings")]
    public sealed class EnemySkillTelegraphSettings : ScriptableObject
    {
        [Min(.01f)] public float WarningSeconds = .8f;
        public GameObject AreaPrefab;
        public GameObject ImpactPrefab;
        [Min(.01f)] public float AreaVisibleRadius = 1.375f;
        [Min(.01f)] public float ImpactVisibleRadius = 1.25f;
        private static EnemySkillTelegraphSettings current;
        public static EnemySkillTelegraphSettings Current
        {
            get
            {
                if (current == null) current = Resources.Load<EnemySkillTelegraphSettings>("EnemySkillTelegraphSettings");
                if (current == null) current = CreateInstance<EnemySkillTelegraphSettings>();
                return current;
            }
        }
        private void OnValidate()
        {
            WarningSeconds = Valid(WarningSeconds, .8f);
            AreaVisibleRadius = Valid(AreaVisibleRadius, 1.375f);
            ImpactVisibleRadius = Valid(ImpactVisibleRadius, 1.25f);
        }
        private static float Valid(float x, float fallback) => float.IsNaN(x) || float.IsInfinity(x) || x <= 0 ? fallback : x;
    }
}
