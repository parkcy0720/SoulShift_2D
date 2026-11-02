using SoulShift.Player;
using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.SkillsIntegration
{
    /// <summary>C-owned bridge. D reads Session and supplies UI, pause and run-reset wiring.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PossessionSystem), typeof(SkillInventory))]
    public sealed class PlayerSkillSelectionBinding : MonoBehaviour
    {
        [SerializeField] private BodySkillCandidateCatalog catalog;
        [SerializeField, Min(1), Tooltip("모든 후보가 Lv5일 때 코인 선택 보상. 초기값 100.")]
        private int emptyCandidateCoinReward = 100;
        private PossessionSystem possession;
        private PlayerStateController player;
        public SkillSelectionSession Session { get; private set; }

        private void Awake()
        {
            Session = new SkillSelectionSession(GetComponent<SkillInventory>(), emptyCandidateCoinReward);
            possession = GetComponent<PossessionSystem>();
            player = GetComponent<PlayerStateController>();
            // Like the loss binding, disabling this component must not drop confirmed game events.
            possession.Possessed += OnPossessed;
            player.FormChanged += OnFormChanged;
            player.BodyDied += OnBodyDied;
        }

        private void OnFormChanged(PlayerForm form) => Session.TryInvalidate(Session.SessionId);
        private void OnBodyDied() => Session.TryInvalidate(Session.SessionId);

        private void OnPossessed(BodyDefinition body, PossessionKind kind)
        {
            if (!Session.TryBegin(body == null ? null : body.Id, catalog))
                Debug.LogWarning($"{name}: 기존 스킬 교체 처리와 충돌하여 선택 세션을 시작하지 못했습니다.", this);
        }

        private void OnDestroy()
        {
            if (possession != null) possession.Possessed -= OnPossessed;
            if (player != null)
            {
                player.FormChanged -= OnFormChanged;
                player.BodyDied -= OnBodyDied;
            }
            Session?.Dispose();
        }
    }
}
