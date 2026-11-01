using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>C-owned bridge: reads A/D state without managing HP, pause or inventory.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerStateController))]
    public sealed class PlayerAutoSkillSource : AutoSkillSource
    {
        [SerializeField] private GameFlow gameFlow;
        private PlayerStateController player;
        private GameFlow subscribedFlow;

        public override bool CanSimulate => isActiveAndEnabled && player != null
            && player.isActiveAndEnabled && gameFlow != null && gameFlow.isActiveAndEnabled
            && gameFlow.IsPlaying && Time.timeScale > 0f && !player.IsGameOverRequested
            && !player.IsSoulTimeExpired
            && (player.Form == PlayerForm.Soul || (player.CurrentBody != null && player.CurrentHp > 0f));

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            Bind();
        }

        private void Start() => Bind();
        private void OnEnable() => Bind();

        /// <summary>D may wire the flow explicitly without touching A/D code.</summary>
        public void Configure(GameFlow flow)
        {
            Unbind();
            RequestReset();
            gameFlow = flow;
            player = GetComponent<PlayerStateController>();
            Bind();
        }

        private void Bind()
        {
            if (subscribedFlow == gameFlow) return;
            Unbind();
            if (gameFlow == null) return;
            subscribedFlow = gameFlow;
            subscribedFlow.RunResetRequested += RequestReset;
        }

        // Keep the new-run subscription while disabled so no previous-run timer survives.
        private void OnDestroy() => Unbind();

        private void Unbind()
        {
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= RequestReset;
            subscribedFlow = null;
        }
    }
}
