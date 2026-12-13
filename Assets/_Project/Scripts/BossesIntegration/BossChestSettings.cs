using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.Bosses
{
    /// <summary>
    /// 보스 상자 설정(#421). Resources/BossChestSettings 에셋을 BossChestSpawner가 읽는다.
    /// 수치(코인 개수·개당 값·물약 회복량)는 시험값(TBD)이며 여기서 바꾼다. 드롭 에셋은 C의 DropDefinition을 쓰고,
    /// 사양의 코인 개당 값·물약 회복량과 같은 Amount를 가진 정의를 목록에서 찾는다(없으면 그 드롭은 건너뛰고 경고).
    /// </summary>
    [CreateAssetMenu(fileName = "BossChestSettings", menuName = "Soul Shift/Bosses/Boss Chest Settings")]
    public sealed class BossChestSettings : ScriptableObject
    {
        [SerializeField, Tooltip("보스 단계별 사양. 최종 보스(Final)는 상자를 남기지 않는다.")]
        private BossChestTier[] tiers = BossChestRules.DefaultTiers();

        [SerializeField, Tooltip("상자가 쓸 수 있는 코인·물약 DropDefinition 목록. Amount가 사양 값과 같은 것을 고른다.")]
        private DropDefinition[] dropDefinitions = System.Array.Empty<DropDefinition>();

        [SerializeField, Min(0.1f), Tooltip("드롭이 상자 둘레에 흩어지는 반지름(유닛).")]
        private float scatterRadius = 0.8f;

        [SerializeField, Tooltip("상자가 주는 환경 공격 종류 정책(AD-Q44 TBD). 기본은 보스 번호 순환.")]
        private BossChestEnvironmentPolicy environmentPolicy = BossChestEnvironmentPolicy.CycleBySpawnIndex;

        [SerializeField, Min(0), Tooltip("정책이 Fixed일 때 줄 환경 공격 종류 번호((int)EnvironmentAttackKind).")]
        private int fixedEnvironmentAttack;

        [SerializeField, Tooltip("확인 화면(RewardOffered 구독)도, 기존 선택 화면(SelectionRequested 구독)도 없을 때 열자마자 3종을 자동 수령한다(#690 폴백). 끄면 구독자가 생길 때까지 보류한다.")]
        private bool autoClaimWithoutScreen = true;

        public BossChestEnvironmentPolicy EnvironmentPolicy => environmentPolicy;
        public int FixedEnvironmentAttack => fixedEnvironmentAttack;
        public bool AutoClaimWithoutScreen => autoClaimWithoutScreen;
        public BossChestTier[] Tiers => tiers;
        public DropDefinition[] DropDefinitions => dropDefinitions;
        public float ScatterRadius => scatterRadius;

        public static BossChestSettings CreateDefault()
        {
            var settings = CreateInstance<BossChestSettings>();
            settings.tiers = BossChestRules.DefaultTiers();
            return settings;
        }
    }
}
