using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 육체가 기절·둔화·밀쳐내기에 걸려 있는 동안 #189의 상태이상 표시 프리팹을 켜고, 풀리면 끈다(FR-P10).
    /// 표시는 PlayerStatusEffects의 IsStunned·IsSlowed·IsKnockedBack 값을 매 프레임 따라가므로 발생·해제·연장이 그대로 반영된다.
    /// 영혼 상태(상태이상 면역)와 게임 오버에서는 표시하지 않고, 영혼 전환·육체 교체·재시작은 PlayerStatusEffects가 상태를 풀어 표시도 사라진다.
    /// 표시 프리팹은 처음 필요할 때 한 번 만들어 자식으로 두고 켜고 끄기만 한다(풀링). 루트 크기가 몸마다 달라도 표시는 같은 월드 크기를 유지한다.
    /// </summary>
    [DefaultExecutionOrder(11000)]
    [RequireComponent(typeof(PlayerStateController), typeof(PlayerStatusEffects), typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class PlayerStatusIndicator : MonoBehaviour
    {
        [Header("표시 프리팹 (Art/CombatFeedback/v1/Prefabs)")]
        [SerializeField] private GameObject stunPrefab;
        [SerializeField] private GameObject slowPrefab;
        [SerializeField] private GameObject knockbackPrefab;

        [Header("위치 (플레이어 중심 기준, 월드 유닛)")]
        [Tooltip("기절 표시 높이. 머리 위 영혼 표시보다 높게 둔다.")]
        [SerializeField] private float stunHeight = 1.9f;
        [Tooltip("둔화 표시 높이. 발 주변이므로 음수.")]
        [SerializeField] private float slowHeight = -0.95f;
        [Tooltip("밀쳐내기 표시를 밀려나는 반대쪽으로 얼마나 물려 둘지.")]
        [SerializeField, Min(0f)] private float knockbackTrailOffset = 0.6f;

        [Header("크기")]
        [Tooltip("표시 프리팹 크기 배율. 1이면 PNG 그대로(64px = 2유닛).")]
        [SerializeField, Min(0.1f)] private float scale = 1f;
        [Tooltip("몸 Sorting Order보다 얼마나 뒤에 그릴지. 몸 외곽선(-1)과 겹치지 않게 2 이상.")]
        [SerializeField, Min(1)] private int sortingBehind = 2;

        private sealed class Marker
        {
            public GameObject Instance;
            public Animator[] Animators;
            public SpriteRenderer[] Renderers;
            public bool Shown;
        }

        private readonly Marker stun = new Marker();
        private readonly Marker slow = new Marker();
        private readonly Marker knockback = new Marker();
        private PlayerStateController state;
        private PlayerStatusEffects effects;
        private SpriteRenderer mainRenderer;
        private int lastKnockbackSerial;

        /// <summary>테스트와 점검용: 해당 표시가 지금 켜져 있는지.</summary>
        public bool IsStunShown => stun.Shown;
        public bool IsSlowShown => slow.Shown;
        public bool IsKnockbackShown => knockback.Shown;

        private void Awake()
        {
            state = GetComponent<PlayerStateController>();
            effects = GetComponent<PlayerStatusEffects>();
            mainRenderer = GetComponent<SpriteRenderer>();
            lastKnockbackSerial = effects.KnockbackSerial;
        }

        private void LateUpdate()
        {
            bool allowed = state.Form == PlayerForm.Body && !state.IsGameOverRequested;
            bool paused = PlayerPauseRule.IsGamePaused();
            var center = transform.position;

            Refresh(stun, stunPrefab, "StatusStun", allowed && effects.IsStunned, center + Vector3.up * stunHeight, 0f, paused);
            Refresh(slow, slowPrefab, "StatusSlow", allowed && effects.IsSlowed, center + Vector3.up * slowHeight, 0f, paused);

            bool knocked = allowed && effects.IsKnockedBack;
            float angle = 0f;
            var position = center;
            if (knocked)
            {
                var direction = effects.KnockbackDirection;
                angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                position = center - (Vector3)(direction * knockbackTrailOffset);
                // 연속으로 밀려나면 처음부터 다시 재생한다.
                if (effects.KnockbackSerial != lastKnockbackSerial && knockback.Shown) Hide(knockback);
            }

            lastKnockbackSerial = effects.KnockbackSerial;
            Refresh(knockback, knockbackPrefab, "StatusKnockback", knocked, position, angle, paused);
        }

        private void Refresh(Marker marker, GameObject prefab, string childName, bool visible, Vector3 position, float angle, bool paused)
        {
            if (!visible)
            {
                if (marker.Shown) Hide(marker);
                return;
            }

            if (prefab == null) return;
            if (marker.Instance == null) Create(marker, prefab, childName);
            if (!marker.Shown)
            {
                marker.Instance.SetActive(true);
                marker.Shown = true;
            }

            var instance = marker.Instance.transform;
            instance.position = position;
            instance.rotation = Quaternion.Euler(0f, 0f, angle);
            // 루트 크기가 몸마다 달라도(암살자 0.85배 등) 표시는 같은 월드 크기와 모양을 유지한다.
            var lossy = transform.lossyScale;
            instance.localScale = new Vector3(scale / Mathf.Max(Mathf.Abs(lossy.x), 0.001f),
                scale / Mathf.Max(Mathf.Abs(lossy.y), 0.001f), 1f);

            foreach (var renderer in marker.Renderers)
            {
                renderer.sortingLayerID = mainRenderer.sortingLayerID;
                renderer.sortingOrder = mainRenderer.sortingOrder - sortingBehind;
            }

            // timeScale 0이면 Animator가 이미 멈추지만, 정지 기준이 timeScale과 다른 테스트 Scene에서도 같이 멈추게 한다.
            foreach (var animator in marker.Animators) animator.speed = paused ? 0f : 1f;
        }

        private void Create(Marker marker, GameObject prefab, string childName)
        {
            marker.Instance = Instantiate(prefab, transform);
            marker.Instance.name = childName;
            marker.Animators = marker.Instance.GetComponentsInChildren<Animator>(true);
            marker.Renderers = marker.Instance.GetComponentsInChildren<SpriteRenderer>(true);
            marker.Instance.SetActive(false);
        }

        private static void Hide(Marker marker)
        {
            if (marker.Instance != null) marker.Instance.SetActive(false);
            marker.Shown = false;
        }

        private void OnDisable()
        {
            Hide(stun);
            Hide(slow);
            Hide(knockback);
        }
    }
}
