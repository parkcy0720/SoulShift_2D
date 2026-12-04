using UnityEngine;

namespace SoulShift.Skills
{
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class DropItem : MonoBehaviour
    {
        // Runtime snapshots: editing a definition cannot change an already spawned reward.
        public DropKind Kind { get; private set; }
        public int Amount { get; private set; }
        public bool IsInitialized { get; private set; }
        private bool claimed;
        internal bool IsClaimed => claimed;
        internal ulong Version { get; private set; }

        // Fade-out starts when a potion spawns. DropSystem advances fading potions
        // together, without a per-item Update or an expiry timer for coins.
        private SpriteRenderer spriteRenderer;
        private Animator visualAnimator;
        private Color baseColor = Color.white;
        private float fadeElapsed;
        public bool IsFading { get; private set; }
        internal DropItem Template { get; set; }
        internal bool IsAvailable => IsInitialized && !claimed && isActiveAndEnabled;

        internal bool TryClaim()
        {
            if (!IsAvailable) return false;
            claimed = true;
            return true;
        }

        internal void ReleaseClaim() => claimed = false;
        internal void Retire()
        {
            ClearFade();
            if (visualAnimator != null) visualAnimator.enabled = false;
            claimed = true;
            IsInitialized = false;
        }

        internal void BeginFade()
        {
            if (IsFading || !IsInitialized) return;
            spriteRenderer = spriteRenderer != null ? spriteRenderer : GetComponent<SpriteRenderer>();
            baseColor = spriteRenderer.color;
            fadeElapsed = 0f;
            IsFading = true;
        }

        /// <summary>Linear alpha 1 -> 0 over duration. Returns true once fully transparent.</summary>
        internal bool AdvanceFade(float deltaSeconds, float duration)
        {
            if (!IsFading) return false;
            fadeElapsed += deltaSeconds;
            var t = Mathf.Clamp01(fadeElapsed / duration);
            var color = baseColor;
            color.a = baseColor.a * (1f - t);
            spriteRenderer.color = color;
            return t >= 1f;
        }

        // Restores the original color so a pooled item never reappears transparent.
        private void ClearFade()
        {
            if (!IsFading) return;
            IsFading = false;
            fadeElapsed = 0f;
            if (spriteRenderer != null) spriteRenderer.color = baseColor;
        }

        internal void Initialize(DropDefinition definition)
        {
            ClearFade();
            unchecked { Version++; }
            Kind = definition.Kind;
            Amount = definition.Amount;
            GetComponent<SpriteRenderer>().sprite = definition.Sprite;
            if (definition.VisualAnimator != null && visualAnimator == null)
                visualAnimator = gameObject.AddComponent<Animator>();
            if (visualAnimator != null)
            {
                visualAnimator.runtimeAnimatorController = definition.VisualAnimator;
                visualAnimator.enabled = definition.VisualAnimator != null;
            }
            IsInitialized = true;
            claimed = false;
        }
    }
}
