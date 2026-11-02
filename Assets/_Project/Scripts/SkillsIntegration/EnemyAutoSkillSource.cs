using SoulShift.Combat;
using SoulShift.Core;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>C-owned read-only bridge. B owns health, level and enemy action policy.</summary>
    [DisallowMultipleComponent]
    public class EnemyAutoSkillSource : AutoSkillSource
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private MapBounds mapBounds;
        private GameFlow subscribedFlow;

        public override bool UsesExternalSkillLevel => true;
        public override bool IsEnemyCaster => true;
        public override bool IsRuntimeValid
        {
            get
            {
                var health = GetComponentInParent<IDamageable>();
                return health is Behaviour b && b.isActiveAndEnabled && health.IsAlive;
            }
        }
        public override bool CanStartNewCast => CanSimulate && CanMaintainWarning;
        public override bool CanMaintainWarning
        {
            get
            {
                var status = GetComponentInParent<IEnemyStatusEffects>();
                return CanSimulate && (status == null || (!status.IsStunned && !status.IsKnockedBack));
            }
        }
        public override MonoBehaviour ResolveLeapReceiver() => SkillLeapAdapter.Resolve(this);
        public override bool CanSimulate => LifecycleAllowed;
        private bool LifecycleAllowed
        {
            get
            {
                var health = GetComponentInParent<IDamageable>();
                return isActiveAndEnabled && gameFlow != null && gameFlow.isActiveAndEnabled
                    && gameFlow.IsPlaying && Time.timeScale > 0f && health is Behaviour behaviour
                    && behaviour.isActiveAndEnabled && health.IsAlive;
            }
        }

        public override bool TryGetSkillLevel(out int level)
        {
            level = 0;
            // Do not cache a missing/destroyed provider; B may attach it after this component.
            var provider = GetComponentInParent<IEnemySkillLevelSource>();
            if (!(provider is Behaviour behaviour) || !behaviour.isActiveAndEnabled) return false;
            var current = provider.CurrentSkillLevel;
            if (current < 1 || current > 3) return false;
            level = current;
            return true;
        }

        public override bool TryGetPlayableArea(out Rect area)
        {
            area = mapBounds != null ? mapBounds.PlayableArea : default;
            return mapBounds != null;
        }

        public void Configure(GameFlow flow, MapBounds bounds = null)
        {
            Unbind();
            RequestReset();
            gameFlow = flow;
            mapBounds = bounds;
            Bind();
        }

        private void Awake() => Bind();
        private void OnEnable() => Bind();
        private void Start() => Bind();
        // Keep reset subscription while disabled, as for PlayerAutoSkillSource.
        private void OnDestroy() => Unbind();
        private void Bind()
        {
            if (subscribedFlow == gameFlow) return;
            Unbind();
            if (gameFlow == null) return;
            subscribedFlow = gameFlow;
            subscribedFlow.RunResetRequested += RequestReset;
        }
        private void Unbind()
        {
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= RequestReset;
            subscribedFlow = null;
        }
    }
}
