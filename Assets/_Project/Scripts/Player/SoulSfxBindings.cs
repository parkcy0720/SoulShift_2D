using System.Collections;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Combat;
using SoulShift.Core;
using SoulShift.Enemies;
using SoulShift.EnvironmentAttacks;
using SoulShift.InspectorMap;
using SoulShift.Integration;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using SoulShift.SkillsIntegration;
using SoulShift.UI;
using SoulShift.WardenLava;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>Read-only adapters. Installs at scene load without changing shared scenes/prefabs or gameplay state.</summary>
    public sealed class SoulSfxBindings : MonoBehaviour
    {
        private PlayerStateController player;
        private PossessionSystem possession;
        private PlayerMovement movement;
        private PossessionStacks stacks;
        private SoulAutoAttack soulAttack;
        private PlayerAutoAttackController bodyAttack;
        private SkillInventory inventory;
        private PlayerStatusEffects status;
        private CollapseSystem collapse;
        private BossDirector bosses;
        private BossArrivalSequence arrival;
        private BossMapThemeController mapTheme;
        private CoinWallet wallet;
        private PlayerSkillSelectionBinding selection;
        private int previousCoins;
        private bool cinematic, fieldExpanding, bossTimerWarned;
        private GameFlow flow;
        private readonly Dictionary<string, int> previousSkills = new Dictionary<string, int>();
        private readonly Dictionary<string, int> currentSkills = new Dictionary<string, int>();
        private bool resetting, collapseWarned, soulWarned, stunned, slowed;
        private int knockbackSerial;
        // #637: 상점·용암·발판·환경 공격·사망 슬로우. 모두 이벤트·상태를 읽기만 하고 소유 시스템은 건드리지 않는다.
        private QuickBuyShopView shopView;
        private WardenLavaMap lavaMap;
        private InspectorObservationMap plateMap;
        private readonly HashSet<PlayerEnvironmentAttack> environmentAttacks = new HashSet<PlayerEnvironmentAttack>();
        private bool slowMotionWasActive;
        // #682: D 경고 화면은 수정하지 않고 Shown만 구독한다.
        private WaveWarningView waveWarning;
        [SerializeField, Range(0f, 1f)] private float waveSirenGain = .65f;
        private float nextScan, nextStep;
        private Vector3 lastPosition;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= Loaded;
            SceneManager.sceneLoaded += Loaded;
        }
        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (FindFirstObjectByType<SoulSfx>() != null) return;
            var player = FindFirstObjectByType<PlayerStateController>();
            if (player == null) return;
            var prefab = Resources.Load<GameObject>("SoulSfxRig");
            var root = prefab != null ? Instantiate(prefab) : new GameObject("Soul SFX — original soft bank");
            SceneManager.MoveGameObjectToScene(root, player.gameObject.scene);
            if (root.GetComponent<SoulSfx>() == null) root.AddComponent<SoulSfx>();
            if (root.GetComponent<SoulSfxBindings>() == null) root.AddComponent<SoulSfxBindings>();
            if (root.GetComponent<SoulAmbientSfx>() == null) root.AddComponent<SoulAmbientSfx>();
        }
        private void Start()
        {
            player = FindFirstObjectByType<PlayerStateController>();
            if (player == null) return;
            possession = player.GetComponent<PossessionSystem>();
            soulAttack = player.GetComponent<SoulAutoAttack>();
            bodyAttack = player.GetComponent<PlayerAutoAttackController>();
            status = player.GetComponent<PlayerStatusEffects>();
            collapse = player.GetComponent<CollapseSystem>();
            inventory = FindFirstObjectByType<SkillInventory>();
            bosses = FindFirstObjectByType<BossDirector>();
            arrival = FindFirstObjectByType<BossArrivalSequence>();
            mapTheme = FindFirstObjectByType<BossMapThemeController>();
            wallet = FindFirstObjectByType<CoinWallet>();
            selection = FindFirstObjectByType<PlayerSkillSelectionBinding>();
            if (wallet != null) { previousCoins = wallet.Balance; wallet.Changed += CoinsChanged; }
            flow = GameFlow.Instance;
            player.BodyDissolved += Dissolved;
            player.BodyDied += Died;
            player.SoulTimeExpired += Expired;
            if (possession != null) possession.Possessed += Possessed;
            movement = player.GetComponent<PlayerMovement>();
            if (movement != null) movement.Teleported += Teleported;
            stacks = player.GetComponent<PossessionStacks>();
            if (stacks != null) stacks.TierPresented += StackTierReached;
            if (soulAttack != null) soulAttack.AttackPerformed += SoulAttack;
            if (bodyAttack != null) bodyAttack.AttackPerformed += BodyAttack;
            if (inventory != null) { Capture(previousSkills); inventory.Changed += InventoryChanged; }
            if (bosses != null) { bosses.BossSpawned += BossSpawned; bosses.BossDefeated += BossDefeated; }
            if (flow != null) flow.RunResetRequested += ResetRun;
            AutoSkillBehaviour.SoundRequested += SkillSound;
            DropCollectionFeedback.SoundRequested += DropSound;
            PlayerEnvironmentAttack.Enabled += BindEnvironmentAttack;
            lastPosition = player.transform.position;
            Scan();
        }
        private void Update()
        {
            if (player == null) return;
            if (resetting) { Capture(previousSkills); resetting = false; }
            if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + .5f; Scan(); }
            ObserveSlowMotion();
            if (flow != null && !flow.IsPlaying) { lastPosition = player.transform.position; return; }
            if (Time.timeScale <= 0f) return;
            if (arrival != null)
            {
                if (arrival.IsCinematic && !cinematic)
                { SoulSfx.Play("cinematic.rumble", .45f); SoulSfx.Play("cinematic.alarm", .25f); bossTimerWarned = false; }
                cinematic = arrival.IsCinematic;
                if (!cinematic && arrival.RemainingSeconds > 0f && arrival.RemainingSeconds <= 10f && !bossTimerWarned)
                { bossTimerWarned = true; SoulSfx.Play("warning.boss_timer", .5f); }
            }
            if (mapTheme != null)
            {
                var expanding = mapTheme.IsTransitioning && mapTheme.FrontRadius >= 0f;
                if (expanding && !fieldExpanding) SoulSfx.Play("cinematic.field", .35f);
                fieldExpanding = expanding;
            }
            if (player.Form == PlayerForm.Body)
            {
                soulWarned = false;
                if (collapse != null && collapse.Value <= 10f && collapse.Value > 0f && !collapseWarned)
                { collapseWarned = true; SoulSfx.Play("warning.collapse", .5f); }
                if (collapse != null && collapse.Value > 10f) collapseWarned = false;
                if ((player.transform.position - lastPosition).sqrMagnitude > .0001f && Time.time >= nextStep)
                { SoulSfx.Play("step.body", .12f); nextStep = Time.time + .38f; }
            }
            else if (player.SoulTimeRemaining <= 10f && player.SoulTimeRemaining > 0f && !soulWarned)
            { soulWarned = true; SoulSfx.Play("warning.soul", .5f); }
            lastPosition = player.transform.position;
            if (status == null) return;
            if (status.IsStunned && !stunned) SoulSfx.Play("status.stun", .35f);
            if (status.IsSlowed && !slowed) SoulSfx.Play("status.slow", .3f);
            if (status.KnockbackSerial != knockbackSerial) SoulSfx.Play("status.knockback", .3f);
            stunned = status.IsStunned; slowed = status.IsSlowed; knockbackSerial = status.KnockbackSerial;
        }
        private void Scan()
        {
            foreach (var health in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
                if (health.GetComponent<SoulEnemySfx>() == null) health.gameObject.AddComponent<SoulEnemySfx>();
            BindShop(); BindLava(); BindPlates(); BindWaveWarning();
            environmentAttacks.RemoveWhere(attack => attack == null); // 파괴된 컴포넌트가 쌓이지 않게 정리
            foreach (var attack in FindObjectsByType<PlayerEnvironmentAttack>(FindObjectsSortMode.None)) BindEnvironmentAttack(attack);
        }

        private void BindWaveWarning()
        {
            if (waveWarning != null) return;
            foreach (var view in FindObjectsByType<WaveWarningView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (view.gameObject.scene != gameObject.scene) continue;
                waveWarning = view;
                waveWarning.Shown += WaveWarningShown;
                break;
            }
        }

        private void WaveWarningShown()
        {
            // 일반 Play: 정지 중에는 거부하고 Pause/결과/재시작 때 기존 정리 경로로 끈다.
            if (isActiveAndEnabled) SoulSfx.Play(SoulSfxExtraIds.WaveSiren, waveSirenGain);
        }

        // ── #637 추가 소리 ────────────────────────────────────────────────
        // 상점(#633): 열릴 때·상품에 커서를 올릴 때·구매 성공 때. 정지(Shop) 중이라 표시용으로 재생한다.
        private void BindShop()
        {
            if (shopView != null) return;
            shopView = FindFirstObjectByType<QuickBuyShopView>(FindObjectsInactive.Include);
            if (shopView == null) return;
            shopView.Opened += ShopOpened;
            shopView.ProductHovered += ShopHovered;
            shopView.Purchased += ShopPurchased;
        }
        private void ShopOpened() => SoulSfx.Play(SoulSfxExtraIds.ShopOpen, .55f, true);
        private void ShopHovered(string productId) => SoulSfx.Play(SoulSfxExtraIds.ShopHover, .4f, true);
        private void ShopPurchased(string productId) => SoulSfx.Play(SoulSfxExtraIds.ShopPurchase, .6f, true);

        // 용암 치이익: 실제 용암 피해가 들어간 순간(첫 접촉 즉시, 이후 1초 간격)에만 낸다. 면역·쉴드·정지 중에는 피해가 없으니 소리도 없다.
        private void BindLava()
        {
            var active = WardenLavaMap.Active;
            if (active == lavaMap) return;
            if (lavaMap != null) lavaMap.PlayerDamagedByLava -= LavaDamaged;
            lavaMap = active;
            if (lavaMap != null) lavaMap.PlayerDamagedByLava += LavaDamaged;
        }
        private void LavaDamaged(PlayerStateController target)
        {
            if (target == player) SoulSfx.Play(SoulSfxExtraIds.LavaSizzle, .5f);
        }

        // 발판 밟기: 발판 효과가 작동한 순간 한 번(D의 PlateStepped).
        private void BindPlates()
        {
            if (plateMap != null) return;
            plateMap = FindFirstObjectByType<InspectorObservationMap>(FindObjectsInactive.Include);
            if (plateMap != null) plateMap.PlateStepped += PlateStepped;
        }
        private void PlateStepped(Vector2 at) => SoulSfx.Play(SoulSfxExtraIds.PlateStep, .6f);

        // 일회용 환경 공격(상자 보상)이 터질 때: 보스 환경 공격과 같은 소리(hazard.*). 한 번에 여러 곳이 터져도 같은 소리는 0.14초 간격 제한으로 한 번만 난다.
        private void BindEnvironmentAttack(PlayerEnvironmentAttack attack)
        {
            if (attack != null && environmentAttacks.Add(attack)) attack.Detonated += EnvironmentAttackDetonated;
        }
        private void EnvironmentAttackDetonated(EnvironmentAttackKind kind, BossHazardShape shape, int hits)
        {
            var id = SoulSfxExtraIds.EnvironmentAttackDetonation(kind);
            if (id != null) SoulSfx.Play(id, .7f);
        }

        // 사망 슬로우: GameFlow.RequestSlowMotion이 켜지는 순간 한 번. 보스·플레이어 처치 호출부가 어디든 같은 소리가 난다.
        private void ObserveSlowMotion()
        {
            var current = flow != null ? flow : GameFlow.Instance;
            var active = current != null && current.IsSlowMotionActive;
            if (SoulSfxExtraIds.SlowMotionStarted(slowMotionWasActive, active))
            {
                var id = current.ActiveSlowMotionCue switch
                {
                    GameFlow.SlowMotionCue.PlayerDeath => "death.slow_player",
                    GameFlow.SlowMotionCue.BossKill => "death.slow_boss",
                    _ => SoulSfxExtraIds.DeathSlow
                };
                SoulSfx.Play(id, .6f, true);
            }
            slowMotionWasActive = active;
        }
        // 상점 순간이동(#415): 기존 효과음 중 그림자 질주를 재사용한다. 새 음원은 만들지 않는다(#431).
        private void Teleported(Vector2 from, Vector2 to) => SoulSfx.Play("skill.assassin.shadow_dash", .5f);
        private void SoulAttack(Vector2 _) => SoulSfx.Play("attack.soul", .4f);
        private void BodyAttack(PlayerBasicAttackInfo info) { if (info.Body != null) SoulSfx.Play("attack." + info.Body.Id, .45f); }
        private void Possessed(BodyDefinition body, PossessionKind kind)
        {
            collapseWarned = soulWarned = false;
            SoulSfx.Play(kind == PossessionKind.FromBody ? "player.transfer" : "player.possess", .65f, true);
        }
        // 임계 단계(10·20·30·40·50스택) 도달 1회당 한 번 호출된다(PossessionStacks.TierReached).
        private void StackTierReached(BodyDefinition body, int tier)
        {
            foreach (var id in StackTierSoundIds(tier, stacks != null ? PossessionStackRules.Tier(stacks.MaxStacks, stacks.StepSize, stacks.MaxStacks) : 3))
                SoulSfx.PlayWithPitch(id, StackSoundGain(id), StackSoundPitch(id), true);
        }

        /// <summary>스택 소리 재생 음량(gain). 뾰로롱은 높은 음이라 저역 통과 필터·동시 재생 감쇠에 묻혀 더 키운다(임시값, 최종 음량은 0~1로 잘린다).</summary>
        public static float StackSoundGain(string id) => id == "player.stack_unlock" ? 1.6f : 1f;

        /// <summary>스택 소리 피치. 뾰로롱을 높여 필터에 덜 묻히게 한다(임시값, 새 소리 에셋으로 바꾸면 1로 되돌린다).</summary>
        public static float StackSoundPitch(string id) => id == "player.stack_unlock" ? 1.3f : 1f;

        /// <summary>
        /// 임계 단계에 도달했을 때 재생할 소리 ID. 모든 단계에서 레벨업음 1회, 최대 단계(30스택)는 '뾰로롱'을 더한다.
        /// 겹치면 나중 소리가 작아지므로 뾰로롱을 먼저 낸다(#427 임시 해석: 최대 단계에서 레벨업음을 빼려면 이 함수만 고친다).
        /// </summary>
        public static string[] StackTierSoundIds(int tier, int maxTier)
        {
            if (tier <= 0) return System.Array.Empty<string>();
            return tier >= maxTier ? new[] { "player.stack_unlock", "player.stack_levelup" } : new[] { "player.stack_levelup" };
        }
        private void Dissolved(BodyDefinition body, BodyLeaveReason reason) { if (reason != BodyLeaveReason.Death) SoulSfx.Play(reason == BodyLeaveReason.Collapse ? "player.collapse" : "player.leave", .6f); } // HP 0은 Died가 소리를 낸다(#620)
        private void Died() => SoulSfx.Play("player.death", .55f, true);
        private void Expired() => SoulSfx.Play("player.soul_expire", .55f, true);
        private void BossSpawned(int index, GameObject obj)
        {
            var entrance = obj != null ? obj.GetComponent<BossEntrance>() : null;
            if (entrance != null && entrance.IsPlaying && !entrance.HasPresentationStarted)
                StartCoroutine(WaitForBossArrival(index, entrance));
            else SoulSfx.Play("boss." + BossName(index) + ".arrival", .7f, true);
        }

        private IEnumerator WaitForBossArrival(int index, BossEntrance entrance)
        {
            while (entrance != null && entrance.IsPlaying && !entrance.HasPresentationStarted) yield return null;
            if (entrance != null && entrance.IsPlaying && entrance.HasPresentationStarted &&
                (flow == null || flow.IsPlaying))
                SoulSfx.Play("boss." + BossName(index) + ".arrival", .7f, true);
        }

        private void OnDisable() => StopAllCoroutines();
        private void BossDefeated(int index, int coins, int hp) => SoulSfx.Play("boss.reward", .55f, true);
        private void CoinsChanged()
        {
            var earned = wallet.Balance - previousCoins;
            previousCoins = wallet.Balance;
            if (!resetting && IsSelectionCoinReward(earned) && flow != null && flow.IsPausedFor(PauseReason.Selection))
                SoulSfx.Play("skill.coin_reward", .5f, true);
        }
        // 만렙 코인 보상(AD-SK01)은 세션이 설정된 지급액으로 정산하며 Completed를 먼저 기록한 뒤 지갑을 올린다.
        // 지급액을 코드에 고정하지 않고 세션의 값과 완료 상태를 함께 본다.
        private bool IsSelectionCoinReward(int earned)
        {
            var session = selection != null ? selection.Session : null;
            return session != null && earned > 0 && earned == session.EmptyCandidateCoinReward
                && session.State == SkillSelectionState.Completed;
        }
        internal static string BossName(int index) => index == 0 ? "warden" : index == 1 ? "inspector" : "hunter";
        private static void SkillSound(string id, Vector3 position, bool impact)
        {
            if (SoulSfx.IsAudible(position)) SoulSfx.Play("skill." + id + (impact ? ".impact" : ""), impact ? .4f : .55f);
        }
        private static bool DropSound(DropKind kind)
        {
            if (!SoulSfx.IsAvailable) return false;
            SoulSfx.Play(kind == DropKind.Coin ? "item.coin" : "item.potion", .5f);
            return true;
        }
        private void Capture(Dictionary<string, int> destination)
        {
            destination.Clear();
            if (inventory == null) return;
            foreach (var slot in inventory.Slots) if (!slot.IsEmpty) destination[slot.Definition.Id] = slot.Level;
        }
        private void InventoryChanged()
        {
            Capture(currentSkills);
            if (!resetting)
            {
                var added = false; var upgraded = false;
                foreach (var pair in currentSkills)
                    if (!previousSkills.TryGetValue(pair.Key, out var level)) added = true;
                    else if (pair.Value > level) upgraded = true;
                if (upgraded) SoulSfx.Play("skill.level_up", .6f, true);
                else if (added) SoulSfx.Play(currentSkills.Count == previousSkills.Count ? "skill.replace" : "skill.acquire", .6f, true);
            }
            Capture(previousSkills);
        }
        private void ResetRun()
        {
            StopAllCoroutines();
            resetting = true; previousSkills.Clear(); collapseWarned = soulWarned = stunned = slowed = false;
            knockbackSerial = 0; nextStep = 0f;
            cinematic = fieldExpanding = bossTimerWarned = false;
            slowMotionWasActive = false;
        }
        private void OnDestroy()
        {
            if (player != null) { player.BodyDissolved -= Dissolved; player.BodyDied -= Died; player.SoulTimeExpired -= Expired; }
            if (possession != null) possession.Possessed -= Possessed;
            if (movement != null) movement.Teleported -= Teleported;
            if (stacks != null) stacks.TierPresented -= StackTierReached;
            if (soulAttack != null) soulAttack.AttackPerformed -= SoulAttack;
            if (bodyAttack != null) bodyAttack.AttackPerformed -= BodyAttack;
            if (inventory != null) inventory.Changed -= InventoryChanged;
            if (bosses != null) { bosses.BossSpawned -= BossSpawned; bosses.BossDefeated -= BossDefeated; }
            if (flow != null) flow.RunResetRequested -= ResetRun;
            if (wallet != null) wallet.Changed -= CoinsChanged;
            if (waveWarning != null) waveWarning.Shown -= WaveWarningShown;
            AutoSkillBehaviour.SoundRequested -= SkillSound;
            DropCollectionFeedback.SoundRequested -= DropSound;
            PlayerEnvironmentAttack.Enabled -= BindEnvironmentAttack;
            if (shopView != null) { shopView.Opened -= ShopOpened; shopView.ProductHovered -= ShopHovered; shopView.Purchased -= ShopPurchased; }
            if (lavaMap != null) lavaMap.PlayerDamagedByLava -= LavaDamaged;
            if (plateMap != null) plateMap.PlateStepped -= PlateStepped;
            foreach (var attack in environmentAttacks) if (attack != null) attack.Detonated -= EnvironmentAttackDetonated;
            environmentAttacks.Clear();
        }
    }
}
