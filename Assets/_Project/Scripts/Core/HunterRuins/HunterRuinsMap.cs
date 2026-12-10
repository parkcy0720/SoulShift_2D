using System;
using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.HunterMapChange;
using SoulShift.MapEffects;
using SoulShift.MapEffectsIntegration;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.HunterRuins
{
    /// <summary>
    /// 영혼 사냥꾼 마력 유적 맵 어댑터(#551). 켜면 현재 전투 영역(MapBounds.PlayableArea/WorldArea)에 유적 화면과 충돌체를 만들고
    /// 공통 맵 효과 관리자(#547)에 마력 유적 효과(3초마다 문양 여러 개)를 등록·적용한다. 효과의 수명은 관리자가 맡는다:
    /// 다른 맵으로 바뀌거나 새 판·게임 오버·클리어·타이틀로 가면 효과가 제거되고 이 어댑터가 화면·충돌체·남은 문양을 모두 지운다.
    /// 사냥꾼의 맵 선택·30초 전환(#552)은 이 어댑터를 켜고 끄기만 하면 된다. 이 어댑터는 맵을 스스로 고르지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HunterRuinsMap : MonoBehaviour, IHunterMapHandle, IHunterMapRevealable
    {
        [SerializeField] private HunterRuinsArt art;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private PlayerStateController player;
        [SerializeField] private BossDirector bossDirector;
        [Tooltip("비우면 Camera.main. 문양 위치를 뽑을 화면 범위에 쓴다.")]
        [SerializeField] private Camera viewCamera;
        [Header("문양 (#792, 플레이테스트로 조정)")]
        [Tooltip("한 회차에 동시에 만드는 원 개수.")]
        [SerializeField, Min(1)] private int glyphsPerRound = HunterRuinsGlyphRules.GlyphsPerRound;
        [Tooltip("예고 원과 폭발에 입히는 색.")]
        [SerializeField] private Color glyphColor = new Color(200f / 255f, 110f / 255f, 1f, 1f);
        [Tooltip("예고 원 안쪽을 채우는 진하기. 0이면 채우지 않는다.")]
        [SerializeField, Range(0f, 1f)] private float glyphFillAlpha = .32f;

        private MapEffectHost host;
        private HunterRuinsVisuals visuals;
        private HunterManaRuinsEffect effect;
        private System.Random randomOverride;
        private bool subscribed;
        private bool directorSubscribed;

        public MapEffectMap Map => MapEffectMap.ManaRuins;
        public bool IsConfigured => art != null && art.Validate(out _);
        public bool IsActive => visuals != null;
        public int PropCount => visuals != null ? visuals.PropCount : 0;
        public int ColliderCount => visuals != null ? visuals.ColliderCount : 0;
        public HunterRuinsVisuals Visuals => visuals;
        public HunterManaRuinsEffect Effect => effect;

        /// <summary>시험용: 위치 추첨에 쓸 난수 생성기를 지정한다(켜기 전에 호출). 비우면 매번 새 시드를 쓴다.</summary>
        public void SetRandomForTesting(System.Random rng) => randomOverride = rng;

        /// <summary>유적을 켠다. 이미 켜져 있으면 아무 일도 없다. 맵 효과 관리자의 현재 맵은 마력 유적으로 바뀐다(이전 효과는 먼저 제거된다).</summary>
        public void Activate()
        {
            if (visuals != null) return;
            Resolve();
            if (!IsConfigured || mapBounds == null || player == null || host == null)
                throw new InvalidOperationException("Hunter ruins require art, map bounds, player and the map effect host.");
            // 이미 마력 유적이 활성이면 먼저 지워 새 효과가 만들어지게 한다. 화면을 만들기 전에 해야 새 화면이 지워지지 않는다.
            if (host.Manager.Map == MapEffectMap.ManaRuins) host.Manager.ClearMap();
            var reference = mapBounds.GetComponentInChildren<UnityEngine.Tilemaps.TilemapRenderer>();
            var sorting = new HunterRuinsSorting(reference != null ? reference.sharedMaterial : null,
                reference != null ? reference.sortingLayerID : 0, reference != null ? reference.sortingOrder : -100);
            visuals = new HunterRuinsVisuals(transform, mapBounds.WorldArea, mapBounds.PlayableArea, art, sorting);
            host.Manager.Register(MapEffectMap.ManaRuins, () => CreateEffect(sorting));
            host.Manager.MapChanged -= OnMapChanged;
            host.Manager.MapChanged += OnMapChanged;
            subscribed = true;
            host.Manager.SetMap(MapEffectMap.ManaRuins);
        }

        /// <summary>유적을 끈다. 남은 예고·폭발·예약 작업과 화면·충돌체를 모두 지운다. 켜져 있지 않아도 안전하다.</summary>
        public void Deactivate()
        {
            if (host != null && host.Manager.Map == MapEffectMap.ManaRuins) host.Manager.ClearMap();
            Cleanup();
        }

        public Transform RevealRoot => transform;

        /// <summary>#552 확산 연출: 지금 유적 화면의 소유권을 넘긴다. 효과는 Deactivate가 지운다.</summary>
        public HunterMapGhost DetachVisuals()
        {
            if (visuals == null || visuals.Root == null) return null;
            var detached = visuals;
            visuals = null;
            return new HunterMapGhost(detached.Root, detached.Destroy);
        }

        private IMapEffect CreateEffect(HunterRuinsSorting sorting)
        {
            if (visuals == null || player == null) return null;
            var rng = randomOverride ?? new System.Random(unchecked(Environment.TickCount * 397 ^ GetInstanceID()));
            effect = new HunterManaRuinsEffect(transform, player, art, sorting, VisibleRect, () => mapBounds.PlayableArea, rng,
                glyphsPerRound, glyphColor, glyphFillAlpha);
            return effect;
        }

        // 생성 순간의 카메라 화면(월드 사각형). 카메라가 없으면 전투 영역 전체.
        private Rect VisibleRect()
        {
            var cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam == null || !cam.orthographic) return mapBounds.PlayableArea;
            return HunterRuinsGlyphRules.CameraRect(cam.transform.position, cam.orthographicSize, cam.aspect);
        }

        private void OnMapChanged(MapEffectMap map)
        {
            if (map != MapEffectMap.ManaRuins) Cleanup();
        }

        private void Cleanup()
        {
            effect = null;
            visuals?.Destroy();
            visuals = null;
            if (subscribed && host != null) host.Manager.MapChanged -= OnMapChanged;
            subscribed = false;
        }

        private void Resolve()
        {
            if (mapBounds == null) mapBounds = FindFirstObjectByType<MapBounds>();
            if (player == null) player = FindFirstObjectByType<PlayerStateController>();
            if (bossDirector == null) bossDirector = FindFirstObjectByType<BossDirector>();
            host = MapEffectHost.Instance;
            if (bossDirector != null && !directorSubscribed)
            {
                bossDirector.BossDefeated += OnBossDefeated;
                directorSubscribed = true;
            }
        }

        // 최종 보스(사냥꾼)를 처치하면 유적을 끈다.
        private void OnBossDefeated(int index, int coin, int hp)
        {
            if (index == 2) Deactivate();
        }

        private void OnDisable()
        {
            Deactivate();
            if (bossDirector != null && directorSubscribed) bossDirector.BossDefeated -= OnBossDefeated;
            directorSubscribed = false;
        }
    }
}
