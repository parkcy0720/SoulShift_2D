using UnityEngine;

namespace SoulShift.Player
{
    public enum BodyBasicAttackKind
    {
        None,
        MeleeCone,
        CircleArea,
        Stab,

        // 에셋에는 정수로 저장되므로 값을 명시해 고정한다. (CircleArea = 2 골렘, Stab = 3 암살자)
        RandomProjectile = 4
    }

    /// <summary>
    /// 빙의 가능한 육체 1종의 기본 능력치. 런타임에 값을 바꾸지 않고 읽기만 한다.
    /// </summary>
    [CreateAssetMenu(fileName = "Body_", menuName = "SoulShift/Body Definition")]
    public class BodyDefinition : ScriptableObject
    {
        public const float DefaultAttackSpeed = 10f;
        public const float DefaultAttackIntervalBase = 10f;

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

        [Tooltip("기획서 §8의 육체 공속 수치. 높을수록 빠르게 공격한다. 공격 주기(초) = 환산 기준값 ÷ 공속")]
        [SerializeField, Min(0.01f)] private float attackSpeed = DefaultAttackSpeed;

        [Tooltip("공속 환산 기준값(초). 공속 수치가 이 값과 같으면 1초에 1회 공격한다. 팀 합의 전 제안값이다.")]
        [SerializeField, Min(0.01f)] private float attackIntervalBase = DefaultAttackIntervalBase;

        [Tooltip("공격 사거리(유닛). CircleArea는 이 반지름 안의 모든 적에게 피해를 준다.")]
        [SerializeField, Min(0f)] private float attackRange;

        [Tooltip("MeleeCone 공격의 전체 부채꼴 각도")]
        [SerializeField, Range(1f, 360f)] private float attackArcDegrees = 90f;

        public string Id => id;
        public string DisplayName => displayName;
        public float MaxHp => maxHp;
        public float MoveSpeed => moveSpeed;
        public BodyBasicAttackKind BasicAttackKind => basicAttackKind;
        public float AttackDamage => attackDamage;
        public float AttackSpeed => attackSpeed;

        /// <summary>
        /// 공속 수치를 공격 주기(초)로 환산한 값. 환산식은 이 속성 한 곳에만 둔다.
        /// </summary>
        public float AttackIntervalSeconds =>
            attackSpeed > 0f && attackIntervalBase > 0f ? attackIntervalBase / attackSpeed : 0f;
        public float AttackRange => attackRange;
        public float AttackArcDegrees => attackArcDegrees;

        public bool HasUsableBasicAttack => basicAttackKind != BodyBasicAttackKind.None
                                            && attackDamage > 0f
                                            && AttackIntervalSeconds > 0f
                                            && attackRange > 0f;

        private void OnValidate()
        {
            maxHp = Mathf.Max(1f, maxHp);
            moveSpeed = Mathf.Max(0f, moveSpeed);
            attackDamage = Mathf.Max(0f, attackDamage);
            attackSpeed = Mathf.Max(0.01f, attackSpeed);
            attackIntervalBase = Mathf.Max(0.01f, attackIntervalBase);
            attackRange = Mathf.Max(0f, attackRange);
            attackArcDegrees = Mathf.Clamp(attackArcDegrees, 1f, 360f);
        }
    }
}
