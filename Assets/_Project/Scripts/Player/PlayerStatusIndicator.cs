using SoulShift.Core;
using SoulShift.MapEffects;
using SoulShift.WardenLava;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 기존 기절·시간제 둔화·밀쳐내기와 v2 공포 떨림·용암 노출을 표시한다.
    /// 게임 상태를 읽기만 하며 발생·해제·면역 판정과 피해 타이머를 변경하지 않는다.
    /// 공포 떨림은 기존 영혼 표시 주변, 용암은 발밑에 표시한다.
    /// 표시 프리팹은 처음 필요할 때 한 번 만들어 자식으로 두고 켜고 끄기만 한다(풀링). 루트 크기가 몸마다 달라도 표시는 같은 월드 크기를 유지한다.
    /// </summary>
    [DefaultExecutionOrder(11010)]
    [RequireComponent(typeof(PlayerStateController), typeof(PlayerStatusEffects), typeof(SpriteRenderer))]
    [DisallowMultipleComponent]
    public sealed class PlayerStatusIndicator : MonoBehaviour
    {
        [Header("표시 프리팹 (Art/CombatFeedback/v1/Prefabs)")]
        [SerializeField] private GameObject stunPrefab;
        [SerializeField] private GameObject slowPrefab;
        [SerializeField] private GameObject knockbackPrefab;

        [Header("공포 묘지 둔화 (v2, 시각 값은 제안)")]
        [SerializeField] private GameObject graveSlowPrefab;
        [Tooltip("기존 머리 위 영혼 중심 기준 추가 위치. 영혼 자체의 모양·위치·색은 바꾸지 않는다.")]
        [SerializeField] private Vector2 graveSlowOffset = Vector2.zero;
        [SerializeField, Min(0.1f)] private float graveSlowScale = 1.05f;
        [SerializeField] private Color graveSlowColor = Color.white;
        [Header("용암 노출 (v2, 발밑 불꽃)")]
        [SerializeField] private GameObject lavaPrefab;
        [Tooltip("플레이어 중심이 아니라 현재 프레임의 발 중심 기준 추가 위치(월드 유닛).")]
        [SerializeField] private Vector2 lavaOffset = Vector2.zero;
        [SerializeField, Min(0.1f)] private float lavaScale = 1.05f;
        [SerializeField] private PlayerSpriteFootAnchors footAnchors;
        [SerializeField] private Color lavaColor = Color.white;
        [Header("용암 발바닥 불 가시성 (#630, 시각 값은 제안)")]
        [Tooltip("lavaScale에 곱하는 배율. 기존 값(1.05)이 작아 안 보인다는 지적이라 키운다. 1이면 예전과 같다.")]
        [SerializeField, Min(1f)] private float lavaScaleBoost = 1.4f;
        [Tooltip("불꽃을 몸보다 더 앞에 그리기 위한 정렬 순서 추가값. 0이면 예전과 같다.")]
        [SerializeField, Min(0)] private int lavaSortingBoost = 4;
        [Tooltip("용암을 벗어난 뒤에도 불꽃을 남기는 시간(초). 0이면 벗어나자마자 숨긴다(예전 동작).")]
        [SerializeField, Min(0f)] private float lavaLingerSeconds = 0f;
        [Tooltip("비우면 활성 용암 맵을 자동으로 찾는다. Scene 연결은 필요 없다.")]
        [SerializeField] private WardenLavaMap lavaMap;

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
        private readonly Marker graveSlow = new Marker();
        private readonly Marker lava = new Marker();
        private PlayerStateController state;
        private PlayerStatusEffects effects;
        private SpriteRenderer mainRenderer;
        private PlayerIdentityVisual identity;
        private int lastKnockbackSerial;
        private float lavaLinger;

        /// <summary>테스트와 점검용: 해당 표시가 지금 켜져 있는지.</summary>
        public bool IsStunShown => stun.Shown;
        public bool IsSlowShown => slow.Shown;
        public bool IsKnockbackShown => knockback.Shown;
        public bool IsGraveSlowShown => graveSlow.Shown;
        public bool IsLavaShown => lava.Shown;

        private void Awake()
        {
            state = GetComponent<PlayerStateController>();
            effects = GetComponent<PlayerStatusEffects>();
            mainRenderer = GetComponent<SpriteRenderer>();
            identity = GetComponent<PlayerIdentityVisual>();
            lastKnockbackSerial = effects.KnockbackSerial;
        }

        private void LateUpdate()
        {
            var flow = GameFlow.Instance;
            bool runEnded = flow != null && (flow.State == GameState.GameOver || flow.State == GameState.Clear);
            // 기존 기절·둔화·밀쳐내기 표시는 원래 조건(육체 상태이고 게임 오버 요청 전) 그대로 둔다.
            // 결과 화면(GameOver·Clear)에서 숨기는 것은 새로 추가한 공포·용암 표시에만 적용한다.
            bool allowed = state.Form == PlayerForm.Body && !state.IsGameOverRequested;
            bool mapEffectsAllowed = allowed && !runEnded;
            bool paused = PlayerPauseRule.IsPresentationPaused();
            var center = transform.position;

            Refresh(stun, stunPrefab, "StatusStun", allowed && effects.IsStunned, center + Vector3.up * stunHeight, 0f, paused);
            Refresh(slow, slowPrefab, "StatusSlow", allowed && effects.IsSlowed, center + Vector3.up * slowHeight, 0f, paused);

            var body = MapImmunity.BodyFromId(state.CurrentBody != null ? state.CurrentBody.Id : null, state.Form == PlayerForm.Soul);
            bool graveSlowed = mapEffectsAllowed && effects.IsMapSlowed && !state.IsShielded &&
                !MapImmunity.IsImmune(MapEffectMap.FearGraveyard, body);
            var soulPosition = center;
            if (identity != null) identity.TryGetSoulMarker(out _, out _, out soulPosition, out _);
            Refresh(graveSlow, graveSlowPrefab, "StatusGraveSlow", graveSlowed,
                soulPosition + (Vector3)graveSlowOffset, 0f, paused, graveSlowScale, graveSlowColor, true);

            if (lavaMap == null || !lavaMap.isActiveAndEnabled) lavaMap = WardenLavaMap.Active;
            bool burning = mapEffectsAllowed && !paused && lavaMap != null && lavaMap.IsExposing(state);
            // 벗어난 뒤 남기는 시간: 면역·쉴드·정지·결과 화면처럼 불꽃을 숨겨야 하는 조건에서는 바로 끈다.
            bool hideNow = !mapEffectsAllowed || paused || lavaMap == null || state.IsShielded || state.IsInvincible;
            if (burning) lavaLinger = lavaLingerSeconds;
            else if (hideNow) lavaLinger = 0f;
            else if (lavaLinger > 0f) lavaLinger -= Time.deltaTime;
            Refresh(lava, lavaPrefab, "StatusLavaBurn", burning || lavaLinger > 0f,
                FeetPosition() + (Vector3)lavaOffset, 0f, paused, lavaScale * lavaScaleBoost, lavaColor, true, lavaSortingBoost);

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

        private void Refresh(Marker marker, GameObject prefab, string childName, bool visible, Vector3 position, float angle, bool paused,
            float size = -1f, Color? tint = null, bool inFront = false, int extraOrder = 0)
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
            float markerScale = size > 0f ? size : scale;
            instance.localScale = new Vector3(markerScale / Mathf.Max(Mathf.Abs(lossy.x), 0.001f),
                markerScale / Mathf.Max(Mathf.Abs(lossy.y), 0.001f), 1f);

            foreach (var renderer in marker.Renderers)
            {
                renderer.sortingLayerID = mainRenderer.sortingLayerID;
                renderer.sortingOrder = mainRenderer.sortingOrder + (inFront ? sortingBehind + extraOrder : -sortingBehind);
                if (tint.HasValue) renderer.color = tint.Value;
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

        private Vector3 FeetPosition()
        {
            if (footAnchors != null && footAnchors.TryGet(mainRenderer.sprite, out var local))
            {
                if (mainRenderer.flipX) local.x = -local.x;
                if (mainRenderer.flipY) local.y = -local.y;
                return mainRenderer.transform.TransformPoint(local);
            }
            // 새 외형을 추가하고 발 기준 데이터를 아직 갱신하지 않은 경우의 표시 전용 대체값.
            var bounds = mainRenderer.bounds;
            return new Vector3(bounds.center.x, bounds.min.y, transform.position.z);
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
            Hide(graveSlow);
            Hide(lava);
        }
    }
}
