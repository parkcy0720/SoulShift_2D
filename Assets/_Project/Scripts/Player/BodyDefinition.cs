using UnityEngine;

namespace SoulShift.Player
{
    public enum BodyBasicAttackKind
    {
        None,
        MeleeCone
    }

    /// <summary>
    /// 빙의 가능한 육체 1종의 기본 능력치. 런타임에 값을 바꾸지 않고 읽기만 한다.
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

        [Header("기본 공격")]
        [SerializeField] private BodyBasicAttackKind basicAttackKind;

        [SerializeField, Min(0f)] private float attackDamage;

        [Tooltip("공속 수치 환산 전까지 초 단위로 직접 설정한다.")]
        [SerializeField, Min(0.01f)] private float attackIntervalSeconds = 1f;

        [SerializeField, Min(0f)] private float attackRange;

        [Tooltip("MeleeCone 공격의 전체 부채꼴 각도")]
        [SerializeField, Range(1f, 360f)] private float attackArcDegrees = 90f;

        public string Id => id;
        public string DisplayName => displayName;
        public float MaxHp => maxHp;
        public float MoveSpeed => moveSpeed;
        public BodyBasicAttackKind BasicAttackKind => basicAttackKind;
        public float AttackDamage => attackDamage;
        public float AttackIntervalSeconds => attackIntervalSeconds;
        public float AttackRange => attackRange;
        public float AttackArcDegrees => attackArcDegrees;

        public bool HasUsableBasicAttack => basicAttackKind != BodyBasicAttackKind.None
                                            && attackDamage > 0f
                                            && attackIntervalSeconds > 0f
                                            && attackRange > 0f;

        private void OnValidate()
        {
            maxHp = Mathf.Max(1f, maxHp);
            moveSpeed = Mathf.Max(0f, moveSpeed);
            attackDamage = Mathf.Max(0f, attackDamage);
            attackIntervalSeconds = Mathf.Max(0.01f, attackIntervalSeconds);
            attackRange = Mathf.Max(0f, attackRange);
            attackArcDegrees = Mathf.Clamp(attackArcDegrees, 1f, 360f);
        }
    }
}
