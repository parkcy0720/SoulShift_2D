using UnityEngine;
using System;
using System.Collections.Generic;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// Schedules one automatic skill from an owned slot or an external level source. The first cast waits a complete interval;
    /// a long frame emits at most one cast and discards catch-up time. Body changes do
    /// not reset it. A paused source retains cooldown/effects without advancing them; pending enemy warnings are cancelled.
    /// </summary>
    public abstract class AutoSkillBehaviour : MonoBehaviour
    {
        /// <summary>Optional presentation notification at an actual effect, not at an empty cooldown attempt.</summary>
        public static event Action<string, Vector3, bool> SoundRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSoundObservers() => SoundRequested = null;

        protected void ReportSound(Vector3 position, bool impact = false)
        {
            if (definition == null || source == null) return;
            var handlers = SoundRequested;
            if (handlers == null) return;
            foreach (Action<string, Vector3, bool> handler in handlers.GetInvocationList())
                try { handler(definition.Id, position, impact); }
                catch (Exception exception) { Debug.LogException(exception, this); }
        }
        [SerializeField] private SkillInventory inventory;
        [SerializeField] private AutoSkillSource source;
        [SerializeField] private SkillDefinition definition;
        [SerializeField] private LayerMask targetLayers = ~0;

        private SkillInventory subscribedInventory;
        private AutoSkillSource subscribedSource;
        private float elapsed;
        // 쿨타임이 시작되는 순간(시전 직후·초기화 뒤 첫 진행)의 소유자 배율. 쿨타임이 끝날 때까지 유지한다(#557).
        private float cooldownMultiplier = 1f;
        private bool cooldownLatched;
        private bool stepping;
        private bool clearing;
        private int simulationStep;
        private readonly List<PendingAttack> pendingAttacks = new List<PendingAttack>();
        public int PendingAttackCount => pendingAttacks.Count;

        // Capture the center and damage data before calling; player casts remain synchronous.
        protected void WarnBeforeAttack(Vector2 center, float radius, bool impact, Action attack,
            float? warningSeconds = null)
        {
            if (Source == null || !Source.IsEnemyCaster) { attack(); return; }
            if (!Source.CanMaintainWarning) return;
            var settings = EnemySkillTelegraphSettings.Current;
            var prefab = impact ? settings.ImpactPrefab : settings.AreaPrefab;
            GameObject visual = null;
            if (prefab != null)
            {
                visual = Instantiate(prefab, new Vector3(center.x, center.y, Source.transform.position.z), Quaternion.identity);
                visual.name = "Enemy Skill Warning";
                var scale = radius / (impact ? settings.ImpactVisibleRadius : settings.AreaVisibleRadius);
                visual.transform.localScale = Vector3.one * scale;
            }
            pendingAttacks.Add(new PendingAttack { CreatedStep = simulationStep, Remaining = warningSeconds ?? settings.WarningSeconds, Visual = visual, Attack = attack });
        }
        private void ClearWarnings()
        {
            foreach (var pending in pendingAttacks) RemoveWarning(pending.Visual);
            pendingAttacks.Clear();
        }
        private static void RemoveWarning(GameObject visual)
        {
            if (visual == null) return;
            visual.SetActive(false);
            if (Application.isPlaying) Destroy(visual); else DestroyImmediate(visual);
        }
        private void AdvanceWarnings(float dt)
        {
            var version = RuntimeVersion;
            // Detach before callbacks: damage may reset or destroy this component.
            for (var i = pendingAttacks.Count - 1; i >= 0; i--)
            {
                var pending = pendingAttacks[i];
                if (pending.CreatedStep == simulationStep) continue;
                pending.Remaining -= dt;
                if (pending.Remaining > 0f) continue;
                pendingAttacks.RemoveAt(i);
                RemoveWarning(pending.Visual);
                pending.Attack();
                if (this == null || !IsRuntimeCurrent(version)) return;
                if (!source.CanMaintainWarning) { ClearWarnings(); return; }
            }
        }
        private sealed class PendingAttack
        {
            public int CreatedStep;
            public float Remaining;
            public GameObject Visual;
            public Action Attack;
        }

        /// <summary>
        /// Read-only cooldown for HUD display. True only while the skill is owned/resolved and has a
        /// positive interval. remaining counts down to the next cast; it holds still while paused.
        /// </summary>
        public bool TryGetCooldown(out float remaining, out float interval)
        {
            remaining = 0f;
            interval = 0f;
            if (source == null || source.IsTerminal || !TryResolveLevel(out var level)
                || !TryRead(level, "interval", out interval) || interval <= 0f)
            {
                interval = 0f;
                return false;
            }
            interval = ApplyEnemyCooldownOverride(interval);
            interval *= cooldownLatched ? cooldownMultiplier : ReadCooldownMultiplier();
            remaining = Mathf.Clamp(interval - elapsed, 0f, interval);
            return true;
        }

        // 플레이어 스킬만 소유자 배율을 받는다. 잘못된 값은 1(감소 없음)로 본다.
        private float ReadCooldownMultiplier()
        {
            if (source == null || definition == null || source.IsEnemyCaster) return 1f;
            var multiplier = source.GetSkillCooldownMultiplier(definition);
            return Finite(multiplier) && multiplier > 0f ? multiplier : 1f;
        }

        // 적 시전자가 쿨타임 고정값을 가지면(엘리트, #677) 정의의 interval 대신 쓴다.
        private float ApplyEnemyCooldownOverride(float interval)
        {
            if (source == null || !source.IsEnemyCaster) return interval;
            var fixedSeconds = source.EnemyCooldownSecondsOverride;
            return Finite(fixedSeconds) && fixedSeconds > 0f ? fixedSeconds : interval;
        }

        private void LatchCooldown()
        {
            cooldownMultiplier = ReadCooldownMultiplier();
            cooldownLatched = true;
        }

        /// <summary>Shared asset configured on this component; runtime ownership stays in Inventory.</summary>
        public SkillDefinition ConfiguredDefinition => definition;

        protected SkillInventory Inventory => inventory;
        protected AutoSkillSource Source => source;
        protected SkillDefinition Definition => definition;
        protected LayerMask TargetLayers => targetLayers;
        /// <summary>Capture before invoking foreign damage/event code; stop the batch if it changes.</summary>
        protected int RuntimeVersion { get; private set; }

        protected virtual void Awake() => Bind();
        protected virtual void OnEnable() => Bind();
        protected virtual void Start() => Bind();
        protected virtual void Update() => Step(Time.deltaTime);
        protected virtual void OnDisable() => ResetRuntime();
        protected virtual void OnDestroy()
        {
            Unbind();
            ResetRuntime();
        }

        public void Configure(SkillInventory ownerInventory, AutoSkillSource ownerSource,
            SkillDefinition skillDefinition)
        {
            ResetRuntime();
            Unbind();
            inventory = ownerInventory;
            source = ownerSource;
            definition = skillDefinition;
            Bind();
        }

        public void SetTargetLayers(LayerMask layers)
        {
            if (targetLayers.value == layers.value) return;
            ResetRuntime();
            targetLayers = layers;
        }

        public void Step(float deltaTime)
        {
            if (stepping || !isActiveAndEnabled) return;
            Bind();
            // A missing source is terminal, unlike a paused/disabled live source.
            // Clean it even when Time.deltaTime is zero during a common pause.
            if (source == null || source.IsTerminal || !TryResolveLevel(out var level) || !TryResolveData(level, out _))
            {
                ResetRuntime();
                return;
            }
            // Explicit warning cancellation policy applies even on a zero-delta pause frame.
            if (!source.CanMaintainWarning) ClearWarnings();
            if (!Finite(deltaTime) || deltaTime <= 0f || !CanAdvanceEffects()) return;
            if (!TryRead(level, "interval", out var interval) || interval <= 0f
                || (RequiresDamage && (!TryRead(level, "damage", out var damage) || damage <= 0f)))
            {
                ResetRuntime();
                return;
            }

            deltaTime *= source.SimulationSpeed;
            stepping = true;
            var version = RuntimeVersion;
            try
            {
                // Existing effects advance before new casts, so a new projectile is not
                // incorrectly moved by time that preceded its creation.
                unchecked { simulationStep++; }
                AdvanceEffects(deltaTime);
                if (!IsRuntimeCurrent(version)) return;
                if (source.CanMaintainWarning) AdvanceWarnings(deltaTime);
                if (!IsRuntimeCurrent(version) || !source.CanStartNewCast) return;
                interval = ApplyEnemyCooldownOverride(interval);
                if (!cooldownLatched) LatchCooldown();
                elapsed += deltaTime;
                if (elapsed < interval * cooldownMultiplier) return;
                elapsed = 0f;
                // 다음 쿨타임은 지금 육체 기준으로 새로 시작한다. Cast 안에서 초기화되면 다시 풀린다.
                LatchCooldown();
                Cast(level);
                if (source == null || source.IsTerminal) ResetRuntime();
            }
            finally { stepping = false; }
        }

        public void ResetRuntime()
        {
            unchecked { RuntimeVersion++; }
            elapsed = 0f;
            cooldownLatched = false;
            if (clearing) return;
            clearing = true;
            try { ClearWarnings(); ClearEffects(); }
            finally { clearing = false; }
        }

        /// <summary>Player: actual owned definition. External mode: configured shared definition.</summary>
        protected bool TryRead(int level, string key, out float value)
        {
            value = 0f;
            if (!TryResolveData(level, out var data)) return false;
            if (key == "damage" && source != null && source.IsEnemyCaster)
            {
                foreach (var effect in data.Effects)
                {
                    if (effect.EffectId != "enemy_damage") continue;
                    value = effect.Value;
                    return Finite(value);
                }
            }
            foreach (var effect in data.Effects)
            {
                if (effect.EffectId != key) continue;
                value = effect.Value;
                // 플레이어 공격 스킬 피해만 소유자 배율을 받는다(전장의 포효). 적 시전자는 배율 1.
                if (key == "damage" && source != null && !source.IsEnemyCaster)
                    value *= source.OwnerSkillDamageMultiplier;
                return Finite(value);
            }
            return false;
        }

        protected bool IsRuntimeCurrent(int version) => RuntimeVersion == version && CanContinueEffects();

        /// <summary>Use inside a new cast batch after foreign callbacks; existing effects use IsRuntimeCurrent.</summary>
        protected bool CanContinueCast(int version) => IsRuntimeCurrent(version) && source.CanStartNewCast;

        /// <summary>Live simulation gate; version/generation guards belong to the current batch.</summary>
        protected bool CanContinueEffects() => isActiveAndEnabled && CanAdvanceEffects()
            && TryResolveLevel(out var level) && TryResolveData(level, out _);

        /// <summary>Player default: actual owned slot. External sources support existing sealed skills.</summary>
        protected virtual bool TryResolveLevel(out int level)
        {
            level = 0;
            if (source != null && source.UsesExternalSkillLevel)
                return source.TryGetSkillLevel(out level);
            if (!TryOwnedSlot(out var slot)) return false;
            level = slot.Level;
            return true;
        }

        private bool TryResolveData(int level, out SkillLevelData data)
        {
            data = null;
            if (source != null && source.UsesExternalSkillLevel)
                return definition != null && definition.IsValid
                    && (source.IsEnemyCaster
                        ? definition.TryGetEnemyLevelData(level, out data)
                        : definition.TryGetLevelData(level, out data));
            return TryOwnedSlot(out var slot) && slot.Level == level
                && slot.Definition.TryGetLevelData(level, out data);
        }

        /// <summary>Damage skills require a positive "damage" value per level; support skills (heal) opt out.</summary>
        protected virtual bool RequiresDamage => true;

        protected abstract void Cast(int level);
        protected virtual void AdvanceEffects(float deltaTime) { }
        protected virtual void ClearEffects() { }

        private bool CanAdvanceEffects() => source != null && source.isActiveAndEnabled
            && (source.UsesExternalSkillLevel || (inventory != null && inventory.isActiveAndEnabled))
            && !source.IsTerminal && source.CanAdvanceEffects;

        private bool TryOwnedSlot(out SkillSlot slot)
        {
            slot = default;
            if (inventory == null || definition == null || !definition.IsValid) return false;
            var index = inventory.FindSlotIndex(definition.Id);
            return inventory.TryGetSlot(index, out slot) && !slot.IsEmpty
                && slot.Definition.TryGetLevelData(slot.Level, out _);
        }

        private void Bind()
        {
            if (subscribedInventory != inventory)
            {
                if (subscribedInventory != null) subscribedInventory.Changed -= OnInventoryChanged;
                subscribedInventory = inventory;
                if (subscribedInventory != null) subscribedInventory.Changed += OnInventoryChanged;
            }
            if (subscribedSource != source)
            {
                if (subscribedSource != null) subscribedSource.ResetRequested -= ResetRuntime;
                subscribedSource = source;
                if (subscribedSource != null) subscribedSource.ResetRequested += ResetRuntime;
            }
        }

        private void OnInventoryChanged()
        {
            if (source != null && source.UsesExternalSkillLevel) return;
            if (!TryOwnedSlot(out _)) ResetRuntime();
        }

        private void Unbind()
        {
            if (subscribedInventory != null) subscribedInventory.Changed -= OnInventoryChanged;
            if (subscribedSource != null) subscribedSource.ResetRequested -= ResetRuntime;
            subscribedInventory = null;
            subscribedSource = null;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
