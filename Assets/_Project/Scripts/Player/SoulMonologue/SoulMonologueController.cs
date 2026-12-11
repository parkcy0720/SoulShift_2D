using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.HunterCemetery;
using SoulShift.HunterMapChange;
using SoulShift.HunterRuins;
using SoulShift.InspectorMap;
using SoulShift.MapEffects;
using SoulShift.Player.Monologue;
using SoulShift.Skills;
using SoulShift.WardenLava;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>기존 시스템은 읽기/구독만 한다. HP·붕괴·스킬·맵의 규칙과 수명은 원래 소유자에게 있다.</summary>
    [DisallowMultipleComponent, DefaultExecutionOrder(11000)]
    public sealed class SoulMonologueController : MonoBehaviour
    {
        [SerializeField] private SoulMonologueView view;
        [Header("조건·반복 정책 (간격과 대기 만료는 임시값)")]
        [Tooltip("육체 HP가 이 비율 이하이면 경고한다.")]
        [SerializeField, Range(0f, 1f)] private float lowBodyThreshold = .3f;
        [Tooltip("육체 붕괴 값이 이 비율 이하이면 경고한다(2026-11-29 50%로 변경).")]
        [SerializeField, Range(0f, 1f)] private float lowCollapseThreshold = .5f;
        [Tooltip("영혼 남은 시간이 이 비율 이하로 줄면 경고한다(2026-11-29 신규, 50%).")]
        [SerializeField, Range(0f, 1f)] private float lowSoulThreshold = .5f;
        [SerializeField, Min(0f)] private float repeatInterval = 12f;
        [Tooltip("스킬 상실·보스전 맞는 몸 빙의·감찰관 발판 대사의 상황별 쿨다운(AD-Q61, 30초). 표시 중에 온 이 대사들은 버리지 않고 situationMaxWait 동안 기다린다.")]
        [SerializeField, Min(0f)] private float situationCooldown = 30f;
        [Tooltip("상황 대사가 다른 대사 뒤에서 기다리는 최대 초(임시값). 넘기면 못 보여준 채 사라지고 쿨다운은 되돌린다. 표시 시간(3초)보다 길어야 한 줄 뒤에 나올 수 있다.")]
        [SerializeField, Min(1f)] private float situationMaxWait = 6f;
        [SerializeField, Min(3f)] private float maximumQueuedSeconds = 12f;
        [SerializeField, Min(1)] private int shopCoinThreshold = 100;
        [Header("상황 판정 대사 (포위·원거리 위협·근접 접근, 모든 값 임시값)")]
        [SerializeField] private SoulMonologueSituationSettings situation = new SoulMonologueSituationSettings();
        [Header("같은 씬에서 자동 연결; 필요하면 Inspector에서 지정")]
        [SerializeField] private PlayerStateController player;
        [SerializeField] private GameFlow flow;
        private CollapseSystem collapse;
        private PossessionSystem possession;
        private PossessionStacks stacks;
        private CoinWallet wallet;
        private SkillInventory inventory;
        private BossArrivalSequence arrival;
        private BossMapThemeController theme;
        private HunterMapChangeController hunter;
        private WardenLavaMap lava;
        private InspectorObservationMap plates;
        private HunterCemeteryMap cemetery;
        private HunterRuinsMap ruins;
        private BossDirector bossDirector;     // #790: 중간 보스 처치 대사
        private BossChestSpawner chestSpawner; // #790: 상자 개봉 대사(상자는 처치 뒤 생기므로 생성 신호로 따라간다)
        private readonly List<BossChest> watchedChests = new List<BossChest>();
        private SoulShift.SkillsIntegration.PlayerSkillLossBinding skillLoss;
        private HunterManaRuinsEffect observedMana;
        private readonly SoulMonologueQueue queue = new SoulMonologueQueue();
        private SoulMonologueSituationScanner situationScanner;
        private readonly Dictionary<string, int> skillLevels = new Dictionary<string, int>();
        private bool bound, startedRun;
        private bool firstPossessionSeen, firstPossessionPending;
        private bool collapseWarningPending; // HP 경고에 밀린 붕괴 경고를 HP 경고가 끝난 뒤 한 번 내보낸다.
        private int possessionSettleFrames;
        private bool repossessionPending; // 첫 빙의 이후 영혼에서 다시 빙의했을 때, 스킬 선택이 끝난 뒤 한 번 말한다(#790).
        private int repossessionSettleFrames;
        // 상황 대사(포위·골렘 변형·원거리 위협·근접 접근)는 한 번에 하나만 낸다. 마지막 상황 대사가 표시된 시각(queue.Now 기준)을 기록한다.
        // 새 런에서만 초기화한다: 영혼 전환·빙의 직후에 상황 대사가 바로 다시 튀어나오지 않게 하려고 일부러 폼 전환·빙의에서는 지우지 않는다.
        private float lastSituationShownAt = float.NegativeInfinity;
        private bool repossessionShown; // "런당 1회"는 요청이 아니라 실제로 화면에 표시됐을 때 기록한다(#800 3차 리뷰). 대기 중 취소되면 다음 빙의에서 다시 말한다.
        private bool bossDefeatedPending; // 중간 보스 처치 대사는 처치 대사 화면·사망 연출·입력 잠금이 끝난 뒤에 말한다(#800 리뷰 P1).
        private int bossDefeatedSettleFrames;
        private BodyDefinition immuneHintBody; // 스킬 선택이 끝난 뒤 면역 힌트를 말할 육체.
        private int immuneSettleFrames;
        private const int SelectionSettleFrames = 3;
        private MapEffectMap currentMap;
        private int plateTriggers;
        private float manaDamage;
        public SoulMonologueQueue Queue => queue;
        private static bool MonologueOn => SoulMonologueSettings.Enabled;
        private bool AcceptsEvents => flow != null && (flow.State == GameState.Play || flow.State == GameState.Pause);
        public void Configure(SoulMonologueView target) => view = target;
        private void OnEnable() { SoulMonologueSignals.CueRaised += OnSignal; queue.Shown += OnLineShown; }
        public void BindToScene() => Bind();
        private void Start() => Bind();
        private T Local<T>() where T : Component
        {
            foreach (var item in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (item.gameObject.scene == gameObject.scene) return item;
            return null;
        }
        private void Bind()
        {
            if (bound) return;
            if (view == null) view = GetComponent<SoulMonologueView>();
            if (player == null) player = Local<PlayerStateController>();
            if (flow == null) flow = Local<GameFlow>();
            if (view == null || player == null || flow == null) return;
            collapse = player.GetComponent<CollapseSystem>();
            possession = player.GetComponent<PossessionSystem>();
            stacks = player.GetComponent<PossessionStacks>();
            wallet = Local<CoinWallet>(); inventory = Local<SkillInventory>();
            arrival = Local<BossArrivalSequence>(); theme = Local<BossMapThemeController>();
            hunter = Local<HunterMapChangeController>(); BindLava();
            plates = Local<InspectorObservationMap>(); cemetery = Local<HunterCemeteryMap>(); ruins = Local<HunterRuinsMap>();
            bossDirector = Local<BossDirector>(); chestSpawner = Local<BossChestSpawner>();
            flow.RunResetRequested += ResetRun;
            flow.StateChanged += OnStateChanged;
            player.FormChanged += OnFormChanged;
            if (possession != null) possession.Possessed += OnPossessed;
            if (stacks != null) stacks.TierPresented += OnStackTier;
            if (wallet != null) wallet.Changed += OnCoins;
            if (inventory != null) inventory.Changed += OnSkills;
            skillLoss = player.GetComponent<SoulShift.SkillsIntegration.PlayerSkillLossBinding>();
            if (skillLoss != null) skillLoss.SkillLost += OnSkillLost;
            if (arrival != null) arrival.WarningRequested += OnBossWarning;
            if (bossDirector != null) bossDirector.BossKilled += OnBossKilled;
            if (chestSpawner != null) chestSpawner.ChestCreated += OnChestCreated;
            bound = true;
            view.Managed = true;
            view.SetFollowTarget(player.transform);
            ResetRun();
            CaptureSkillLevels();
        }
        private void OnDisable()
        {
            SoulMonologueSignals.CueRaised -= OnSignal;
            queue.Shown -= OnLineShown;
            if (bound)
            {
                if (flow != null) { flow.RunResetRequested -= ResetRun; flow.StateChanged -= OnStateChanged; }
                if (player != null) player.FormChanged -= OnFormChanged;
                if (possession != null) possession.Possessed -= OnPossessed;
                if (stacks != null) stacks.TierPresented -= OnStackTier;
                if (wallet != null) wallet.Changed -= OnCoins;
                if (inventory != null) inventory.Changed -= OnSkills;
                if (skillLoss != null) skillLoss.SkillLost -= OnSkillLost;
                skillLoss = null;
                if (lava != null) lava.PlayerDamagedByLava -= OnLavaDamage;
                lava = null; // 구독을 풀었으니 참조도 비운다. 같은 맵으로 다시 켜질 때 BindLava가 재연결한다(#669 리뷰)
                if (arrival != null) arrival.WarningRequested -= OnBossWarning;
                if (bossDirector != null) bossDirector.BossKilled -= OnBossKilled;
                if (chestSpawner != null) chestSpawner.ChestCreated -= OnChestCreated;
                foreach (var chest in watchedChests) if (chest != null) chest.Opened -= OnChestOpened;
                watchedChests.Clear();
            }
            bound = false;
            queue.Reset();
            if (view != null) { view.Hide(); view.Managed = false; }
        }
        public void ResetRun()
        {
            queue.Reset(); startedRun = false; currentMap = MapEffectMap.None;
            firstPossessionSeen = firstPossessionPending = false; possessionSettleFrames = 0; collapseWarningPending = false;
            repossessionPending = false; repossessionSettleFrames = 0; repossessionShown = false;
            lastSituationShownAt = float.NegativeInfinity;
            bossDefeatedPending = false; bossDefeatedSettleFrames = 0;
            situationScanner?.Reset();
            immuneHintBody = null; immuneSettleFrames = 0;
            skillLevels.Clear(); plateTriggers = plates != null ? plates.TriggerCount : 0;
            observedMana = ruins != null ? ruins.Effect : null;
            manaDamage = observedMana != null ? observedMana.DamageDealt : 0f;
            if (view != null) view.Hide();
        }
        private void OnStateChanged(GameState before, GameState after)
        {
            if (after != GameState.Play && after != GameState.Pause) ResetRun();
            if (after != GameState.Play && view != null) view.Hide();
            situationScanner?.Reset(); // 일시정지에서 돌아오면 유지 시간·이전 거리 기록을 새로 센다.
            if (after == GameState.Pause && firstPossessionPending) possessionSettleFrames = SelectionSettleFrames;
            if (after == GameState.Pause && immuneHintBody != null) immuneSettleFrames = SelectionSettleFrames;
            if (after == GameState.Pause && repossessionPending) repossessionSettleFrames = SelectionSettleFrames;
            if (after == GameState.Pause && bossDefeatedPending) bossDefeatedSettleFrames = SelectionSettleFrames;
        }
        private void Say(SoulMonologueCue cue, string key = null, bool once = false, string text = null, float? gap = null)
        {
            if (!AcceptsEvents || view == null || !MonologueOn) return;
            // AD-Q61: 같은 상황은 30초 쿨다운을 둔다. 표시 중에 온 상황 대사는 버리지 않고 짧게 기다렸다가 나온다(묻힘 방지).
            // 기다리다 사라지면 쿨다운은 되돌려, 다음 기회에 다시 말한다.
            var usesPolicy = SoulMonologueCatalog.UsesSituationPolicy(cue);
            queue.Request(key ?? cue.ToString(), text ?? view.TextFor(cue), SoulMonologueCatalog.Priority(cue),
                gap ?? (usesPolicy ? situationCooldown : repeatInterval), once, usesPolicy ? situationMaxWait : 0f,
                SoulMonologueCatalog.IsBossMapLine(cue));
        }
        private void OnSkillLost(int slotIndex, SkillSlot lost) => Say(SoulMonologueCue.SkillLost);
        // 보스전 맵의 효과를 받지 않는 몸에 빙의했을 때(MapImmunity가 면역 표의 단일 지점). 처음 빙의 대사와는 별개로 판정한다.
        private void OnPossessed(BodyDefinition body, PossessionKind kind)
        {
            CancelImmuneHints(); // 대기 중이던 이전 육체의 면역 힌트는 새 육체에 맞지 않을 수 있다(#785 리뷰).
            CancelSituationLines(); // 이전 몸에서 판정한 상황 대사도 새 몸에는 맞지 않을 수 있다(#800 3차 리뷰).
            immuneHintBody = body; immuneSettleFrames = SelectionSettleFrames; // 스킬 선택 뒤에 말한다(2026-12-10).
            if (AcceptsEvents && firstPossessionSeen && !repossessionShown && kind == PossessionKind.FromSoul)
            {
                repossessionPending = true; repossessionSettleFrames = SelectionSettleFrames;
            }
            if (!AcceptsEvents || firstPossessionSeen) return;
            firstPossessionSeen = firstPossessionPending = true;
            possessionSettleFrames = SelectionSettleFrames;
        }
        // 면역 힌트는 "지금 이 육체·이 맵"에서만 맞다. 대기열에서 기다리는 동안 육체나 맵이 바뀌면 틀린 안내가 되므로 취소한다.
        private void CancelImmuneHints()
        {
            queue.Cancel(SoulMonologueCue.BossBodyLava.ToString()); queue.Cancel(SoulMonologueCue.BossBodyPlatform.ToString());
            queue.Cancel(SoulMonologueCue.BossBodyFear.ToString()); queue.Cancel(SoulMonologueCue.BossBodyRuins.ToString());
        }
        // 상황 판정 대사(포위·골렘 변형·원거리 위협·근접 접근)는 "지금 이 몸·이 상황"에서만 맞다. 폼 전환·빙의 때 대기 중인 것을 모두 취소하고 판정기를 비운다.
        // 골렘 변형(SurroundedLowHp)은 포위 키를 공유하지만, 변형 키로 요청된 항목이 따로 있어도 지우도록 둘 다 취소한다.
        private void CancelSituationLines()
        {
            queue.Cancel(SoulMonologueCue.Surrounded.ToString()); queue.Cancel(SoulMonologueCue.SurroundedLowHp.ToString());
            queue.Cancel(SoulMonologueCue.RangedThreat.ToString()); queue.Cancel(SoulMonologueCue.MeleeApproach.ToString());
            situationScanner?.Reset();
        }
        private void SayImmuneBody(BodyDefinition body)
        {
            if (body == null || currentMap == MapEffectMap.None) return;
            if (!MapImmunity.IsImmune(currentMap, MapImmunity.BodyFromId(body.Id, false))) return;
            switch (currentMap)
            {
                case MapEffectMap.Lava: Say(SoulMonologueCue.BossBodyLava); break;
                case MapEffectMap.Platform: Say(SoulMonologueCue.BossBodyPlatform); break;
                case MapEffectMap.FearGraveyard: Say(SoulMonologueCue.BossBodyFear); break;
                case MapEffectMap.ManaRuins: Say(SoulMonologueCue.BossBodyRuins); break;
            }
        }
        private void OnFormChanged(PlayerForm form)
        {
            queue.Cancel(SoulMonologueCue.LowHp.ToString()); queue.Cancel(SoulMonologueCue.LowCollapse.ToString());
            queue.Cancel(SoulMonologueCue.FearSlow.ToString());
            CancelImmuneHints();
            CancelSituationLines(); // 영혼·몸 어느 쪽으로 바뀌어도 지난 상황의 대사는 버린다(판정기 Reset 포함).
            queue.Rising("hp", false); queue.Rising("collapse", false); queue.Rising("fear", false);
            queue.Rising("soul", false); queue.Cancel(SoulMonologueCue.SoulLow.ToString());
            collapseWarningPending = false;
            if (form == PlayerForm.Body)
            {
                queue.Cancel(SoulMonologueCue.SoulEnter.ToString()); queue.Cancel(SoulMonologueCue.SoulFinal.ToString());
            }
            else
            {
                firstPossessionPending = false;
                repossessionPending = false;
                bossDefeatedPending = false; // 영혼이 되면 처치 대사를 말할 상황이 아니다.
                immuneHintBody = null;
                queue.Cancel(SoulMonologueCue.FirstPossession.ToString());
                queue.Cancel(SoulMonologueCue.BossDefeated.ToString()); // 처치 대사가 다른 대사 뒤에서 기다리던 중 몸이 무너지면 영혼 진입 대사 뒤에 "해냈어…!"가 나오지 않게 한다(#800 4차 리뷰).
                queue.Cancel(SoulMonologueCue.Repossession.ToString()); // 대기열에 들어가 있던 "또 하나의 몸을 얻었어"가 영혼 진입 대사 뒤에 나오지 않게 한다(#800 리뷰 P2).
                var cue = player.DrainSpeedMultiplier > 1f ? SoulMonologueCue.SoulFinal : SoulMonologueCue.SoulEnter;
                // #620 병합 전에는 실제 제한(60초)을 안내한다. 30초 적용 후에는 승인 문구 그대로다.
                var text = view.TextFor(cue);
                if (cue == SoulMonologueCue.SoulEnter) text = text.Replace("30초", Mathf.CeilToInt(player.SoulTimeLimit) + "초");
                Say(cue, text: text);
            }
        }
        // 스택 임계(10·20·30) 이펙트·효과음과 같은 이벤트(TierPresented)로 말한다. 빙의 연출·정지가 끝난 뒤 이펙트와 같은 시점에 나온다.
        private void OnStackTier(BodyDefinition body, int tier)
        {
            if (body != null && tier > 0)
                Say(SoulMonologueCue.StackMilestone, "stack:" + body.Id + ":" + tier, true);
        }
        private void OnCoins()
        {
            if (wallet != null && wallet.Balance >= shopCoinThreshold) Say(SoulMonologueCue.Shop, once: true);
        }
        private void CaptureSkillLevels()
        {
            if (inventory == null) return;
            skillLevels.Clear();
            foreach (var slot in inventory.Slots) if (!slot.IsEmpty) skillLevels[slot.Definition.Id] = slot.Level;
        }
        private void OnSkills()
        {
            if (inventory == null) return;
            foreach (var slot in inventory.Slots)
            {
                if (slot.IsEmpty) continue;
                skillLevels.TryGetValue(slot.Definition.Id, out var previous);
                if (slot.Level >= SkillDefinition.MaxLevel && previous < SkillDefinition.MaxLevel)
                    Say(SoulMonologueCue.SkillMax, "skill:" + slot.Definition.Id, true);
                else if (previous > 0 && slot.Level > previous) Say(SoulMonologueCue.SkillLevelUp); // #790: 최고 레벨 전의 레벨업
            }
            CaptureSkillLevels();
        }
        // 용암 맵은 보스 등장·맵 전환으로 켜지고 꺼지므로 한 번만 찾지 않고, 지금 켜진 맵(WardenLavaMap.Active)을 따라간다.
        // 처음 찾은 맵 하나에만 연결하면 실제 피해를 주는 맵과 달라 피해 때 대사 신호가 오지 않는다(SoulSfxBindings·PlayerLavaDamageTint와 같은 기준).
        private void BindLava()
        {
            var active = WardenLavaMap.Active;
            if (active == lava) return;
            if (lava != null) lava.PlayerDamagedByLava -= OnLavaDamage;
            lava = active;
            if (lava != null) lava.PlayerDamagedByLava += OnLavaDamage;
        }
        private void OnLavaDamage(PlayerStateController target)
        {
            if (target == player && player.Form == PlayerForm.Body) Say(SoulMonologueCue.LavaHurt);
        }
        private void OnBossWarning(string text) => Say(SoulMonologueCue.BossWarning, text: text);
        // #790: 최종 보스는 처치 뒤 컷씬이 이어지므로 중간 보스만 말한다.
        // BossKilled는 BossDefeat 정지 전에 불려 즉시 Say하면 사망 연출 중에 뜬다. 대기 플래그만 세우고 PresentBossDefeated가 처치 대사 뒤에 말한다.
        private void OnBossKilled(int spawnIndex, Vector2 position, bool isFinal)
        {
            if (isFinal || !AcceptsEvents || player.Form != PlayerForm.Body) return; // 영혼 상태에서는 처치 대사를 내지 않는다(#800 3차 리뷰, 결정 B).
            bossDefeatedPending = true; bossDefeatedSettleFrames = SelectionSettleFrames;
        }
        // 처치 대사 화면(arrival)·보스 사망 연출·입력 잠금(슬로우 포함) 중에는 계속 기다린다. 풀린 뒤 몇 프레임 안정화하고 말한다.
        private bool IsBossPresentationBusy => (arrival != null && arrival.IsBossDialogueActive)
            || (bossDirector != null && bossDirector.IsBossEncounterActive) || PlayerPauseRule.IsPlayerControlLocked();
        private void PresentBossDefeated()
        {
            if (!bossDefeatedPending) return;
            if (player.Form != PlayerForm.Body) { bossDefeatedPending = false; return; } // 대기 중 영혼이 됐으면 취소(표시 직전 확인).
            if (IsBossPresentationBusy) { bossDefeatedSettleFrames = SelectionSettleFrames; return; }
            if (--bossDefeatedSettleFrames > 0) return;
            bossDefeatedPending = false;
            Say(SoulMonologueCue.BossDefeated);
        }
        private void OnChestCreated(BossChest chest)
        {
            if (chest == null || watchedChests.Contains(chest)) return;
            watchedChests.Add(chest); chest.Opened += OnChestOpened;
        }
        // Opened는 보상 지급이 끝난 최초 개봉에서 한 번만 발행된다(보상 생성 실패·재개봉은 제외).
        private void OnChestOpened(BossChest chest, BossChestOpenInfo info) => Say(SoulMonologueCue.ChestOpened);
        private void OnSignal(SoulMonologueCue cue) => Say(cue);

        private void LateUpdate()
        {
            if (!bound) Bind();
            if (!bound) return;
            if (!flow.IsPlaying) { view.Hide(); return; }
            if (!startedRun)
            {
                startedRun = true;
                Say(SoulMonologueCue.ForestEnter, once: true);
                OnCoins();
            }
            BindLava();
            PresentFirstPossession();
            PresentImmuneHint();
            PresentRepossession();
            PresentBossDefeated();
            ObserveSituation();
            ObserveMap();
            ObserveBody();
            ObserveSoul();
            ObserveEnvironment();
            if (!MonologueOn) queue.Flush(); // 설정에서 끄면 표시 중·대기 중 대사를 바로 지운다.
            queue.Tick(PlayerPauseRule.IsPlayerControlLocked() ? 0f : Time.unscaledDeltaTime, view.DisplaySeconds, maximumQueuedSeconds);
            if (queue.CurrentText == null) view.Hide();
            else if (!view.IsVisible || view.DisplayedText != queue.CurrentText) view.Show(queue.CurrentText);
        }
        private void PresentFirstPossession()
        {
            if (!firstPossessionPending) return;
            if (player.Form != PlayerForm.Body) { firstPossessionPending = false; return; }
            // 빙의 연출 끝 직후 선택창이 열릴 수 있어, PLAY 재개 뒤에도 몇 프레임 안정화를 기다린다.
            if (player.IsPossessionAnimating || PlayerPauseRule.IsPlayerControlLocked())
            {
                possessionSettleFrames = SelectionSettleFrames;
                return;
            }
            if (--possessionSettleFrames > 0) return;
            firstPossessionPending = false;
            Say(SoulMonologueCue.FirstPossession, once: true);
        }
        // 면역 힌트도 빙의 연출·스킬 선택이 끝난 뒤에 말한다. 맵은 말하는 시점의 것으로 판정한다.
        private void PresentImmuneHint()
        {
            if (immuneHintBody == null) return;
            if (player.IsPossessionAnimating || PlayerPauseRule.IsPlayerControlLocked())
            {
                immuneSettleFrames = SelectionSettleFrames;
                return;
            }
            if (--immuneSettleFrames > 0) return;
            var body = immuneHintBody;
            immuneHintBody = null;
            SayImmuneBody(body);
        }
        // 다시 빙의한 대사도 빙의 연출·스킬 선택이 끝난 뒤에 말한다. 런마다 한 번만, 실제로 표시됐을 때 기록한다(반복되면 거슬리므로, TBD).
        private void PresentRepossession()
        {
            if (!repossessionPending) return;
            if (repossessionShown || player.Form != PlayerForm.Body) { repossessionPending = false; return; }
            if (player.IsPossessionAnimating || PlayerPauseRule.IsPlayerControlLocked())
            {
                repossessionSettleFrames = SelectionSettleFrames;
                return;
            }
            if (--repossessionSettleFrames > 0) return;
            repossessionPending = false;
            Say(SoulMonologueCue.Repossession); // once를 쓰지 않는다: 표시된 시점에 OnLineShown이 기록한다.
        }
        private void OnLineShown(string key)
        {
            if (key == SoulMonologueCue.Repossession.ToString()) { repossessionShown = true; repossessionPending = false; }
            if (IsSituationKey(key)) lastSituationShownAt = queue.Now;
        }
        private static bool IsSituationKey(string key) =>
            key == SoulMonologueCue.Surrounded.ToString() || key == SoulMonologueCue.SurroundedLowHp.ToString()
            || key == SoulMonologueCue.RangedThreat.ToString() || key == SoulMonologueCue.MeleeApproach.ToString();
        // 상황 대사가 표시·대기 중이거나 공유 간격 안이면 새 상황을 판정하지 않는다(유지 시간도 쌓지 않아, 대사가 끝난 직후 다른 상황이 바로 나오지 않게 한다).
        private bool SituationLineBusy =>
            queue.Contains(SoulMonologueCue.Surrounded.ToString()) || queue.Contains(SoulMonologueCue.SurroundedLowHp.ToString())
            || queue.Contains(SoulMonologueCue.RangedThreat.ToString()) || queue.Contains(SoulMonologueCue.MeleeApproach.ToString())
            || queue.Now - lastSituationShownAt < situation.sharedGap;
        // 포위·원거리 위협·근접 적 접근(#790 후속). 육체 상태에서, 보스전·대사 화면·입력 잠금 중이 아닐 때만 판정한다.
        // 지금 몸이 이미 그 상황에 맞는 몸이면 추천 문구가 어긋나므로 그 상황은 판정하지 않는다(기사=포위, 암살자=원거리, 마법사=근접 접근).
        private void ObserveSituation()
        {
            if (situationScanner == null) situationScanner = new SoulMonologueSituationScanner(situation);
            var eligible = player.Form == PlayerForm.Body && player.CurrentHp > 0f && !player.IsGameOverRequested
                && !bossDefeatedPending && !IsBossPresentationBusy && !IsMapRevealing;
            if (!eligible || SituationLineBusy) { situationScanner.Reset(); return; }
            var allowed = SoulMonologueSituationMask.All;
            var currentBody = MapImmunity.BodyFromId(player.CurrentBody != null ? player.CurrentBody.Id : null, false);
            // 포위 조건(적 수·구역·유지)은 몸과 무관하게 계산한다. 최종 큐만 몸·HP로 고른다(저체력 + 골렘 아님 → 골렘 대사, 그 외 → 포위 대사).
            var golemLine = SoulMonologueSituationMath.UseLowHpSurroundLine(player.CurrentHp, player.MaxHp, situation.lowHpRatio,
                currentBody != MapEffectBody.Unknown, currentBody == MapEffectBody.Golem);
            switch (currentBody)
            {
                case MapEffectBody.Knight: if (!golemLine) allowed &= ~SoulMonologueSituationMask.Surrounded; break;
                case MapEffectBody.Assassin: allowed &= ~SoulMonologueSituationMask.RangedThreat; break;
                case MapEffectBody.Mage: allowed &= ~SoulMonologueSituationMask.MeleeApproach; break;
            }
            // 쿨다운 중이거나 이미 대기열에 있는 상황은 판정하지 않는다: 그 상황이 계속 선택돼도 다른 상황의 유지 시간이 막히지 않는다(#800 3차 리뷰).
            // 포위와 골렘 변형은 같은 키(Surrounded)라 같은 쿨다운이다.
            if (queue.IsBlocked(SoulMonologueCue.Surrounded.ToString(), situation.cooldown)) allowed &= ~SoulMonologueSituationMask.Surrounded;
            if (queue.IsBlocked(SoulMonologueCue.RangedThreat.ToString(), situation.cooldown)) allowed &= ~SoulMonologueSituationMask.RangedThreat;
            if (queue.IsBlocked(SoulMonologueCue.MeleeApproach.ToString(), situation.cooldown)) allowed &= ~SoulMonologueSituationMask.MeleeApproach;
            if (!situationScanner.TryUpdate(Time.deltaTime, player.transform.position, allowed, out var cue)) return;
            // 두 포위 변형은 한 슬롯이다: 키(쿨다운)는 Surrounded로 공유하고 문구만 골렘 대사로 바꾼다.
            if (cue == SoulMonologueCue.Surrounded)
            {
                if (golemLine) Say(SoulMonologueCue.SurroundedLowHp, key: SoulMonologueCue.Surrounded.ToString(), gap: situation.cooldown);
                else if (currentBody != MapEffectBody.Knight) Say(cue, gap: situation.cooldown);
            }
            else Say(cue, gap: situation.cooldown);
        }
        // 영혼 남은 시간이 절반 이하로 줄어드는 순간 한 번 말한다. 영혼이 끝나면(육체 복귀·만료) 다음 영혼 때 다시 말한다.
        private void ObserveSoul()
        {
            var soul = player.Form == PlayerForm.Soul && !player.IsSoulTimeExpired && player.SoulTimeLimit > 0f;
            var low = soul && player.SoulTimeRemaining / player.SoulTimeLimit <= lowSoulThreshold;
            if (queue.Rising("soul", low)) Say(SoulMonologueCue.SoulLow);
            if (!low) queue.Cancel(SoulMonologueCue.SoulLow.ToString());
        }
        private void ObserveBody()
        {
            var body = player.Form == PlayerForm.Body && player.CurrentHp > 0f && !player.IsGameOverRequested;
            var hp = body && player.MaxHp > 0f && player.CurrentHp / player.MaxHp <= lowBodyThreshold;
            var collapsing = body && collapse != null && collapse.Value > 0f && collapse.Normalized <= lowCollapseThreshold;
            var hpEntered = queue.Rising("hp", hp);
            var collapseEntered = queue.Rising("collapse", collapsing);
            if (!hp) queue.Cancel(SoulMonologueCue.LowHp.ToString());
            if (!collapsing) queue.Cancel(SoulMonologueCue.LowCollapse.ToString());
            if (collapseEntered) collapseWarningPending = true;
            if (!collapsing) collapseWarningPending = false;
            if (hpEntered) Say(SoulMonologueCue.LowHp);
            // HP 경고가 우선이다. 붕괴 경고는 보류했다가 HP 경고가 끝나거나 HP가 회복되면 한 번 표시한다.
            if (collapseWarningPending && !queue.Contains(SoulMonologueCue.LowHp.ToString()))
            {
                collapseWarningPending = false;
                Say(SoulMonologueCue.LowCollapse);
            }
        }
        // 최종 보스 첫 맵은 Hunter.Phase가 None이어도 기존 필드 확장을 따라 공개된다.
        private bool IsMapRevealing => (arrival != null && arrival.IsEntrancePresentation)
            || (theme != null && theme.IsTransitioning) || (hunter != null && hunter.IsTransitioning);
        private void ObserveMap()
        {
            if (IsMapRevealing) return;
            MapEffectMap next;
            if (hunter != null && hunter.IsEncounterActive)
            {
                if (hunter.IsTransitioning) return;
                next = hunter.CurrentMap;
            }
            else
            {
                if (theme != null && theme.IsTransitioning) return;
                var index = theme != null ? theme.ActiveThemeIndex : -1;
                next = index == 0 ? MapEffectMap.Lava : index == 1 ? MapEffectMap.Platform : MapEffectMap.None;
            }
            if (next == currentMap) return;
            queue.Cancel(SoulMonologueCue.LavaEnter.ToString()); queue.Cancel(SoulMonologueCue.PlatformEnter.ToString());
            queue.Cancel(SoulMonologueCue.RuinsEnter.ToString()); queue.Cancel(SoulMonologueCue.FearSlow.ToString());
            CancelImmuneHints();
            currentMap = next;
            if (next == MapEffectMap.Lava) Say(SoulMonologueCue.LavaEnter);
            else if (next == MapEffectMap.Platform) Say(SoulMonologueCue.PlatformEnter);
            else if (next == MapEffectMap.ManaRuins) Say(SoulMonologueCue.RuinsEnter);
            // 숲 복귀·공포 묘지 진입은 사용자 결정으로 대사가 없다.
        }
        private void ObserveEnvironment()
        {
            if (IsMapRevealing) return;
            var body = player.Form == PlayerForm.Body && player.CurrentHp > 0f;
            var feared = body && cemetery != null && cemetery.IsSlowing;
            if (queue.Rising("fear", feared)) Say(SoulMonologueCue.FearSlow);
            if (!feared) queue.Cancel(SoulMonologueCue.FearSlow.ToString());
            if (plates != null)
            {
                var count = plates.TriggerCount;
                if (count > plateTriggers && body) Say(SoulMonologueCue.PlatformTriggered);
                plateTriggers = count;
            }
            var effect = ruins != null ? ruins.Effect : null;
            if (effect != observedMana) { observedMana = effect; manaDamage = 0f; }
            if (effect != null)
            {
                if (effect.DamageDealt > manaDamage && body) Say(SoulMonologueCue.RuinsHurt);
                manaDamage = effect.DamageDealt;
            }
        }
    }
}
