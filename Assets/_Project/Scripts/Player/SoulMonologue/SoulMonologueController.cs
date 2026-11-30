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
        [SerializeField, Range(0f, 1f)] private float lowBodyThreshold = .3f;
        [SerializeField, Min(0f)] private float repeatInterval = 12f;
        [SerializeField, Min(3f)] private float maximumQueuedSeconds = 12f;
        [SerializeField, Min(1)] private int shopCoinThreshold = 100;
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
        private HunterManaRuinsEffect observedMana;
        private readonly SoulMonologueQueue queue = new SoulMonologueQueue();
        private readonly Dictionary<string, int> skillLevels = new Dictionary<string, int>();
        private bool bound, startedRun;
        private bool firstPossessionSeen, firstPossessionPending;
        private bool collapseWarningPending; // HP 경고에 밀린 붕괴 경고를 HP 경고가 끝난 뒤 한 번 내보낸다.
        private int possessionSettleFrames;
        private const int SelectionSettleFrames = 3;
        private MapEffectMap currentMap;
        private int plateTriggers;
        private float manaDamage;
        public SoulMonologueQueue Queue => queue;
        private bool AcceptsEvents => flow != null && (flow.State == GameState.Play || flow.State == GameState.Pause);
        public void Configure(SoulMonologueView target) => view = target;
        private void OnEnable() { SoulMonologueSignals.CueRaised += OnSignal; }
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
            hunter = Local<HunterMapChangeController>(); lava = Local<WardenLavaMap>();
            plates = Local<InspectorObservationMap>(); cemetery = Local<HunterCemeteryMap>(); ruins = Local<HunterRuinsMap>();
            flow.RunResetRequested += ResetRun;
            flow.StateChanged += OnStateChanged;
            player.FormChanged += OnFormChanged;
            if (possession != null) possession.Possessed += OnPossessed;
            if (stacks != null) stacks.StackChanged += OnStacks;
            if (wallet != null) wallet.Changed += OnCoins;
            if (inventory != null) inventory.Changed += OnSkills;
            if (lava != null) lava.PlayerDamagedByLava += OnLavaDamage;
            if (arrival != null) arrival.WarningRequested += OnBossWarning;
            bound = true;
            view.Managed = true;
            ResetRun();
            CaptureSkillLevels();
        }
        private void OnDisable()
        {
            SoulMonologueSignals.CueRaised -= OnSignal;
            if (bound)
            {
                if (flow != null) { flow.RunResetRequested -= ResetRun; flow.StateChanged -= OnStateChanged; }
                if (player != null) player.FormChanged -= OnFormChanged;
                if (possession != null) possession.Possessed -= OnPossessed;
                if (stacks != null) stacks.StackChanged -= OnStacks;
                if (wallet != null) wallet.Changed -= OnCoins;
                if (inventory != null) inventory.Changed -= OnSkills;
                if (lava != null) lava.PlayerDamagedByLava -= OnLavaDamage;
                if (arrival != null) arrival.WarningRequested -= OnBossWarning;
            }
            bound = false;
            queue.Reset();
            if (view != null) { view.Hide(); view.Managed = false; }
        }
        public void ResetRun()
        {
            queue.Reset(); startedRun = false; currentMap = MapEffectMap.None;
            firstPossessionSeen = firstPossessionPending = false; possessionSettleFrames = 0; collapseWarningPending = false;
            skillLevels.Clear(); plateTriggers = plates != null ? plates.TriggerCount : 0;
            observedMana = ruins != null ? ruins.Effect : null;
            manaDamage = observedMana != null ? observedMana.DamageDealt : 0f;
            if (view != null) view.Hide();
        }
        private void OnStateChanged(GameState before, GameState after)
        {
            if (after != GameState.Play && after != GameState.Pause) ResetRun();
            if (after != GameState.Play && view != null) view.Hide();
            if (after == GameState.Pause && firstPossessionPending) possessionSettleFrames = SelectionSettleFrames;
        }
        private void Say(SoulMonologueCue cue, string key = null, bool once = false, string text = null)
        {
            if (!AcceptsEvents || view == null) return;
            queue.Request(key ?? cue.ToString(), text ?? view.TextFor(cue), SoulMonologueCatalog.Priority(cue), repeatInterval, once);
        }
        private void OnPossessed(BodyDefinition body, PossessionKind kind)
        {
            if (!AcceptsEvents || firstPossessionSeen) return;
            firstPossessionSeen = firstPossessionPending = true;
            possessionSettleFrames = SelectionSettleFrames;
        }
        private void OnFormChanged(PlayerForm form)
        {
            queue.Cancel(SoulMonologueCue.LowHp.ToString()); queue.Cancel(SoulMonologueCue.LowCollapse.ToString());
            queue.Cancel(SoulMonologueCue.FearSlow.ToString());
            queue.Rising("hp", false); queue.Rising("collapse", false); queue.Rising("fear", false);
            collapseWarningPending = false;
            if (form == PlayerForm.Body)
            {
                queue.Cancel(SoulMonologueCue.SoulEnter.ToString()); queue.Cancel(SoulMonologueCue.SoulFinal.ToString());
            }
            else
            {
                firstPossessionPending = false;
                queue.Cancel(SoulMonologueCue.FirstPossession.ToString());
                var cue = player.DrainSpeedMultiplier > 1f ? SoulMonologueCue.SoulFinal : SoulMonologueCue.SoulEnter;
                // #620 병합 전에는 실제 제한(60초)을 안내한다. 30초 적용 후에는 승인 문구 그대로다.
                var text = view.TextFor(cue);
                if (cue == SoulMonologueCue.SoulEnter) text = text.Replace("30초", Mathf.CeilToInt(player.SoulTimeLimit) + "초");
                Say(cue, text: text);
            }
        }
        private void OnStacks(BodyDefinition body, int count)
        {
            if (body != null && count > 0 && count <= 30 && count % 10 == 0)
                Say(SoulMonologueCue.StackMilestone, "stack:" + body.Id + ":" + count, true);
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
            }
            CaptureSkillLevels();
        }
        private void OnLavaDamage(PlayerStateController target)
        {
            if (target == player && player.Form == PlayerForm.Body) Say(SoulMonologueCue.LavaHurt);
        }
        private void OnBossWarning(string text) => Say(SoulMonologueCue.BossWarning, text: text);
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
            PresentFirstPossession();
            ObserveMap();
            ObserveBody();
            ObserveEnvironment();
            queue.Tick(PlayerPauseRule.IsGamePaused() ? 0f : Time.unscaledDeltaTime, view.DisplaySeconds, maximumQueuedSeconds);
            if (queue.CurrentText == null) view.Hide();
            else if (!view.IsVisible || view.DisplayedText != queue.CurrentText) view.Show(queue.CurrentText);
        }
        private void PresentFirstPossession()
        {
            if (!firstPossessionPending) return;
            if (player.Form != PlayerForm.Body) { firstPossessionPending = false; return; }
            // 빙의 연출 끝 직후 선택창이 열릴 수 있어, PLAY 재개 뒤에도 몇 프레임 안정화를 기다린다.
            if (player.IsPossessionAnimating || PlayerPauseRule.IsGamePaused())
            {
                possessionSettleFrames = SelectionSettleFrames;
                return;
            }
            if (--possessionSettleFrames > 0) return;
            firstPossessionPending = false;
            Say(SoulMonologueCue.FirstPossession, once: true);
        }
        private void ObserveBody()
        {
            var body = player.Form == PlayerForm.Body && player.CurrentHp > 0f && !player.IsGameOverRequested;
            var hp = body && player.MaxHp > 0f && player.CurrentHp / player.MaxHp <= lowBodyThreshold;
            var collapsing = body && collapse != null && collapse.Value > 0f && collapse.Normalized <= lowBodyThreshold;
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
