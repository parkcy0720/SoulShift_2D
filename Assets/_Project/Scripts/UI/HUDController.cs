using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Player;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using SoulShift.SkillsIntegration;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// PLAY 중 HUD를 표시한다. 플레이어 상태를 읽어 보여주기만 하고 게임 데이터는 바꾸지 않는다.
    /// 선택 데이터가 없는 Scene에서도 기존 필수 HUD는 그대로 동작한다.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private PlayerStateController player;

        [Header("Panel")]
        [SerializeField] private UIPanel hudPanel;
        [Tooltip("스킬 선택·교체 화면이 열린 동안 HUD를 숨긴다(#367). 선택 패널이 화면 대부분을 덮어 HUD 테두리가 걸쳐 보이지 않게 한다.")]
        [SerializeField] private bool hideDuringSelection = true;
        [Tooltip("카메라 선이동부터 필드 확장 완료까지 하단 전투 패널만 페이드한다. 적 경고·도주 중에는 표시한다. 상단 보스 이름·체력바는 유지한다.")]
        [SerializeField] private bool fadeCombatHudDuringBossArrival = true;
        [SerializeField, Min(0f)] private float cinematicHudFadeSeconds = .2f;
        private CanvasGroup cinematicCombatGroup;
        private bool cinematicHudCaptured;
        private sealed class CinematicHudPart
        {
            public CanvasGroup Group;
            public float Alpha;
            public bool Interactable, Raycasts;
        }
        private readonly List<CinematicHudPart> cinematicHudParts = new List<CinematicHudPart>();

        [Header("육체 상태")]
        [SerializeField] private GameObject bodyGroup;
        [SerializeField] private Image portraitImage;
        [SerializeField] private Text bodyNameText;
        [Tooltip("Image Type을 Filled로 두면 fillAmount로 HP 비율을 표시한다.")]
        [SerializeField] private Image hpFillImage;
        [SerializeField] private Text hpText;

        [Tooltip("육체별 초상화. 스킬 선택 화면과 같은 육체 문장을 쓴다(BodyDefinition.Id 기준).")]
        [SerializeField] private BodyCrest[] bodyPortraits = System.Array.Empty<BodyCrest>();

        [Tooltip("목록에 없는 육체에 쓰는 이미지. 비우면 초상화를 숨긴다.")]
        [SerializeField] private Sprite placeholderPortrait;

        [Header("영혼 상태")]
        [SerializeField] private GameObject soulGroup;
        [SerializeField] private Text soulTimeText;

        [Tooltip("선택. 영혼 남은 시간 비율을 막대로 보여 준다(Image Type Filled).")]
        [SerializeField] private Image soulFillImage;

        [Header("진행 시간 (선택)")]
        [Tooltip("비워 두면 시간 영역은 자리 표시(--:--)만 남는다.")]
        [SerializeField] private RunClock runClock;
        [SerializeField] private Text playTimeText;
        [SerializeField] private Text nextBossText;

        [Header("진행 표시 (선택)")]
        [SerializeField] private Image[] bossStateImages = System.Array.Empty<Image>();

        [Tooltip("선택. 연결하면 보스 표시를 대기 → 등장 → 처치로 바꾼다. 비우면 RunClock 시각만으로 표시한다.")]
        [SerializeField] private BossDirector bossDirector;

        [Tooltip("선택. 보스 전투 규칙(BossArrivalSequence)이 있는 Scene에서 연결하면 보스전 중 '다음 보스' 자리에 제한 시간을 보여 준다. 비우면 시작 때 한 번 찾고, 없으면 기존 표시만 쓴다.")]
        [SerializeField] private BossArrivalSequence bossArrival;

        [Tooltip("선택. 보스 체력바 위 카운트다운 판(#368). 제한 시간이 있는 중간 보스전에서만 켜고, 최종 보스·등장 연출·보스 없음에서는 끈다.")]
        [SerializeField] private GameObject bossTimerRoot;
        [SerializeField] private Text bossTimerText;

        [Header("빙의 스택 (선택)")]
        [Tooltip("기사·마법사·암살자·골렘 순서의 현재/최대 칸. 상한에서는 MAX를 표시한다.")]
        [SerializeField] private Text[] possessionStackTexts = System.Array.Empty<Text>();

        [Tooltip("남은 제한 시간이 이 값(초) 이하이면 경고 색으로 바꾼다(임시값, #315).")]
        [SerializeField, Min(0f)] private float limitWarnSeconds = 30f;
        [SerializeField] private Color limitWarnColor = new Color(0.94f, 0.26f, 0.29f, 1f);
        [SerializeField] private CollapseSystem collapse;
        [SerializeField] private Image collapseStateImage;
        [SerializeField] private Sprite[] collapseStateSprites = System.Array.Empty<Sprite>();

        [Tooltip("선택. HP와 분리된 붕괴 게이지(FR-U02). 붕괴 비율을 막대로 보여 준다(Image Type Filled).")]
        [SerializeField] private Image collapseFillImage;

        [Tooltip("붕괴 게이지 색. 순서는 링과 같은 안정·경고·위험(CollapseStateIndex).")]
        [SerializeField] private Color[] collapseFillColors =
        {
            new Color(0.35f, 0.95f, 1f, 1f),
            new Color(1f, 0.72f, 0.22f, 1f),
            new Color(0.95f, 0.25f, 0.25f, 1f),
        };

        [Header("처치 수 (선택)")]
        [Tooltip("비우면 Scene에서 한 번 찾는다. 없으면 처치 수는 '-'로 남는다.")]
        [SerializeField] private RunKillCounter killCounter;
        [SerializeField] private Text killText;

        [Header("영혼 붕괴 HUD 흔들림 (#632, 임시값)")]
        [Tooltip("남은 영혼 시간이 이 비율(%) 이하이면 HUD를 흔든다. 0이면 끈다.")]
        [SerializeField, Range(0f, 100f)] private float soulShakeThresholdPercent = 30f;
        [Tooltip("영혼 시간이 0에 가까울 때의 흔들림 크기(640x360 기준 px). 임계값에서는 1px.")]
        [SerializeField, Min(0f)] private float soulShakeMaxPixels = 4f;

        [Header("재화·스킬 (선택)")]
        [SerializeField] private CoinWallet coinWallet;
        [SerializeField] private Text coinText;
        [SerializeField] private SkillInventory skillInventory;
        [SerializeField] private Image[] skillIconImages = System.Array.Empty<Image>();
        [SerializeField] private Text[] skillLevelTexts = System.Array.Empty<Text>();

        [Tooltip("선택. 비우면 플레이어 아래 AutoSkillSetBinding을 찾아 슬롯 쿨다운을 표시한다.")]
        [SerializeField] private AutoSkillSetBinding autoSkills;
        [Tooltip("쿨다운 중 아이콘을 덮는 색. 발동 직후 전체가 어두워지고, 남은 비율이 줄며 반시계 방향으로 밝아진다.")]
        [SerializeField] private Color skillCooldownColor = new Color(0f, 0f, 0f, 0.6f);

        private PossessionStacks possessionStacks;
        private bool stacksSubscribed;
        [Tooltip("possessionStackTexts와 같은 순서의 육체 id(BodyDefinition.Id).")]
        [SerializeField] private string[] possessionStackBodyIds = { "knight", "mage", "assassin", "golem" };
        [Tooltip("상한(50)에 도달한 칸의 글자 색(시험값).")]
        [SerializeField] private Color possessionStackMaxColor = new Color(1f, 0.84f, 0.32f, 1f);

        private Color[] possessionStackBaseColors;
        [SerializeField] private Text collapseTimeText;
        private bool subscribed;
        private bool hasRunClock;
        private PlayerSkillLossBinding skillLossBinding;
        private SkillLossShatter skillLossEffect;

        // 슬롯별 쿨다운 덮개·남은 초. Prefab을 바꾸지 않도록 런타임으로 만든다.
        private Image[] cooldownFills = System.Array.Empty<Image>();
        private Text[] cooldownTexts = System.Array.Empty<Text>();
        private string[] slotSkillIds = System.Array.Empty<string>();
        private int[] shownCooldownSeconds = System.Array.Empty<int>();
        private static Sprite cooldownSprite;

        // 같은 초를 매 프레임 다시 쓰지 않도록 마지막으로 표시한 값을 기억한다.
        private int shownSoulSeconds = -1;
        private int shownPlaySeconds = -1;
        private int shownBossSeconds = -1;
        private int shownBossIndex = -1;
        private bool arrivalSearched;
        private bool nextBossColorCaptured;
        private Color nextBossBaseColor = Color.white;
        private bool bossTimerColorCaptured;
        private Color bossTimerBaseColor = Color.white;

        // 이번 런에서 등장·처치된 보스 번호. 새 런(RunResetRequested)에서 비운다.
        private readonly HashSet<int> spawnedBosses = new HashSet<int>();
        private readonly HashSet<int> defeatedBosses = new HashSet<int>();

        // HUD 배경 투명도(#558): 설정값을 배경 판 그림에만 적용한다. 글자·아이콘·게이지는 그대로다.
        private void Awake()
        {
            HudBackgroundOpacity.Attach(gameObject);
            SoulCollapseHudShake.Attach(gameObject, player, gameFlow, soulShakeThresholdPercent, soulShakeMaxPixels);
        }

        private void OnEnable()
        {
            if (!HasAllReferences())
            {
                return;
            }

            ResolveOptionalSources();
            EnsureCooldownViews();
            hasRunClock = HasRunClockReferences();

            gameFlow.StateChanged += OnStateChanged;
            gameFlow.PauseReasonsChanged += OnPauseReasonsChanged;
            player.FormChanged += OnFormChanged;
            player.HpChanged += OnHpChanged;
            if (collapse != null) collapse.Changed += OnCollapseChanged;
            if (coinWallet != null) coinWallet.Changed += RefreshCoin;
            if (killCounter != null) killCounter.Changed += OnKillsChanged;
            if (skillInventory != null) skillInventory.Changed += RefreshSkills;
            skillLossBinding = player.GetComponent<PlayerSkillLossBinding>();
            if (skillLossBinding != null) skillLossBinding.SkillLost += PlaySkillLoss;
            gameFlow.RunResetRequested += ClearSkillLoss;
            if (bossDirector != null)
            {
                bossDirector.BossSpawned += OnBossSpawned;
                bossDirector.BossDefeated += OnBossDefeated;
                gameFlow.RunResetRequested += OnRunResetRequested;
            }

            subscribed = true;

            RefreshAll();
        }

        // 플레이어 Awake가 HUD의 OnEnable보다 늦게 실행될 수 있어, 첫 프레임 전에 한 번 더 맞춘다.
        private void Start()
        {
            if (subscribed)
            {
                BindStacks();
                RefreshAll();
            }
        }

        private void OnDisable()
        {
            RestoreCinematicHud();
            UnbindStacks();
            if (!subscribed)
            {
                return;
            }

            subscribed = false;
            gameFlow.StateChanged -= OnStateChanged;
            gameFlow.PauseReasonsChanged -= OnPauseReasonsChanged;
            player.FormChanged -= OnFormChanged;
            player.HpChanged -= OnHpChanged;
            if (collapse != null) collapse.Changed -= OnCollapseChanged;
            if (coinWallet != null) coinWallet.Changed -= RefreshCoin;
            if (killCounter != null) killCounter.Changed -= OnKillsChanged;
            if (skillInventory != null) skillInventory.Changed -= RefreshSkills;
            if (skillLossBinding != null) skillLossBinding.SkillLost -= PlaySkillLoss;
            gameFlow.RunResetRequested -= ClearSkillLoss;
            ClearSkillLoss();
            if (bossDirector != null)
            {
                bossDirector.BossSpawned -= OnBossSpawned;
                bossDirector.BossDefeated -= OnBossDefeated;
                gameFlow.RunResetRequested -= OnRunResetRequested;
            }
        }

        // 영혼 남은 시간과 진행 시간은 이벤트가 없어서 매 프레임 읽는다. 일시정지 중에는 값이 변하지 않아 그대로 유지된다.
        private void Update()
        {
            if (!subscribed)
            {
                return;
            }

            UpdateCinematicHud();

            if (player.Form == PlayerForm.Soul)
            {
                RefreshSoulTime();
            }

            if (hasRunClock)
            {
                RefreshRunTime();
            }

            BindStacks();
            RefreshCooldowns();
        }

        private void UpdateCinematicHud()
        {
            if (!fadeCombatHudDuringBossArrival || gameFlow == null ||
                (gameFlow.State != GameState.Play && gameFlow.State != GameState.Pause))
            {
                RestoreCinematicHud();
                return;
            }
            var arrival = ResolveBossArrival();
            var hide = arrival != null && arrival.IsEntrancePresentation;
            if (!hide && !cinematicHudCaptured) return;
            if (cinematicCombatGroup == null)
            {
                var panel = hudPanel != null ? hudPanel.transform.Find("BottomPanel") : null;
                if (panel == null) return;
                cinematicCombatGroup = panel.GetComponent<CanvasGroup>();
                if (cinematicCombatGroup == null) cinematicCombatGroup = panel.gameObject.AddComponent<CanvasGroup>();
            }
            if (!cinematicHudCaptured)
            {
                CaptureCinematicHudPart(cinematicCombatGroup.transform);
                // 현재 HUD의 상태 막대는 BottomPanel이 아닌 별도 형제 그룹에 있다.
                CaptureCinematicHudPart(bodyGroup != null ? bodyGroup.transform : null);
                CaptureCinematicHudPart(soulGroup != null ? soulGroup.transform : null);
                cinematicHudCaptured = true;
            }
            var restored = true;
            foreach (var part in cinematicHudParts)
            {
                if (part.Group == null) continue;
                part.Group.interactable = false;
                part.Group.blocksRaycasts = false;
                var targetAlpha = hide ? 0f : part.Alpha;
                part.Group.alpha = cinematicHudFadeSeconds > 0f
                    ? Mathf.MoveTowards(part.Group.alpha, targetAlpha, Time.deltaTime / cinematicHudFadeSeconds)
                    : targetAlpha;
                restored &= Mathf.Approximately(part.Group.alpha, part.Alpha);
            }
            if (!hide && restored) RestoreCinematicHud();
        }

        private void CaptureCinematicHudPart(Transform target)
        {
            if (target == null) return;
            var group = target.GetComponent<CanvasGroup>();
            if (group == null) group = target.gameObject.AddComponent<CanvasGroup>();
            if (cinematicHudParts.Exists(p => p.Group == group)) return;
            cinematicHudParts.Add(new CinematicHudPart { Group = group, Alpha = group.alpha,
                Interactable = group.interactable, Raycasts = group.blocksRaycasts });
        }

        private void RestoreCinematicHud()
        {
            if (!cinematicHudCaptured) return;
            foreach (var part in cinematicHudParts)
            {
                if (part.Group == null) continue;
                part.Group.alpha = part.Alpha;
                part.Group.interactable = part.Interactable;
                part.Group.blocksRaycasts = part.Raycasts;
            }
            cinematicHudParts.Clear();
            cinematicHudCaptured = false;
        }

        // Inspector 연결이 빠졌을 때 어떤 항목이 비었는지 알려준다. 임시 초상화는 없어도 된다.
        private bool HasAllReferences()
        {
            var missing = new List<string>();
            Check(gameFlow, nameof(gameFlow), missing);
            Check(player, nameof(player), missing);
            Check(hudPanel, nameof(hudPanel), missing);
            Check(bodyGroup, nameof(bodyGroup), missing);


            Check(hpFillImage, nameof(hpFillImage), missing);
            Check(hpText, nameof(hpText), missing);
            Check(soulGroup, nameof(soulGroup), missing);
            Check(soulTimeText, nameof(soulTimeText), missing);

            if (missing.Count == 0)
            {
                return true;
            }

            Debug.LogError($"[HUDController] Inspector 참조가 없습니다: {string.Join(", ", missing)}", this);
            return false;
        }

        // 진행 시간 연결. 모두 비면 시간 없는 Scene으로 보고, 일부만 비면 경고 후 시간 표시만 끈다.
        // '다음 보스' 글자(nextBossText)는 선택이다. HUD v2는 프로필에 보스 시간을 두지 않는다(2026-11-15 사용자 결정).
        private bool HasRunClockReferences()
        {
            var missing = new List<string>();
            Check(runClock, nameof(runClock), missing);
            Check(playTimeText, nameof(playTimeText), missing);

            if (missing.Count == 0)
            {
                return true;
            }

            if (missing.Count < 2)
            {
                Debug.LogWarning($"[HUDController] 진행 시간 참조가 일부 없어 시간 표시를 끕니다: {string.Join(", ", missing)}", this);
            }

            return false;
        }

        private static void Check(Object reference, string fieldName, List<string> missing)
        {
            if (reference == null)
            {
                missing.Add(fieldName);
            }
        }

        private void OnStateChanged(GameState previous, GameState next)
        {
            RefreshVisibility(next);
            if (skillLossEffect == null) return;
            if (next == GameState.Play || next == GameState.Pause)
                skillLossEffect.SetPaused(next == GameState.Pause);
            else
                ClearSkillLoss();
        }

        private void PlaySkillLoss(int slotIndex, SkillSlot lostSkill)
        {
            if (!isActiveAndEnabled || skillIconImages == null
                || (gameFlow.State != GameState.Play && gameFlow.State != GameState.Pause)
                || slotIndex < 0 || slotIndex >= skillIconImages.Length) return;

            var icon = skillIconImages[slotIndex];
            if (icon == null) return;

            var prefab = Resources.Load<GameObject>("SkillLossShatter");
            if (prefab == null || !prefab.TryGetComponent<SkillLossShatter>(out var effect)) return;

            ClearSkillLoss();
            skillLossEffect = Instantiate(effect, icon.rectTransform, false);
            skillLossEffect.Play(lostSkill.Definition.Icon, icon.preserveAspect);
            skillLossEffect.SetPaused(gameFlow.State == GameState.Pause);
        }

        private void ClearSkillLoss()
        {
            if (skillLossEffect == null) return;
            skillLossEffect.gameObject.SetActive(false);
            Destroy(skillLossEffect.gameObject);
            skillLossEffect = null;
        }
        private void OnFormChanged(PlayerForm form) => RefreshForm();
        private void OnHpChanged(float current, float max) => RefreshHp(current, max);
        private void OnCollapseChanged(float current, float max) => RefreshCollapse(current);
        private void OnKillsChanged(int count) => RefreshKills();

        private void OnBossSpawned(int index, GameObject instance)
        {
            spawnedBosses.Add(index);
            if (hasRunClock) RefreshBossStates();
        }

        private void OnBossDefeated(int index, int rewardCoin, int rewardHp)
        {
            defeatedBosses.Add(index);
            if (hasRunClock) RefreshBossStates();
        }

        private void OnRunResetRequested()
        {
            RestoreCinematicHud();
            spawnedBosses.Clear();
            defeatedBosses.Clear();
            if (hasRunClock) RefreshBossStates();
        }

        private void RefreshAll()
        {
            RefreshVisibility(gameFlow.State);
            RefreshForm();
            RefreshCoin();
            RefreshKills();
            RefreshSkills();
            RefreshPossessionStacks();

            if (hasRunClock)
            {
                shownPlaySeconds = -1;
                shownBossSeconds = -1;
                shownBossIndex = -1;
                RefreshRunTime();
            }
            else
            {
                SetBossTimer(false, 0);
            }
        }

        private void BindStacks()
        {
            if (player == null) return;
            var source = player.GetComponent<PossessionStacks>();
            if (source == possessionStacks && stacksSubscribed) return;
            UnbindStacks();
            possessionStacks = source;
            if (source == null) return;
            source.StackChanged += OnStackChanged;
            source.Reset += RefreshPossessionStacks;
            stacksSubscribed = true;
            RefreshPossessionStacks();
        }

        private void UnbindStacks()
        {
            if (possessionStacks != null && stacksSubscribed)
            {
                possessionStacks.StackChanged -= OnStackChanged;
                possessionStacks.Reset -= RefreshPossessionStacks;
            }
            stacksSubscribed = false;
        }

        private void OnStackChanged(BodyDefinition body, int count) => RefreshPossessionStacks();

        private void RefreshPossessionStacks()
        {
            if (possessionStackTexts == null) return;
            if (possessionStacks == null) BindStacks();
            if (possessionStackBaseColors == null || possessionStackBaseColors.Length != possessionStackTexts.Length)
            {
                possessionStackBaseColors = new Color[possessionStackTexts.Length];
                for (var i = 0; i < possessionStackTexts.Length; i++)
                    possessionStackBaseColors[i] = possessionStackTexts[i] != null ? possessionStackTexts[i].color : Color.white;
            }

            for (var i = 0; i < possessionStackTexts.Length; i++)
            {
                var text = possessionStackTexts[i];
                if (text == null) continue;
                var id = possessionStackBodyIds != null && i < possessionStackBodyIds.Length ? possessionStackBodyIds[i] : null;
                if (possessionStacks == null || string.IsNullOrEmpty(id))
                {
                    text.text = "-";
                    text.color = possessionStackBaseColors[i];
                    continue;
                }

                var count = possessionStacks.GetStacks(id);
                text.text = FormatPossessionStack(count, possessionStacks.MaxStacks);
                text.color = count >= possessionStacks.MaxStacks ? possessionStackMaxColor : possessionStackBaseColors[i];
            }
        }

        /// <summary>스택 칸 글자. 상한 이상이면 "MAX", 아니면 "현재/상한"(AD-Q20 결정: '현재/50', 50에서 MAX).</summary>
        public static string FormatPossessionStack(int count, int max)
        {
            if (max <= 0) return "-";
            return count >= max ? "MAX" : $"{Mathf.Max(0, count)}/{max}";
        }

        public static string FormatHudTime(int seconds)
        {
            seconds = Mathf.Max(0, seconds);
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }

        /// <summary>보스 체력바 위 카운트다운. 제한 시간이 있는 보스전에서만 보인다.</summary>
        private void SetBossTimer(bool visible, int seconds)
        {
            if (bossTimerRoot != null && bossTimerRoot.activeSelf != visible) bossTimerRoot.SetActive(visible);
            if (!visible || bossTimerText == null) return;
            if (!bossTimerColorCaptured) { bossTimerBaseColor = bossTimerText.color; bossTimerColorCaptured = true; }
            bossTimerText.text = RunClock.FormatTime(seconds);
            bossTimerText.color = IsLimitWarning(seconds, limitWarnSeconds) ? limitWarnColor : bossTimerBaseColor;
        }

        // PAUSE 메뉴에서도 HUD는 뒤에 남겨 둔다. START·SHOP·결과 화면과 스킬 선택·교체 화면(#367)에서는 숨긴다.
        private void RefreshVisibility(GameState state)
        {
            var inRun = state == GameState.Play || state == GameState.Pause;
            var selecting = SkillSelectionRules.HidesHud(state, gameFlow.IsPausedFor(PauseReason.Selection), hideDuringSelection);
            hudPanel.SetVisible(inRun && !selecting);
        }

        // PAUSE가 유지된 채 사유만 바뀌면(선택 화면 열기·닫기) StateChanged가 오지 않는다.
        private void OnPauseReasonsChanged() => RefreshVisibility(gameFlow.State);

        // 육체·영혼 중 한쪽 그룹만 켠다. 전환할 때마다 현재 값으로 다시 채워 이전 값이 남지 않게 한다.
        private void RefreshForm()
        {
            bool isBody = player.Form == PlayerForm.Body && player.CurrentBody != null;
            bodyGroup.SetActive(isBody);
            soulGroup.SetActive(!isBody);

            if (isBody)
            {
                if (bodyNameText != null) bodyNameText.text = player.CurrentBody.DisplayName;
                var portrait = PortraitFor(player.CurrentBody.Id);
                if (portraitImage != null) { portraitImage.sprite = portrait; portraitImage.enabled = portrait != null; }
                RefreshHp(player.CurrentHp, player.MaxHp);
                RefreshCollapse(collapse != null ? collapse.Value : 100f);
            }
            else
            {
                if (collapseStateImage != null) collapseStateImage.enabled = false;
                shownSoulSeconds = -1;
                RefreshSoulTime();
            }
        }

        private void RefreshHp(float current, float max)
        {
            hpFillImage.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            // 소수점 피해가 남아 있어도 HP 1 미만이 0으로 보이지 않도록 올림한다.
            hpText.text = $"{Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }

        private void RefreshSoulTime()
        {
            // 막대는 초 단위가 아니라 매 프레임 부드럽게 줄어들게 글자보다 먼저 갱신한다.
            if (soulFillImage != null)
            {
                soulFillImage.fillAmount = player.SoulTimeLimit > 0f
                    ? Mathf.Clamp01(player.SoulTimeRemaining / player.SoulTimeLimit)
                    : 0f;
            }

            int seconds = Mathf.CeilToInt(player.SoulTimeRemaining);
            if (seconds == shownSoulSeconds)
            {
                return;
            }

            shownSoulSeconds = seconds;
            soulTimeText.text = $"{seconds / 60}:{seconds % 60:00}";
        }

        // 진행 시간은 내림(0:00부터 증가), 다음 보스는 올림(도달 순간 0:00)으로 표시한다.
        private void RefreshRunTime()
        {
            int playSeconds = Mathf.FloorToInt(runClock.Elapsed);
            if (playSeconds != shownPlaySeconds)
            {
                shownPlaySeconds = playSeconds;
                playTimeText.text = FormatHudTime(playSeconds);
            }

            // 보스전 중에는 '다음 보스' 대신 제한 시간을 보여 준다. 제한 없는 보스(최종)·등장 연출 중에는 비운다.
            // 최종 보스 시각이 지나 다음 보스가 없을 때도 표시를 비운다.
            var arrival = ResolveBossArrival();
            bool encounter = arrival != null && arrival.IsEncounterActive;
            bool limited = encounter && arrival.HasTimeLimit;
            int limitSeconds = limited ? Mathf.CeilToInt(arrival.RemainingSeconds) : 0;
            int nextSeconds = runClock.HasNextBoss ? Mathf.CeilToInt(runClock.TimeUntilNextBoss) : -2;
            // 표시가 바뀌었는지 보는 키: 모드(다음 보스·제한 시간·비움)와 초를 한 값으로 묶는다.
            int bossKey = encounter ? (limited ? 1000000 + limitSeconds : 2000000) : nextSeconds;
            if (bossKey != shownBossSeconds)
            {
                shownBossSeconds = bossKey;
                if (nextBossText != null)
                {
                    nextBossText.text = BossSlotText(encounter, limited, limitSeconds, runClock.HasNextBoss, nextSeconds);
                    if (!nextBossColorCaptured) { nextBossBaseColor = nextBossText.color; nextBossColorCaptured = true; }
                    nextBossText.color = limited && IsLimitWarning(limitSeconds, limitWarnSeconds) ? limitWarnColor : nextBossBaseColor;
                }
                SetBossTimer(limited, limitSeconds);
            }

            if (runClock.NextBossIndex != shownBossIndex)
            {
                shownBossIndex = runClock.NextBossIndex;
                RefreshBossStates();
            }
        }

        /// <summary>'다음 보스' 자리에 쓸 문구. 보스전 중이면 제한 시간(없으면 빈 칸), 아니면 다음 보스 시간.</summary>
        public static string BossSlotText(bool encounterActive, bool hasTimeLimit, int limitSeconds, bool hasNextBoss, int nextBossSeconds)
        {
            if (encounterActive) return hasTimeLimit ? $"제한 시간 {RunClock.FormatTime(limitSeconds)}" : string.Empty;
            return hasNextBoss ? $"다음 보스 {RunClock.FormatTime(nextBossSeconds)}" : string.Empty;
        }

        /// <summary>남은 제한 시간이 경고 기준 이하인지(임시 정책).</summary>
        public static bool IsLimitWarning(int limitSeconds, float warnSeconds) => limitSeconds <= warnSeconds;

        private BossArrivalSequence ResolveBossArrival()
        {
            if (bossArrival == null && !arrivalSearched)
            {
                arrivalSearched = true;
                bossArrival = FindFirstObjectByType<BossArrivalSequence>();
            }

            return bossArrival;
        }

        private void ResolveOptionalSources()
        {
            if (player == null) return;
            BindStacks();
            if (collapse == null) collapse = player.GetComponent<CollapseSystem>();
            if (coinWallet == null) coinWallet = player.GetComponent<CoinWallet>();
            if (skillInventory == null) skillInventory = player.GetComponent<SkillInventory>();
            if (autoSkills == null) autoSkills = player.GetComponentInChildren<AutoSkillSetBinding>(true);
            if (killCounter == null) killCounter = FindFirstObjectByType<RunKillCounter>();
        }

        // 육체 id에 맞는 초상화. 목록에 없으면 임시 이미지(비어 있으면 숨김)를 쓴다.
        private Sprite PortraitFor(string bodyId)
        {
            if (bodyPortraits != null)
            {
                foreach (var entry in bodyPortraits)
                {
                    if (entry.sprite != null && string.Equals(entry.bodyId, bodyId, System.StringComparison.Ordinal))
                    {
                        return entry.sprite;
                    }
                }
            }

            return placeholderPortrait;
        }

        /// <summary>100~51 안정, 50~11 경고, 10~1 위험, 0은 숨김.</summary>
        public static int CollapseStateIndex(float value)
        {
            if (value > 50f) return 0;
            if (value > 10f) return 1;
            return value > 0f ? 2 : -1;
        }

        private void RefreshCollapse(float value)
        {
            if (collapseTimeText != null) collapseTimeText.text = collapse != null
                ? "붕괴 시간 " + FormatHudTime(Mathf.CeilToInt(collapse.RemainingSeconds)) : "붕괴 시간 --:--";
            var state = CollapseStateIndex(value);
            if (collapseFillImage != null)
            {
                collapseFillImage.fillAmount = collapse != null ? collapse.Normalized : 1f;
                if (state >= 0 && collapseFillColors != null && state < collapseFillColors.Length)
                {
                    collapseFillImage.color = collapseFillColors[state];
                }
            }

            if (collapseStateImage == null) return;
            var hasSprite = state >= 0 && collapseStateSprites != null
                            && state < collapseStateSprites.Length && collapseStateSprites[state] != null;
            collapseStateImage.enabled = player.Form == PlayerForm.Body && hasSprite;
            if (hasSprite) collapseStateImage.sprite = collapseStateSprites[state];
        }

        // 집계기가 없는 Scene에서는 '-'로 둔다. 새 런에서는 집계기가 0으로 돌아가며 알려 준다.
        private void RefreshKills()
        {
            if (killText != null) killText.text = killCounter != null ? killCounter.Count.ToString() : "-";
        }

        private void RefreshCoin()
        {
            if (coinText != null) coinText.text = coinWallet != null ? coinWallet.Balance.ToString() : "-";
        }

        private void RefreshSkills()
        {
            if (skillIconImages == null) return;
            for (var index = 0; index < skillIconImages.Length; index++)
            {
                var icon = skillIconImages[index];
                var level = skillLevelTexts != null && index < skillLevelTexts.Length
                    ? skillLevelTexts[index]
                    : null;
                SkillSlot slot = default;
                var occupied = skillInventory != null
                               && skillInventory.TryGetSlot(index, out slot)
                               && !slot.IsEmpty && slot.Definition.Icon != null;

                if (icon != null)
                {
                    icon.enabled = occupied;
                    icon.sprite = occupied ? slot.Definition.Icon : null;
                }

                if (level != null)
                {
                    level.gameObject.SetActive(occupied);
                    level.text = occupied ? slot.Level.ToString() : string.Empty;
                }

                if (index < slotSkillIds.Length) slotSkillIds[index] = occupied ? slot.Definition.Id : null;
            }

            RefreshCooldowns();
        }

        private void EnsureCooldownViews()
        {
            var count = skillIconImages != null ? skillIconImages.Length : 0;
            if (cooldownFills.Length == count) return;
            cooldownFills = new Image[count];
            cooldownTexts = new Text[count];
            slotSkillIds = new string[count];
            shownCooldownSeconds = new int[count];
            if (cooldownSprite == null)
            {
                var texture = Texture2D.whiteTexture;
                cooldownSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), texture.width);
            }

            for (var index = 0; index < count; index++)
            {
                shownCooldownSeconds[index] = -1;
                var icon = skillIconImages[index];
                if (icon == null) continue;

                var fillObject = new GameObject("Cooldown", typeof(RectTransform), typeof(Image));
                var fillRect = (RectTransform)fillObject.transform;
                // 아이콘 자식은 스킬 상실 연출 자리이므로, 같은 칸에서 아이콘 바로 위 형제로 둔다(레벨 글자는 그 위).
                var iconRect = icon.rectTransform;
                fillRect.SetParent(iconRect.parent, false);
                fillRect.SetSiblingIndex(iconRect.GetSiblingIndex() + 1);
                fillRect.anchorMin = iconRect.anchorMin;
                fillRect.anchorMax = iconRect.anchorMax;
                fillRect.pivot = iconRect.pivot;
                fillRect.anchoredPosition = iconRect.anchoredPosition;
                fillRect.sizeDelta = iconRect.sizeDelta;
                var fill = fillObject.GetComponent<Image>();
                fill.sprite = cooldownSprite;
                fill.color = skillCooldownColor;
                fill.raycastTarget = false;
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Radial360;
                fill.fillOrigin = (int)Image.Origin360.Top;
                // 어두운 부분이 위에서 시계 방향으로 덮여 있다가 줄어들어, 밝은 부분은 반시계 방향으로 넓어진다.
                fill.fillClockwise = true;
                fill.enabled = false;
                cooldownFills[index] = fill;

                var level = skillLevelTexts != null && index < skillLevelTexts.Length ? skillLevelTexts[index] : null;
                if (level == null || level.font == null) continue;
                var textObject = new GameObject("CooldownSeconds", typeof(RectTransform), typeof(Text));
                var textRect = (RectTransform)textObject.transform;
                textRect.SetParent(fillRect, false);
                StretchToParent(textRect);
                var text = textObject.GetComponent<Text>();
                text.font = level.font;
                text.fontSize = level.fontSize;
                text.alignment = TextAnchor.MiddleCenter;
                text.color = Color.white;
                text.raycastTarget = false;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.text = string.Empty;
                cooldownTexts[index] = text;
            }
        }

        private static void StretchToParent(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        // 남은 쿨다운 비율만큼 아이콘을 덮고, 남은 시간은 올림한 초로 보여 준다. 일시정지 중에는 값이 멈춘다.
        private void RefreshCooldowns()
        {
            for (var index = 0; index < cooldownFills.Length; index++)
            {
                var fill = cooldownFills[index];
                if (fill == null) continue;
                var id = slotSkillIds[index];
                var ratio = 0f;
                var seconds = 0;
                if (id != null && autoSkills != null
                    && autoSkills.TryGetCooldown(id, out var remaining, out var interval) && remaining > 0f)
                {
                    ratio = Mathf.Clamp01(remaining / interval);
                    seconds = Mathf.CeilToInt(remaining);
                }

                fill.enabled = ratio > 0f;
                fill.fillAmount = ratio;
                var text = cooldownTexts[index];
                if (text == null || seconds == shownCooldownSeconds[index]) continue;
                shownCooldownSeconds[index] = seconds;
                text.text = seconds > 0 ? seconds.ToString() : string.Empty;
            }
        }

        // 대기(어두움, 다음 보스는 하늘색) → 등장(빨강) → 처치(금색). 보스 연결이 없으면 시각이 지나면 금색이다.
        private Color BossMarkerColor(int index)
        {
            var gold = new Color(1f, 0.72f, 0.22f, 1f);
            if (bossDirector == null && index < runClock.NextBossIndex) return gold;
            if (defeatedBosses.Contains(index)) return gold;
            if (spawnedBosses.Contains(index)) return new Color(0.95f, 0.25f, 0.25f, 1f);
            return index == runClock.NextBossIndex && runClock.HasNextBoss
                ? new Color(0.35f, 0.95f, 1f, 1f)
                : new Color(0.2f, 0.25f, 0.32f, 0.75f);
        }

        private void RefreshBossStates()
        {
            if (bossStateImages == null) return;
            for (var index = 0; index < bossStateImages.Length; index++)
            {
                var marker = bossStateImages[index];
                if (marker == null) continue;
                marker.color = BossMarkerColor(index);
            }
        }
    }
}
