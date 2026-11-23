using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>그림자 질주 표시 전용 값. 이동 속도·적 통과·스킬 지속시간은 C가 관리한다.</summary>
    [CreateAssetMenu(menuName = "SoulShift/Art/Shadow Dash Visual Settings")]
    public sealed class PlayerShadowDashVisualSettings : ScriptableObject
    {
        public const string ResourcePath = "ShadowDashVisualSettings";
        [SerializeField] private Sprite sprite;
        [SerializeField] private Vector2 worldSize = new Vector2(1.6f, 0.55f);
        [SerializeField, Min(0.02f)] private float lifetime = 0.22f;
        [SerializeField, Min(0.02f)] private float interval = 0.06f;
        [SerializeField] private int sortingOffset = 1;
        public Sprite Sprite => sprite;
        public Vector2 WorldSize => new Vector2(Mathf.Max(0.01f, worldSize.x), Mathf.Max(0.01f, worldSize.y));
        public float Lifetime => Mathf.Max(0.02f, lifetime);
        public float Interval => Mathf.Max(0.02f, interval);
        public int SortingOffset => sortingOffset;
    }
}
