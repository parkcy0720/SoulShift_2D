using UnityEngine;

namespace SoulShift.Skills.Automatic
{
    /// <summary>
    /// Schedules one automatic skill from an owned slot or an external level source. The first cast waits a complete interval;
    /// a long frame emits at most one cast and discards catch-up time. Body changes do
    /// not reset it. A paused source retains cooldown/effects without advancing them.
    /// </summary>
    public abstract class AutoSkillBehaviour : MonoBehaviour
    {
        [SerializeField] private SkillInventory inventory;
        [SerializeField] private AutoSkillSource source;
        [SerializeField] private SkillDefinition definition;
        [SerializeField] private LayerMask targetLayers = ~0;

        private SkillInventory subscribedInventory;
        private AutoSkillSource subscribedSource;
        private float elapsed;
        private bool stepping;
        private bool clearing;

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
            if (!Finite(deltaTime) || deltaTime <= 0f || !CanAdvanceEffects()) return;
            if (!TryRead(level, "interval", out var interval) || interval <= 0f
                || !TryRead(level, "damage", out var damage) || damage <= 0f)
            {
                ResetRuntime();
                return;
            }

            stepping = true;
            var version = RuntimeVersion;
            try
            {
                // Existing effects advance before new casts, so a new projectile is not
                // incorrectly moved by time that preceded its creation.
                AdvanceEffects(deltaTime);
                if (!IsRuntimeCurrent(version) || !source.CanStartNewCast) return;
                elapsed += deltaTime;
                if (elapsed < interval) return;
                elapsed = 0f;
                Cast(level);
                if (source == null || source.IsTerminal) ResetRuntime();
            }
            finally { stepping = false; }
        }

        public void ResetRuntime()
        {
            unchecked { RuntimeVersion++; }
            elapsed = 0f;
            if (clearing) return;
            clearing = true;
            try { ClearEffects(); }
            finally { clearing = false; }
        }

        /// <summary>Player: actual owned definition. External mode: configured shared definition.</summary>
        protected bool TryRead(int level, string key, out float value)
        {
            value = 0f;
            if (!TryResolveData(level, out var data)) return false;
            foreach (var effect in data.Effects)
            {
                if (effect.EffectId != key) continue;
                value = effect.Value;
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
                    && definition.TryGetLevelData(level, out data);
            return TryOwnedSlot(out var slot) && slot.Level == level
                && slot.Definition.TryGetLevelData(level, out data);
        }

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
