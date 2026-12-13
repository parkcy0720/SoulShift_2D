using System;
using System.Collections.Generic;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.Enemies;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>보스의 공개 HP를 읽어 기존 Canvas와 UIPanel 위에 표시한다. 전투 데이터는 변경하지 않는다.</summary>
    [DisallowMultipleComponent]
    public sealed class BossHealthHUD : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private BossDirector bossDirector;
        [SerializeField] private BossDefinition[] bossDefinitions = Array.Empty<BossDefinition>();
        [SerializeField] private UIPanel panel;
        [SerializeField] private Image healthFill;
        [SerializeField] private Image damageFill;
        [SerializeField] private Text bossName;
        [SerializeField] private Text hpText;
        [SerializeField] private Text countdownText;
        private BossArrivalSequence bossArrival;
        [SerializeField] private Sprite[] bossFillSprites = Array.Empty<Sprite>();
        [Tooltip("선택. 체력판 왼쪽 원 안의 보스 얼굴(#368). 번호는 보스 번호와 같다. 비우면 원을 비워 둔다.")]
        [SerializeField] private Image bossIcon;
        [SerializeField] private Sprite[] bossIconSprites = Array.Empty<Sprite>();
        [Tooltip("보스 번호(집행관 0·감찰관 1·사냥꾼 2)별 표시 이름. 비어 있으면 보스 정의의 DisplayName을 쓴다. 이름은 2026-11-10 결정(01 §12).")]
        [SerializeField] private string[] bossDisplayNames = Array.Empty<string>();
        [Tooltip("숫자 표시는 미정이므로 기본은 숨김.")]
        [SerializeField] private bool showNumbers;
        [Tooltip("스킬 선택·교체 화면이 열린 동안 체력판을 숨긴다(#367). 선택 패널 위쪽과 겹치지 않게 한다.")]
        [SerializeField] private bool hideDuringSelection = true;
        [SerializeField, Min(0f)] private float damageDelay = 0.25f;
        [SerializeField, Min(0.01f)] private float damageCatchupPerSecond = 0.8f;

        private readonly Dictionary<int, EnemyHealth> living = new Dictionary<int, EnemyHealth>();
        private readonly List<int> stale = new List<int>();
        private EnemyHealth displayed;
        private float previousRatio, delayRemaining;
        private bool started, subscribed;
        public int CurrentBossIndex { get; private set; } = -1;
        public bool IsVisible => panel != null && panel.IsVisible;
        public float DisplayedRatio => healthFill != null ? healthFill.fillAmount : 0f;

        private void Start() { started = true; Bind(); }
        // HUD 배경 투명도(#558): 보스 체력바 틀(Frame)에도 같은 설정을 적용한다. 체력 막대·글자는 그대로다.
        private void Awake() => HudBackgroundOpacity.Attach(gameObject);

        private void OnEnable() { if (started) Bind(); }

        private void Bind()
        {
            if (subscribed) return;
            if (panel == null) panel = GetComponent<UIPanel>();
            if (gameFlow == null) gameFlow = FindFirstObjectByType<GameFlow>();
            if (bossDirector == null) bossDirector = FindFirstObjectByType<BossDirector>();
            if (panel == null || healthFill == null || damageFill == null || bossName == null || gameFlow == null || bossDirector == null)
            {
                Debug.LogWarning("[BossHealthHUD] HUD 표시 또는 진행 참조가 없습니다. 전용 Prefab의 Inspector를 확인하세요.", this);
                SetVisible(false);
                return;
            }
            bossArrival = FindFirstObjectByType<BossArrivalSequence>();
            PlaceAfterExistingHUD();
            bossDirector.BossSpawned += OnBossSpawned;
            bossDirector.BossDefeated += OnBossDefeated;
            gameFlow.StateChanged += OnStateChanged;
            gameFlow.RunResetRequested += ResetDisplay;
            subscribed = true;
            Resynchronize();
            Refresh(0f);
        }

        // 같은 Canvas 안에서 시야 마스크와 기존 HUD 다음, 메뉴 패널보다 앞에 둔다.
        private void PlaceAfterExistingHUD()
        {
            var existing = FindFirstObjectByType<HUDController>();
            var canvas = existing != null ? existing.GetComponentInParent<Canvas>() : GetComponentInParent<Canvas>();
            if (canvas == null) { Debug.LogWarning("[BossHealthHUD] 기존 HUD Canvas 아래에 배치하세요.", this); return; }
            if (transform.parent != canvas.transform) transform.SetParent(canvas.transform, false);
            if (existing != null && existing.transform.parent == canvas.transform)
                transform.SetSiblingIndex(existing.transform.GetSiblingIndex() + 1);
            foreach (var graphic in GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        private bool CanDisplay => gameFlow != null && (gameFlow.State == GameState.Play || gameFlow.State == GameState.Pause);

        private void Resynchronize()
        {
            living.Clear();
            if (!CanDisplay) return;
            foreach (var health in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            {
                if (!health.IsAlive) continue;
                foreach (var definition in bossDefinitions)
                    if (definition != null && health.Definition == definition.Enemy) living[definition.SpawnIndex] = health;
            }
        }

        private void OnBossSpawned(int index, GameObject instance)
        {
            var health = instance != null ? instance.GetComponent<EnemyHealth>() : null;
            if (health == null) return;
            living[index] = health;
            Refresh(0f);
        }

        private void OnBossDefeated(int index, int coin, int hp)
        {
            living.Remove(index);
            Refresh(0f);
        }

        private void OnStateChanged(GameState before, GameState after)
        {
            if (after == GameState.Play || after == GameState.Pause) Refresh(0f);
            else ResetDisplay();
        }

        private void LateUpdate()
        {
            if (subscribed) Refresh(gameFlow.IsPlaying ? Time.deltaTime : 0f);
        }

        /// <summary>중첩 시 최고 생존 보스 번호를 우선한다. 팀 합의 전 표현 정책은 여기서 교체한다.</summary>
        private EnemyHealth SelectBoss(out int selected)
        {
            selected = -1;
            EnemyHealth result = null;
            stale.Clear();
            foreach (var entry in living)
            {
                if (entry.Value == null || !entry.Value.IsAlive) { stale.Add(entry.Key); continue; }
                if (!entry.Value.gameObject.activeInHierarchy || entry.Key <= selected) continue;
                selected = entry.Key;
                result = entry.Value;
            }
            foreach (var index in stale) living.Remove(index);
            return result;
        }

        private void Refresh(float dt)
        {
            if (!CanDisplay) { SetVisible(false); return; }
            var health = SelectBoss(out var index);
            if (health == null) { ClearVisuals(); return; }
            var ratio = HealthRatio(health.CurrentHealth, health.MaxHealth);
            if (health != displayed)
            {
                displayed = health;
                CurrentBossIndex = index;
                damageFill.fillAmount = ratio;
                delayRemaining = 0f;
                previousRatio = ratio;
                if (index >= 0 && index < bossFillSprites.Length && bossFillSprites[index] != null) healthFill.sprite = bossFillSprites[index];
                if (bossIcon != null)
                {
                    var icon = index >= 0 && index < bossIconSprites.Length ? bossIconSprites[index] : null;
                    bossIcon.sprite = icon;
                    bossIcon.enabled = icon != null;
                }
            }
            if (ratio < previousRatio) delayRemaining = damageDelay;
            healthFill.fillAmount = ratio;
            if (ratio >= damageFill.fillAmount) damageFill.fillAmount = ratio;
            else if (delayRemaining > 0f) delayRemaining = Mathf.Max(0f, delayRemaining - dt);
            else damageFill.fillAmount = Mathf.MoveTowards(damageFill.fillAmount, ratio, Mathf.Max(0f, dt) * damageCatchupPerSecond);
            previousRatio = ratio;
            bossName.text = ResolveName(bossDisplayNames, index, health.Definition != null ? health.Definition.DisplayName : null);
            if (hpText != null)
            {
                hpText.enabled = showNumbers;
                if (showNumbers) hpText.text = Mathf.CeilToInt(health.CurrentHealth) + " / " + Mathf.CeilToInt(health.MaxHealth);
            }
            if (countdownText != null)
            {
                countdownText.text = bossArrival != null ? CountdownText(index, bossArrival.EncounterBossIndex,
                    bossArrival.IsEncounterActive, bossArrival.HasTimeLimit, bossArrival.RemainingSeconds) : string.Empty;
                countdownText.color = bossArrival != null && bossArrival.RemainingSeconds <= 30f
                    ? new Color(.94f,.26f,.29f,1) : Color.white;
            }
            SetVisible(!SkillSelectionRules.HidesHud(gameFlow.State, gameFlow.IsPausedFor(PauseReason.Selection), hideDuringSelection));
        }

        /// <summary>번호에 맞는 표시 이름을 쓰고, 없거나 비어 있으면 보스 정의 이름, 그것도 없으면 "보스".</summary>
        public static string ResolveName(string[] names, int index, string fallback)
        {
            if (names != null && index >= 0 && index < names.Length && !string.IsNullOrWhiteSpace(names[index])) return names[index];
            return string.IsNullOrWhiteSpace(fallback) ? "보스" : fallback;
        }

        public static string CountdownText(int displayed, int encounter, bool active, bool limited, float seconds)
        {
            if (displayed < 0 || displayed != encounter || !active || !limited || float.IsNaN(seconds) || float.IsInfinity(seconds)) return string.Empty;
            return "남은 시간 " + HUDController.FormatHudTime(Mathf.CeilToInt(Mathf.Max(0,seconds)));
        }

        public static float HealthRatio(float current, float max)
        {
            if (float.IsNaN(current) || float.IsInfinity(current) || float.IsNaN(max) || float.IsInfinity(max) || max <= 0f) return 0f;
            return Mathf.Clamp01(current / max);
        }

        private void SetVisible(bool visible)
        {
            if (panel == null) return;
            panel.SetVisible(visible);
            var group = panel.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        private void ClearVisuals()
        {
            displayed = null;
            CurrentBossIndex = -1;
            previousRatio = 0f; delayRemaining = 0f;
            if (healthFill != null) healthFill.fillAmount = 0f;
            if (damageFill != null) damageFill.fillAmount = 0f;
            if (bossName != null) bossName.text = string.Empty;
            if (hpText != null) hpText.text = string.Empty;
            if (countdownText != null) countdownText.text = string.Empty;
            SetVisible(false);
        }

        private void ResetDisplay() { living.Clear(); ClearVisuals(); }

        private void OnDisable()
        {
            if (subscribed)
            {
                if (bossDirector != null) { bossDirector.BossSpawned -= OnBossSpawned; bossDirector.BossDefeated -= OnBossDefeated; }
                if (gameFlow != null) { gameFlow.StateChanged -= OnStateChanged; gameFlow.RunResetRequested -= ResetDisplay; }
            }
            subscribed = false;
            ResetDisplay();
        }
    }
}
