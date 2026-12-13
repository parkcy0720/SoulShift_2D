using UnityEngine;

namespace SoulShift.Enemies
{
    /// <summary>적 한 종류의 변경되지 않는 설정 원본.</summary>
    [CreateAssetMenu(fileName = "EnemyDefinition", menuName = "Soul Shift/Enemies/Enemy Definition")]
    public sealed class EnemyDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("표시 이름과 별개인 고유 ID. 사망 이벤트와 시체 계약에 사용한다.")]
        private string id = "enemy.basic";
        [SerializeField] private string displayName = "Basic Enemy";
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float moveSpeed = 2f;
        [SerializeField, Min(0f)] private float detectionRange = 6f;
        [SerializeField, Tooltip("켜면 탐지 범위와 무관하게 대상이 있는 동안 계속 추적한다. 끄면 탐지 범위 밖에서는 Idle.")]
        private bool alwaysChase;
        [SerializeField, Min(0f)] private float attackRange = 1.25f;
        [SerializeField, Min(0f), Tooltip("한 번의 기본 공격으로 적용할 피해량.")]
        private float attackDamage = 10f;
        [SerializeField, Min(0.01f), Tooltip("공격 요청 사이의 시간(초). 실제 피해 적용은 공격 시스템 담당.")]
        private float attackInterval = 1f;
        [SerializeField, Tooltip("접근 경로 모양. Straight=직선(기본), Detour=적마다 고정된 각도로 우회. AD-Q10 임시안(제안, 팀 합의 대기).")]
        private EnemyChaseStyle chaseStyle = EnemyChaseStyle.Straight;
        [SerializeField, Range(0f, EnemyChaseMath.MaxDetourAngle), Tooltip("Detour일 때 적마다 뽑는 우회 각도(도)의 최소값.")]
        private float detourAngleMin = 20f;
        [SerializeField, Range(0f, EnemyChaseMath.MaxDetourAngle), Tooltip("Detour일 때 우회 각도(도)의 최대값.")]
        private float detourAngleMax = 55f;
        [SerializeField, Min(0f), Tooltip("Detour일 때 대상까지 이 거리 이내면 직선으로 수렴한다(공격 사거리보다 작으면 사거리를 쓴다).")]
        private float convergeDistance = 3f;
        [SerializeField] private bool leavesPossessableCorpse = true;
        [SerializeField, Min(0.1f)] private float corpseLifetime = 10f;

        public string Id => id;
        public string DisplayName => displayName;
        public float MaxHealth => maxHealth;
        public float MoveSpeed => moveSpeed;
        public float DetectionRange => detectionRange;
        public bool AlwaysChase => alwaysChase;
        public float AttackRange => attackRange;
        public float AttackDamage => attackDamage;
        public float AttackInterval => attackInterval;
        public EnemyChaseStyle ChaseStyle => chaseStyle;
        public float DetourAngleMin => detourAngleMin;
        public float DetourAngleMax => detourAngleMax;
        public float ConvergeDistance => convergeDistance;
        public bool LeavesPossessableCorpse => leavesPossessableCorpse;
        public float CorpseLifetime => corpseLifetime;

        public bool IsValid => !string.IsNullOrWhiteSpace(id)
                               && maxHealth > 0f
                               && moveSpeed >= 0f
                               && detectionRange >= attackRange
                               && attackRange >= 0f
                               && attackDamage >= 0f
                               && attackInterval > 0f
                               && corpseLifetime > 0f;

        private void OnValidate()
        {
            maxHealth = Mathf.Max(1f, maxHealth);
            moveSpeed = Mathf.Max(0f, moveSpeed);
            attackRange = Mathf.Max(0f, attackRange);
            detectionRange = Mathf.Max(attackRange, detectionRange);
            attackDamage = Mathf.Max(0f, attackDamage);
            attackInterval = Mathf.Max(0.01f, attackInterval);
            convergeDistance = Mathf.Max(0f, convergeDistance);
            detourAngleMax = Mathf.Max(detourAngleMin, detourAngleMax);
            corpseLifetime = Mathf.Max(0.1f, corpseLifetime);
        }
    }
}
