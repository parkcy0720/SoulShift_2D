using SoulShift.Combat;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.SkillsIntegration;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 적 스킬 소스(C의 EnemyAutoSkillSource)에 B의 적 행동 정책을 얹는다. 프리팹에는 이 클래스만 붙인다.
    /// 게이트를 둘로 나눈다.
    /// - CanSimulate(공통 진행 조건): 살아 있고(EnemyHealth) GameFlow가 진행 중이며 일시정지가 아니다. 거짓이면 쿨다운과 이미 나간 효과가 모두 멈춘다.
    /// - CanStartNewCast(새 시전 조건): 기절·밀쳐내기 중이 아니고(EnemyStatusEffects.IsActionBlocked) 플레이어가 발동 거리 안에 있다
    ///   (EnemyBrain2D.Target, 화면 밖 적이 쏘지 않게). 거짓이면 새 시전과 쿨다운만 멈추고(쿨다운 보존) 이미 나간 투사체·장판·번개는 계속 진행된다.
    /// 아군 전환(#295) 중에는 자동 스킬이 플레이어를 맞히지 못하게 새 시전·예고·이미 나간 효과의 진행을 모두 멈추고,
    /// 전환되는 순간 이미 날아가던 효과는 RequestReset으로 정리한다. 전환이 끝나면 일반 적 정책으로 돌아간다.
    /// 둔화는 스킬에 영향이 없다. 사망은 일시 정지가 아니라 종료라서 EnemyHealth.Died에서 RequestReset으로 효과를 바로 정리한다.
    /// GameFlow·MapBounds는 지연 연결한다(프리팹은 씬 객체를 가질 수 없다). 참조는 캐시해 스킬 3개 × 매 프레임의 탐색 비용을 없앤다.
    /// 주의: 부모 클래스의 Awake/OnEnable/Start/OnDestroy는 private이라 같은 이름을 정의하면 Unity가 부모 것을 부르지 않는다.
    /// 그래서 Update/OnDisable만 쓴다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyStatusAwareSkillSource : EnemyAutoSkillSource
    {
        /// <summary>발동 거리를 정하지 못한 스킬의 기본값(유닛). 화면 가장자리 정도.</summary>
        public const float DefaultActivationDistance = 12f;

        [SerializeField, Min(0f), Tooltip("플레이어가 이 거리(유닛) 안에 있을 때만 새 스킬을 시전한다. 0이면 거리를 보지 않는다. 임시값(TBD)")]
        private float activationDistance = DefaultActivationDistance;

        private static MapBounds cachedBounds;

        private GameFlow flow;
        private EnemyHealth health;
        private EnemyStatusEffects status;
        private EnemyBrain2D brain;
        private Behaviour levelBehaviour;
        private IEnemySkillLevelSource levelSource;
        private EnemyHealth subscribedHealth;
        private bool wasAlly;

        /// <summary>엘리트(#677)처럼 스킬 쿨타임을 고정할 때 MobElite가 설정한다. 0이면 정의 값을 쓴다.</summary>
        public float CooldownSecondsOverride { get; set; }

        public override float EnemyCooldownSecondsOverride => CooldownSecondsOverride;

        public float ActivationDistance
        {
            get => activationDistance;
            set => activationDistance = Mathf.Max(0f, value);
        }

        public override bool CanSimulate
        {
            get
            {
                EnsureWired();
                return isActiveAndEnabled && !IsAllyHeld && flow != null && flow.isActiveAndEnabled && flow.IsPlaying
                    && Time.timeScale > 0f && health != null && health.isActiveAndEnabled && health.IsAlive;
            }
        }

        public override float SimulationSpeed => brain != null ? brain.ActionTimeScale : 1f;

        // 얼림(#418) 중에는 이미 시작한 예고도 이어 가지 않는다(기절과 같은 취급). 풀리면 새 시전 조건으로 다시 시작한다.
        public override bool CanMaintainWarning => base.CanMaintainWarning && (status == null || !status.IsFrozen);

        public override bool IsCasterFrozen
        {
            get
            {
                EnsureWired();
                return status != null && status.IsFrozen;
            }
        }

        public override bool CanStartNewCast => !IsAllyHeld && (status == null || !status.IsActionBlocked) && IsPlayerInRange();

        // 아군인 동안(그리고 전환이 끝난 뒤 정리 전까지)은 자동 스킬 전체를 멈춘다. 스킬의 대상 레이어는 플레이어라서
        // 아군이 쏘면 플레이어가 맞기 때문이다. 전환·해제 때 Update에서 비행 중 효과와 경고를 한 번 정리한다(#295 리뷰).
        private bool IsAllyHeld => wasAlly || (status != null && status.IsAlly);

        // 레벨 제공부는 매번 부모에서 찾지 않고 캐시한다. 파괴·비활성이 되면 다시 찾는다.
        public override bool TryGetSkillLevel(out int level)
        {
            level = 0;
            if (levelBehaviour == null || !levelBehaviour.isActiveAndEnabled)
            {
                levelSource = null;
                levelBehaviour = null;
                var provider = GetComponentInParent<IEnemySkillLevelSource>();
                if (!(provider is Behaviour behaviour) || !behaviour.isActiveAndEnabled)
                {
                    return false;
                }

                levelSource = provider;
                levelBehaviour = behaviour;
            }

            var current = levelSource.CurrentSkillLevel;
            if (current < 1 || current > 3)
            {
                return false;
            }

            level = current;
            return true;
        }

        private void Update()
        {
            EnsureWired();
            var ally = status != null && status.IsAlly;
            if (ally != wasAlly)
            {
                wasAlly = ally;
                RequestReset();
            }
        }

        private void OnDisable()
        {
            if (subscribedHealth != null)
            {
                subscribedHealth.Died -= OnDied;
                subscribedHealth = null;
            }
        }

        private void EnsureWired()
        {
            if (health == null) health = GetComponentInParent<EnemyHealth>(true);
            if (status == null) status = GetComponentInParent<EnemyStatusEffects>(true);
            if (brain == null) brain = GetComponentInParent<EnemyBrain2D>(true);

            if (health != null && subscribedHealth != health && isActiveAndEnabled)
            {
                if (subscribedHealth != null) subscribedHealth.Died -= OnDied;
                subscribedHealth = health;
                subscribedHealth.Died += OnDied;
            }

            if (flow == null)
            {
                var instance = GameFlow.Instance;
                if (instance != null)
                {
                    flow = instance;
                    if (cachedBounds == null) cachedBounds = FindFirstObjectByType<MapBounds>();
                    Configure(instance, cachedBounds);
                }
            }

        }

        private bool IsPlayerInRange()
        {
            if (activationDistance <= 0f)
            {
                return true;
            }

            var target = brain != null ? brain.Target : null;
            if (target == null)
            {
                return false;
            }

            var offset = (Vector2)(target.position - transform.position);
            return offset.sqrMagnitude <= activationDistance * activationDistance;
        }

        // 사망한 적의 비행 중 효과를 시체 수명(10초) 동안 얼려 두지 않고 바로 정리한다.
        private void OnDied(EnemyDeathInfo _) => RequestReset();
    }
}
