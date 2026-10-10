using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 빙의 가능한 육체 1종의 기본 능력치. 런타임에 값을 바꾸지 않고 읽기만 한다.
    /// 공격 관련 값(공격력·주기·사거리·공격 방식)은 전투 담당과 합의한 뒤 추가한다.
    /// </summary>
    [CreateAssetMenu(fileName = "Body_", menuName = "SoulShift/Body Definition")]
    public class BodyDefinition : ScriptableObject
    {
        [Tooltip("런타임 판정에 쓰는 고유 ID. 예: knight, mage, assassin, golem")]
        [SerializeField] private string id;

        [Tooltip("HUD에 표시할 이름")]
        [SerializeField] private string displayName;

        [SerializeField, Min(1f)] private float maxHp = 100f;

        [Tooltip("초당 이동 거리(유닛)")]
        [SerializeField, Min(0f)] private float moveSpeed = 3f;

        public string Id => id;
        public string DisplayName => displayName;
        public float MaxHp => maxHp;
        public float MoveSpeed => moveSpeed;
    }
}
