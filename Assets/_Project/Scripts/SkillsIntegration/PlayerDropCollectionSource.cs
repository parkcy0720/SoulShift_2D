using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>C-owned read-only bridge. D assigns the run's GameFlow explicitly.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(PlayerStateController))]
    public sealed class PlayerDropCollectionSource : DropCollectionSource
    {
        [SerializeField] private GameFlow gameFlow;
        private PlayerStateController player;

        private void Awake() => player = GetComponent<PlayerStateController>();

        public override bool CanCollect => isActiveAndEnabled && player != null
            && player.isActiveAndEnabled && gameFlow != null && gameFlow.isActiveAndEnabled
            && gameFlow.IsPlaying && Time.timeScale > 0f
            && player.Form == PlayerForm.Body && player.CurrentBody != null
            && player.CurrentHp > 0f && !player.IsGameOverRequested;
        // Read HP before moving potions; coins continue using CanCollect.
        public override bool CanCollectPotion => CanCollect && player.CurrentHp < player.MaxHp;
    }
}
