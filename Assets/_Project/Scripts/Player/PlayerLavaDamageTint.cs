using SoulShift.WardenLava;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>실제 용암 HP 피해 알림마다 캐릭터 그림 위에 짧은 반투명 빨간 필터를 겹친다.</summary>
    [DefaultExecutionOrder(12000)]
    [RequireComponent(typeof(PlayerStateController), typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class PlayerLavaDamageTint : MonoBehaviour
    {
        [SerializeField] private bool tintEnabled = true;
        [SerializeField] private Color tintColor = new Color(1f, 0.06f, 0.04f, 0.65f);
        [SerializeField, Range(.05f, .5f)] private float tintSeconds = .25f;
        [SerializeField] private Material tintMaterial;
        [SerializeField, Min(1)] private int sortingInFront = 10;

        private PlayerStateController state;
        private SpriteRenderer source;
        private SpriteRenderer overlay;
        private WardenLavaMap map;
        private float remaining;

        public bool IsTintShown => overlay != null && overlay.enabled;
        public float CurrentOpacity => IsTintShown ? overlay.color.a : 0f;
        public int FlashCount { get; private set; }

        private void Awake()
        {
            state = GetComponent<PlayerStateController>();
            source = GetComponent<SpriteRenderer>();
        }

        private void OnEnable()
        {
            state.FormChanged += OnFormChanged;
            BindMap();
        }

        private void BindMap()
        {
            if (map != null && map.isActiveAndEnabled) return;
            // 맵이 꺼졌거나 다른 맵으로 바뀌면 옛 구독을 풀고 활성 맵을 다시 찾는다(표시기와 같은 기준).
            if (map != null) { map.PlayerDamagedByLava -= OnLavaDamage; map = null; }
            map = FindFirstObjectByType<WardenLavaMap>();
            if (map != null) map.PlayerDamagedByLava += OnLavaDamage;
        }

        private void OnLavaDamage(PlayerStateController target)
        {
            if (target != state || !tintEnabled || !isActiveAndEnabled || state.Form != PlayerForm.Body ||
                state.IsGameOverRequested || state.IsShielded || PlayerPauseRule.IsGamePaused()) return;
            remaining = tintSeconds;
            FlashCount++;
            Draw();
        }

        private void LateUpdate()
        {
            BindMap();
            if (!tintEnabled || state.Form != PlayerForm.Body || state.IsGameOverRequested ||
                state.IsShielded || PlayerPauseRule.IsGamePaused()) { ClearTint(); return; }
            Draw();
            remaining = Mathf.Max(0f, remaining - Time.deltaTime);
        }

        private void Draw()
        {
            if (remaining <= 0f || !source.enabled || source.sprite == null)
            {
                if (overlay != null) overlay.enabled = false;
                return;
            }
            if (overlay == null)
            {
                overlay = new GameObject("LavaDamageTint").AddComponent<SpriteRenderer>();
                overlay.transform.SetParent(transform, false);
                overlay.sharedMaterial = tintMaterial != null ? tintMaterial : Resources.Load<Material>("CombatImpact/ImpactSilhouette");
                if (overlay.sharedMaterial == null) overlay.sharedMaterial = source.sharedMaterial;
            }
            overlay.sprite = source.sprite;
            overlay.flipX = source.flipX;
            overlay.flipY = source.flipY;
            overlay.maskInteraction = source.maskInteraction;
            overlay.sortingLayerID = source.sortingLayerID;
            overlay.sortingOrder = source.sortingOrder + sortingInFront;
            var color = tintColor;
            color.a *= Mathf.Clamp01(remaining / Mathf.Max(tintSeconds, .001f)) * source.color.a;
            overlay.color = color;
            overlay.enabled = true;
        }

        private void OnFormChanged(PlayerForm _) => ClearTint();

        private void ClearTint()
        {
            remaining = 0f;
            if (overlay != null) overlay.enabled = false;
        }

        private void OnDisable()
        {
            state.FormChanged -= OnFormChanged;
            if (map != null) map.PlayerDamagedByLava -= OnLavaDamage;
            map = null;
            ClearTint();
        }
    }
}
