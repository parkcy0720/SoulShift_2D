#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#393). 릴리스 빌드에는 컴파일되지 않는다.
using System;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Integration;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SoulShift.Player.DeveloperMode
{
    /// <summary>
    /// QA용 개발자 창(#393). Ctrl + Shift + D로 열고 닫으며, 에디터와 개발 빌드에서만 동작한다.
    /// 열려 있는 동안 GameFlow를 PauseReason.DeveloperTool로 정지하고, 닫을 때 이 사유만 푼다(ESC·스킬 선택 정지는 유지).
    /// 각 기능은 기존 시스템의 공개 API만 호출한다. 런 시간은 RunClock, 보스는 기존 등장 경로, 스킬은 SkillInventory,
    /// 붕괴·무적은 플레이어 컴포넌트가 실제 값을 가진다. 이 창은 값을 따로 저장하지 않는다.
    /// 보스 시점 이동은 이 파일, 스킬 관리와 플레이어 테스트는 같은 이름의 partial 파일에 있다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class DeveloperWindow : MonoBehaviour
    {
        private const int BossTab = 0;
        private const float LiveRefreshSeconds = 0.25f;

        /// <summary>Scene에 하나만 둔다. 자동 생성(DeveloperWindowBootstrap)이 중복 생성을 막을 때 쓴다.</summary>
        public static DeveloperWindow Instance { get; private set; }

        [SerializeField] private DeveloperWindowView view = new DeveloperWindowView();

        private GameFlow flow;
        private RunClock clock;
        private BossDirector bossDirector;
        private BossArrivalSequence bossArrival;
        private PlayerStateController player;
        private PlayerMovement movement;
        private CollapseSystem collapse;
        private SkillInventory inventory;
        private AutoSkillSetBinding skillSet;
        private MapBounds mapBounds;
        private GameFlow subscribedFlow;

        private bool pausedByWindow;
        private int currentTab = BossTab;
        private float liveRefreshTimer;

        /// <summary>창이 열려 있는지.</summary>
        public bool IsOpen => view.window != null && view.window.activeSelf;

        /// <summary>프리팹 생성기가 화면 참조를 넣을 때 쓴다.</summary>
        public void SetView(DeveloperWindowView newView) => view = newView ?? new DeveloperWindowView();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (view.window != null) view.window.SetActive(false);
            if (view.invincibleBadge != null) view.invincibleBadge.SetActive(false);
            WireCommonButtons();
            WireBossButtons();
            WireSkillButtons();
            WirePlayerButtons();
            WireCoinGrantButton();
            WireCollapseDebugButtons();
        }

        private void Start() => ResolveReferences();

        private void OnDestroy()
        {
            if (Instance != this) return;

            Close();
            UnsubscribeInventory();
            if (subscribedFlow != null) subscribedFlow.RunResetRequested -= OnRunResetRequested;
            subscribedFlow = null;
            Instance = null;
        }

        private void Update()
        {
            if (!DeveloperShortcut.IsAvailable) return;

            if (DeveloperShortcut.WasPressedThisFrame(Keyboard.current))
            {
                if (IsOpen) Close();
                else Open();
            }

            // 창이 닫혀 있고 게임이 진행 중일 때만 보스를 처치한다(정지 중에는 사망 연출·클리어가 꼬일 수 있다).
            if (!IsOpen && DeveloperShortcut.KillBossWasPressedThisFrame(Keyboard.current))
                KillAllBosses();

            if (!IsOpen) return;

            // 타이틀 이동 등으로 정지 사유가 모두 지워졌으면 창만 닫는다(풀 정지가 없다).
            if (flow == null || !flow.IsPausedFor(PauseReason.DeveloperTool))
            {
                Hide();
                return;
            }

            // 창이 열린 동안은 게임이 멈춰 있지만, 다른 화면이 값을 바꿀 수 있어 주기적으로 다시 읽는다(실제 시간 기준).
            liveRefreshTimer -= Time.unscaledDeltaTime;
            if (liveRefreshTimer <= 0f) RefreshAll();
        }

        private void LateUpdate()
        {
            if (view.invincibleBadge == null) return;
            var playing = flow != null && (flow.State == GameState.Play || flow.State == GameState.Pause);
            var show = playing && player != null && player.IsDamageBlockedForTesting;
            if (view.invincibleBadge.activeSelf != show) view.invincibleBadge.SetActive(show);
        }

        /// <summary>창을 열고 개발자 창 사유로 정지한다. PLAY·PAUSE가 아니면 열지 않고 false.</summary>
        public bool Open()
        {
            if (view.window == null) return false;
            ResolveReferences();
            if (flow == null || (flow.State != GameState.Play && flow.State != GameState.Pause)) return false;

            if (!flow.IsPausedFor(PauseReason.DeveloperTool))
            {
                if (!flow.Pause(PauseReason.DeveloperTool)) return false;
                pausedByWindow = true;
            }

            view.window.SetActive(true);
            CollectSkills();
            ShowTab(currentTab);
            RefreshAll();
            return true;
        }

        /// <summary>창을 닫고 개발자 창이 건 정지만 푼다. 다른 사유(ESC·스킬 선택)가 남아 있으면 PAUSE를 유지한다.</summary>
        public void Close()
        {
            var resume = pausedByWindow;
            Hide();
            if (resume && flow != null && flow.IsPausedFor(PauseReason.DeveloperTool))
                flow.Resume(PauseReason.DeveloperTool);
        }

        // 정지는 건드리지 않고 화면과 진행 중이던 교체 선택만 정리한다.
        private void Hide()
        {
            pausedByWindow = false;
            CancelPendingReplacement();
            if (view.window != null && view.window.activeSelf) view.window.SetActive(false);

            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null
                && events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
        }

        private void ResolveReferences()
        {
            if (flow == null) flow = GameFlow.Instance != null ? GameFlow.Instance : FindFirstObjectByType<GameFlow>();
            if (clock == null) clock = FindFirstObjectByType<RunClock>();
            if (bossDirector == null)
            {
                bossDirector = FindFirstObjectByType<BossDirector>();
                bossArrival = bossDirector != null ? bossDirector.GetComponent<BossArrivalSequence>() : null;
                // 창을 열기 전에 나온 보스도 놓치지 않도록 찾는 즉시 등장 이벤트를 구독한다(#686).
                TrackBossSpawns();
            }

            if (player == null)
            {
                player = FindFirstObjectByType<PlayerStateController>();
                if (player != null)
                {
                    movement = player.GetComponent<PlayerMovement>();
                    collapse = player.GetComponent<CollapseSystem>();
                    inventory = player.GetComponent<SkillInventory>();
                    skillSet = player.GetComponentInChildren<AutoSkillSetBinding>(true);
                }
            }

            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();

            if (flow != subscribedFlow)
            {
                if (subscribedFlow != null) subscribedFlow.RunResetRequested -= OnRunResetRequested;
                subscribedFlow = flow;
                if (subscribedFlow != null) subscribedFlow.RunResetRequested += OnRunResetRequested;
            }

            SubscribeInventory();
        }

        // 새 런: 무적은 PlayerStateController.ResetForNewRun이 끄고, 여기서는 이 창이 만든 시체만 지운다.
        private void OnRunResetRequested()
        {
            DestroySpawnedCorpses();
            CancelPendingReplacement();
            MouseAimAttack.Enabled = false;
        }

        private void RefreshAll()
        {
            liveRefreshTimer = LiveRefreshSeconds;
            RefreshBossPage();
            RefreshSkills();
            RefreshPlayerPage();
            RefreshCoinGrantButton();
            RefreshCollapseDebugPage();
        }

        // ---------------------------------------------------------------- 공통 화면

        private void WireCommonButtons()
        {
            if (view.closeButton != null) view.closeButton.onClick.AddListener(Close);
            for (var i = 0; i < view.tabButtons.Length; i++)
            {
                var tab = i;
                if (view.tabButtons[i] != null) view.tabButtons[i].onClick.AddListener(() => ShowTab(tab));
            }
        }

        private void ShowTab(int tab)
        {
            currentTab = Mathf.Clamp(tab, 0, Mathf.Max(0, view.pages.Length - 1));
            for (var i = 0; i < view.pages.Length; i++)
                if (view.pages[i] != null) view.pages[i].SetActive(i == currentTab);

            for (var i = 0; i < view.tabButtons.Length; i++)
            {
                var button = view.tabButtons[i];
                if (button == null || button.image == null) continue;
                var sprite = i == currentTab ? view.tabSelectedSprite : view.tabNormalSprite;
                if (sprite != null) button.image.sprite = sprite;
            }
        }

        // ---------------------------------------------------------------- 보스 처치 (Ctrl + Shift + K)

        /// <summary>살아 있는 보스를 모두 처치한다. PLAY 상태가 아니거나 보스가 없으면 0. 처치한 수를 돌려준다.</summary>
        public int KillAllBosses()
        {
            ResolveReferences();
            if (flow == null || !flow.IsPlaying || bossDirector == null) return 0;

            var killed = bossDirector.KillAllBossesForTesting();
            Debug.Log($"[DeveloperWindow] Ctrl+Shift+K: 보스 {killed}마리 처치");
            return killed;
        }

        // ---------------------------------------------------------------- 보스 시점 이동

        private void WireBossButtons()
        {
            for (var i = 0; i < view.bossButtons.Length; i++)
            {
                var index = i;
                if (view.bossButtons[i] != null) view.bossButtons[i].onClick.AddListener(() => JumpToBoss(index));
            }

            WireTimeOverButtons();
        }

        private bool HasRunAndBosses(int index)
        {
            return clock != null && bossDirector != null && index >= 0 && index < clock.BossCount;
        }

        private bool IsBossEntrancePlaying()
        {
            foreach (var entrance in FindObjectsByType<BossEntrance>(FindObjectsSortMode.None))
                if (entrance != null && entrance.IsPlaying) return true;
            return false;
        }

        private string GetBossJumpBlockReason(int index, bool entrancePlaying)
        {
            return DeveloperWindowRules.GetBossJumpBlockReason(
                HasRunAndBosses(index),
                bossArrival != null && bossArrival.isActiveAndEnabled && bossArrival.IsEncounterActive,
                entrancePlaying,
                bossDirector != null && bossDirector.HasSpawned(index));
        }

        /// <summary>
        /// 창을 닫고 런 시간을 그 보스의 등장 시각으로 바꾼다. 앞선 보스는 건너뛰고, 다음 PLAY 프레임에 RunClock이
        /// 기존 BossTimeReached로 이 보스만 알린다(BossDirector → BossArrivalSequence가 있으면 등장 연출·제한 시간까지 기존 경로).
        /// 육체·HP·스킬은 건드리지 않는다.
        /// </summary>
        public bool JumpToBoss(int index)
        {
            ResolveReferences();
            if (GetBossJumpBlockReason(index, IsBossEntrancePlaying()) != null)
            {
                RefreshBossPage();
                return false;
            }

            var seconds = clock.GetBossTime(index);
            Close();
            clock.JumpTo(seconds);
            return true;
        }

        private void RefreshBossPage()
        {
            if (view.runTimeText != null)
                view.runTimeText.text = clock != null ? $"현재 런 시간  {RunClock.FormatTime(clock.Elapsed)}" : "런 시간을 찾지 못했어요";

            var entrancePlaying = IsBossEntrancePlaying();
            var anySpawned = false;
            for (var i = 0; i < view.bossButtons.Length; i++)
            {
                var exists = HasRunAndBosses(i);
                var spawned = exists && bossDirector.HasSpawned(i);
                anySpawned |= spawned;

                if (view.bossButtons[i] != null)
                    view.bossButtons[i].interactable = GetBossJumpBlockReason(i, entrancePlaying) == null;
                if (i < view.bossTimeTexts.Length && view.bossTimeTexts[i] != null)
                    view.bossTimeTexts[i].text = exists ? RunClock.FormatTime(clock.GetBossTime(i)) : "--:--";
                if (i < view.bossStateTexts.Length && view.bossStateTexts[i] != null)
                    view.bossStateTexts[i].text = !exists ? "-" : spawned ? "등장함" : clock.NextBossIndex > i ? "건너뜀" : "대기";
            }

            RefreshTimeOverButtons();
            if (view.bossReasonText == null) return;
            // 모든 버튼에 해당하는 이유를 먼저 보여 주고, 없으면 이미 등장한 보스 안내나 사용법을 보여 준다.
            var shared = DeveloperWindowRules.GetBossJumpBlockReason(clock != null && bossDirector != null,
                bossArrival != null && bossArrival.isActiveAndEnabled && bossArrival.IsEncounterActive, entrancePlaying, false);
            view.bossReasonText.text = shared
                ?? (anySpawned ? "'등장함' 보스는 이번 런에서 다시 고를 수 없어요. 새 런에서 시험해 주세요."
                    : "누르면 창이 닫히고 그 시각으로 이동해요. 육체·HP·스킬은 그대로예요.");
        }
    }
}
#endif
