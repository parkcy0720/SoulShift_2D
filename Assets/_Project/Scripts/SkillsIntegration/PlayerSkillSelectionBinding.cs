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
        private const int VisibleSkillCandidates = 3;
        private const string RerollSound = "ui.skill_reroll";

        [SerializeField] private BodySkillCandidateCatalog catalog;
        [SerializeField, Min(1), Tooltip("모든 후보가 만렙일 때 코인 선택 보상. 초기값 10(AD-SK01, 시험값).")]
        private int emptyCandidateCoinReward = SkillSelectionSession.DefaultCoinReward;
        private PossessionSystem possession;
        private PlayerStateController player;
        private PossessionEffect effect;
        private CoinWallet wallet;
        private string pendingBodyId;
        private bool hasPendingBody;
        public SkillSelectionSession Session { get; private set; }

        /// <summary>육체별 스킬 계열 판정(#557)에도 쓰는 같은 카탈로그. 읽기 전용이다.</summary>
        public BodySkillCandidateCatalog Catalog => catalog;

        public bool CanReroll(long sessionId) => Session != null && Session.CanReroll(sessionId, wallet);

        /// <summary>Called with the offer ID captured when the selection UI showed the cards.</summary>
        public bool TryReroll(long sessionId)
        {
            if (Session == null || !Session.TryReroll(sessionId, wallet)) return false;

            SoulSfx.Play(RerollSound, .55f, presentation: true);
            return true;
        }

        private void Awake()
        {
            Session = new SkillSelectionSession(GetComponent<SkillInventory>(), emptyCandidateCoinReward,
                VisibleSkillCandidates);
            possession = GetComponent<PossessionSystem>();
            player = GetComponent<PlayerStateController>();
            wallet = GetComponent<CoinWallet>();
            // Like the loss binding, disabling this component must not drop confirmed game events.
            effect = GetComponent<PossessionEffect>();
            possession.Possessed += OnPossessed;
            player.FormChanged += OnFormChanged;
            player.BodyDied += OnBodyDied;
            if (effect != null) effect.RiseFinished += OnRiseFinished;
        }

        private void OnFormChanged(PlayerForm form)
        {
            hasPendingBody = false;
            Session.TryInvalidate(Session.SessionId);
        }

        private void OnBodyDied()
        {
            hasPendingBody = false;
            Session.TryInvalidate(Session.SessionId);
        }

        private void OnPossessed(BodyDefinition body, PossessionKind kind)
        {
            // 빙의 연출(몸이 일어나는 장면)이 있으면 끝난 뒤에 선택창을 연다. 연출이 없으면 바로 연다.
            if (effect != null && effect.WillPlayFor(body))
            {
                pendingBodyId = body.Id;
                hasPendingBody = true;
                return;
            }

            hasPendingBody = false;
            BeginSelection(body == null ? null : body.Id);
        }

        private void OnRiseFinished()
        {
            if (!hasPendingBody) return;
            hasPendingBody = false;
            BeginSelection(pendingBodyId);
        }

        private void BeginSelection(string bodyId)
        {
            // 스킬이 가득 차도 먼저 스킬을 고른다. 새 스킬을 고르면 그때 버릴 스킬을 고르는 교체 창이 열리고, 이미 가진 스킬은 칸 없이 레벨업한다(2026-12-05: 가득 참 확인창 제거).
            if (!Session.TryBegin(bodyId, catalog))
                Debug.LogWarning($"{name}: 기존 스킬 교체 처리와 충돌하여 선택 세션을 시작하지 못했습니다.", this);
        }

        private void OnDestroy()
        {
            if (possession != null) possession.Possessed -= OnPossessed;
            if (effect != null) effect.RiseFinished -= OnRiseFinished;
            if (player != null)
            {
                player.FormChanged -= OnFormChanged;
                player.BodyDied -= OnBodyDied;
            }
            Session?.Dispose();
        }
    }
}
