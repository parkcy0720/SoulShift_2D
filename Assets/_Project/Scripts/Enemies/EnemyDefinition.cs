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
            corpseLifetime = Mathf.Max(0.1f, corpseLifetime);
        }
    }
}
