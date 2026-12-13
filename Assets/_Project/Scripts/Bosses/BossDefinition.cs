using SoulShift.Enemies;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 한 종류의 설정 원본. 전투 수치는 <see cref="EnemyDefinition"/>을 그대로 쓰고,
    /// 이 에셋은 등장 순서·보상·프리팹·크기만 더한다. 제한 시간은 없다(DEC-01로 폐기된 "등장 후 5분 내 처치" 규칙).
    /// 수치는 모두 임시값(TBD)이다.
    /// </summary>
    [CreateAssetMenu(fileName = "BossDefinition", menuName = "Soul Shift/Bosses/Boss Definition")]
    public sealed class BossDefinition : ScriptableObject
    {
        [SerializeField, Tooltip("체력·이속·공격력·공격 주기 등 전투 수치. 시체를 남기지 않는(LeavesPossessableCorpse 꺼짐) 정의여야 한다.")]
        private EnemyDefinition enemy;

        [SerializeField, Min(0), Tooltip("RunClock.BossTimeReached 번호와 1:1로 대응한다. 0: 1차 중간, 1: 2차 중간, 2: 최종.")]
        private int spawnIndex;

        [SerializeField, Tooltip("켜면 이 보스의 처치가 클리어(GameFlow.Clear)로 이어진다.")]
        private bool isFinal;

        [SerializeField, Min(0), Tooltip("(폐지, #421) 처치 즉시 코인 지급은 없어졌다. 상자 드롭은 BossChestSettings가 정한다. 값은 호환을 위해 남겨 둔 미사용 필드.")]
        private int rewardCoin;

        [SerializeField, Min(0), Tooltip("(폐지, #421) 처치 즉시 HP 지급은 없어졌다. 물약 회복량은 BossChestSettings가 정한다. 미사용 필드.")]
        private int rewardHp;

        [SerializeField, Tooltip("생성할 프리팹. EnemyLifecycle2D 등 적 컴포넌트를 가진 Prefab Variant.")]
        private GameObject prefab;

        [SerializeField, Min(0.1f), Tooltip("일반 적 대비 크기 배율. 프리팹 Transform·충돌체에 이미 반영된 값이며, 프리팹과 어긋나지 않는지 점검하는 기준이다.")]
        private float sizeScale = 2f;

        public EnemyDefinition Enemy => enemy;
        public int SpawnIndex => spawnIndex;
        public bool IsFinal => isFinal;
        public int RewardCoin => rewardCoin;
        public int RewardHp => rewardHp;
        public GameObject Prefab => prefab;
        public float SizeScale => sizeScale;

        /// <summary>프리팹을 뺀 데이터 검증. 보스는 빙의 가능한 시체를 남기면 안 되므로 그 설정도 확인한다.</summary>
        public bool IsValid => enemy != null
                               && enemy.IsValid
                               && !enemy.LeavesPossessableCorpse
                               && spawnIndex >= 0
                               && sizeScale > 0f;

        private void OnValidate()
        {
            spawnIndex = Mathf.Max(0, spawnIndex);
            rewardCoin = Mathf.Max(0, rewardCoin);
            rewardHp = Mathf.Max(0, rewardHp);
            sizeScale = Mathf.Max(0.1f, sizeScale);
        }
    }
}
