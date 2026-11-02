using SoulShift.Combat;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.SkillsIntegration;
using UnityEngine;

namespace SoulShift.Integration
{
    /// <summary>
    /// 적 스킬 소스(C의 EnemyAutoSkillSource)에 B의 적 행동 정책을 얹는다. 프리팹에는 이 클래스만 붙인다.
    /// 새 스킬을 시전하려면 아래를 모두 만족해야 한다. 하나라도 아니면 CanSimulate가 false다.
    /// - 살아 있다(EnemyHealth)
    /// - 기절·밀쳐내기 중이 아니다(EnemyStatusEffects.IsActionBlocked). 둔화는 스킬에 영향이 없다.
    /// - 플레이어가 발동 거리 안에 있다(EnemyBrain2D.Target, 화면 밖 적이 쏘지 않게)
    /// AutoSkillBehaviour는 CanSimulate가 false이면 쿨다운과 효과 진행을 함께 멈춘다. 시전 게이트와 효과 진행 게이트가
    /// C 코드에서 분리돼 있지 않아 이미 나간 효과도 같이 멈춘다(한계, TBD). 그래서 쿨다운은 보존되지만 비행 중 효과는 정지한다.
    /// 사망은 일시 정지가 아니라 종료라서 EnemyHealth.Died에서 RequestReset으로 효과를 바로 정리한다.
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
                if (!isActiveAndEnabled || flow == null || !flow.isActiveAndEnabled || !flow.IsPlaying
                    || Time.timeScale <= 0f || health == null || !health.isActiveAndEnabled || !health.IsAlive)
                {
                    return false;
                }

                if (status != null && status.IsActionBlocked)
                {
                    return false;
                }

                return IsPlayerInRange();
            }
        }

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

        private void Update() => EnsureWired();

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
