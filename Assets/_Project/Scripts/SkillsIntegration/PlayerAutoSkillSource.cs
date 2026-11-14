using SoulShift.Core;
using SoulShift.Enemies;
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
        private bool mapBoundsSearched;
        private int mapBoundsSceneHandle = -1;

        public override bool CanSimulate => isActiveAndEnabled && player != null
            && player.isActiveAndEnabled && gameFlow != null && gameFlow.isActiveAndEnabled
            && gameFlow.IsPlaying && Time.timeScale > 0f && !player.IsGameOverRequested && !player.IsAttackSuspended
            && !player.IsSoulTimeExpired
            && (player.Form == PlayerForm.Soul || (player.CurrentBody != null && player.CurrentHp > 0f));

        public override MonoBehaviour ResolveLeapReceiver() => SkillLeapAdapter.Resolve(this);

        /// <summary>Forward to A's existing Heal. A rejects soul/pause/game over/full HP and caps at max HP.</summary>
        public override bool TryHealOwner(float amount) => isActiveAndEnabled && player != null
            && player.isActiveAndEnabled && player.Heal(amount);

        /// <summary>D의 카메라가 보여주는 월드 영역(정사영 카메라만). 읽기 전용이다.</summary>
        public override bool TryGetVisibleArea(out Rect area)
        {
            area = default;
            var view = Camera.main;
            if (view == null || !view.orthographic) return false;
            var height = view.orthographicSize * 2f;
            var width = height * view.aspect;
            var center = view.transform.position;
            area = new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            return width > 0f && height > 0f;
        }

        /// <summary>B의 아군 전환 면역(보스·일반 적 4종)을 읽어 잡몹만 허용한다. 읽기만 하고 B 코드는 바꾸지 않는다.</summary>
        public override bool CanMindControl(Component target)
        {
            if (target == null) return false;
            var status = target.GetComponentInParent<EnemyStatusEffects>();
            return status != null && !status.ImmuneToAllyConversion;
        }

        public override bool TryGetPlayableArea(out Rect area)
        {
            var sceneHandle = gameObject.scene.handle;
            if (mapBoundsSceneHandle != sceneHandle)
            {
                mapBoundsSceneHandle = sceneHandle;
                mapBoundsSearched = false;
                if (mapBounds != null && mapBounds.gameObject.scene != gameObject.scene) mapBounds = null;
            }
            if (mapBounds == null && !mapBoundsSearched)
            {
                mapBoundsSearched = true;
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

        /// <summary>Call after adding/replacing a map at runtime; new runs also invalidate misses.</summary>
        public void RefreshMapBounds() => mapBoundsSearched = false;

        private void ResetForNewRun()
        {
            RefreshMapBounds();
            RequestReset();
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
            ResetForNewRun();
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
            subscribedFlow.RunResetRequested += ResetForNewRun;
        }

        // Keep the new-run subscription while disabled so no previous-run timer survives.
        private void OnDestroy() => Unbind();

        private void Unbind()
        {
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= ResetForNewRun;
            subscribedFlow = null;
        }
    }
}
