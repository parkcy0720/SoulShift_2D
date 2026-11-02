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
        [Tooltip("비우면 같은 Scene에서 찾는다. D 소유 이동 가능 영역을 읽기만 한다.")]
        [SerializeField] private MapBounds mapBounds;
        private PlayerStateController player;
        private GameFlow subscribedFlow;

        public override bool CanSimulate => isActiveAndEnabled && player != null
            && player.isActiveAndEnabled && gameFlow != null && gameFlow.isActiveAndEnabled
            && gameFlow.IsPlaying && Time.timeScale > 0f && !player.IsGameOverRequested
            && !player.IsSoulTimeExpired
            && (player.Form == PlayerForm.Soul || (player.CurrentBody != null && player.CurrentHp > 0f));

        public override bool TryGetPlayableArea(out Rect area)
        {
            if (mapBounds == null)
            {
                foreach (var candidate in FindObjectsByType<MapBounds>(FindObjectsSortMode.None))
                {
                    if (candidate.gameObject.scene != gameObject.scene) continue;
                    mapBounds = candidate;
                    break;
                }
            }
            area = mapBounds != null ? mapBounds.PlayableArea : default;
            return mapBounds != null;
        }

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
