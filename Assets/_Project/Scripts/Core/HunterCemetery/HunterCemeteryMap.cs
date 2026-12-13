using SoulShift.Bosses;
using SoulShift.Core;
using SoulShift.HunterMapChange;
using SoulShift.MapEffects;
using SoulShift.MapEffectsIntegration;
using SoulShift.Player;
using UnityEngine;

namespace SoulShift.HunterCemetery
{
    /// <summary>
    /// 영혼 사냥꾼 공포 묘지 맵 어댑터(#550). 켜면 현재 전투 영역(MapBounds.PlayableArea/WorldArea)에 묘지 화면과 충돌체를 만들고
    /// 공통 맵 효과 관리자(#547)에 공포 묘지 효과를 등록·적용한다. 맵 효과의 수명은 관리자가 맡는다: 다른 맵으로 바뀌거나
    /// 새 판·게임 오버·클리어·타이틀로 가면 효과가 제거되고 이 어댑터가 화면·충돌체·안개를 모두 지운다.
    /// 사냥꾼의 맵 선택·30초 전환(#552)은 이 어댑터를 켜고 끄기만 하면 된다. 이 어댑터는 맵을 스스로 고르지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HunterCemeteryMap : MonoBehaviour, IHunterMapHandle, IHunterMapRevealable
    {
        [SerializeField] private HunterCemeteryArt art;
        [SerializeField] private MapBounds mapBounds;
        [SerializeField] private PlayerStateController player;
        [SerializeField] private BossDirector bossDirector;
        [SerializeField, Range(0f, 1f), Tooltip("#630 공포 묘지에서 플레이어·적 스프라이트에 거는 회색 필터 세기. 0이면 끈다.")] private float grayscaleStrength = 1f;

        [SerializeField, Min(0f), Tooltip("#742 필드 확장·맵 확산 연출이 끝난 뒤 회색이 0에서 전체 세기까지 오르는 시간(초, 실시간). 연출이 없을 때는 쓰지 않고 바로 적용한다. TBD: 확정 전 임시값.")] private float fadeInSeconds = .4f;

        private MapEffectHost host;
        private HunterMapChangeController changeController;
        private bool grayscalePending;   // 확장 연출이 끝나기를 기다리는 중
        private HunterCemeteryVisuals visuals;
        private HunterFearGraveyardEffect effect;
        private FearGrayscaleFilter grayscale;      // 켜져 있는 동안의 필터(꺼져 있으면 null)
        private FearGrayscaleFilter grayscaleSpare;  // 끈 필터를 지우지 않고 재사용한다(Destroy는 프레임 끝이라 같은 프레임 재활성 때 AddComponent가 실패함)
        public FearGrayscaleFilter Grayscale => grayscale;
        /// <summary>#742 회색 필터가 확장 연출이 끝나기를 기다리는 중이면 true(그동안 원래 색).</summary>
        public bool IsGrayscalePending => grayscalePending;
        private bool subscribed;
        private bool directorSubscribed;

        public MapEffectMap Map => MapEffectMap.FearGraveyard;
        public bool IsConfigured => art != null && art.Validate(out _);
        public bool IsActive => visuals != null;
        public int PropCount => visuals != null ? visuals.PropCount : 0;
        public int ColliderCount => visuals != null ? visuals.ColliderCount : 0;
        public bool IsSlowing => effect != null && effect.IsSlowing;
        public HunterCemeteryVisuals Visuals => visuals;

        /// <summary>묘지를 켠다. 이미 켜져 있으면 아무 일도 없다. 맵 효과 관리자의 현재 맵은 공포 묘지로 바뀐다(이전 효과는 먼저 제거된다).</summary>
        public void Activate()
        {
            if (visuals != null) return;
            Resolve();
            if (!IsConfigured || mapBounds == null || player == null || host == null)
                throw new System.InvalidOperationException("Hunter cemetery requires art, map bounds, player and the map effect host.");
            // 이미 공포 묘지가 활성이면(다른 경로로 켜진 경우) 먼저 지워 새 효과가 만들어지게 한다. 화면을 만들기 전에 해야 새 화면이 지워지지 않는다.
            if (host.Manager.Map == MapEffectMap.FearGraveyard) host.Manager.ClearMap();
            var reference = mapBounds.GetComponentInChildren<UnityEngine.Tilemaps.TilemapRenderer>();
            var sorting = new HunterCemeterySorting(reference != null ? reference.sharedMaterial : null,
                reference != null ? reference.sortingLayerID : 0, reference != null ? reference.sortingOrder : -100);
            visuals = new HunterCemeteryVisuals(transform, mapBounds.WorldArea, mapBounds.PlayableArea, art, sorting);
            host.Manager.Register(MapEffectMap.FearGraveyard, CreateEffect);
            host.Manager.MapChanged -= OnMapChanged;
            host.Manager.MapChanged += OnMapChanged;
            subscribed = true;
            host.Manager.SetMap(MapEffectMap.FearGraveyard);
            if (grayscaleStrength > 0f && grayscale == null)
            {
                // #742: 필드 확장·맵 확산 연출 중이면 끝날 때까지 원래 색으로 둔다. 연출이 없으면 기존처럼 바로 켠다.
                if (changeController != null && changeController.IsRevealing) grayscalePending = true;
                else ApplyGrayscale(0f);
            }
        }

        private void ApplyGrayscale(float fadeSeconds)
        {
            grayscalePending = false;
            if (grayscale != null || visuals == null || player == null) return;
            if (grayscaleSpare == null) grayscaleSpare = gameObject.GetComponent<FearGrayscaleFilter>();
            if (grayscaleSpare == null) grayscaleSpare = gameObject.AddComponent<FearGrayscaleFilter>();
            grayscale = grayscaleSpare;
            grayscale.Configure(player, grayscaleStrength);
            if (fadeSeconds > 0f) grayscale.BeginFadeIn(fadeSeconds);
            grayscale.enabled = true;
        }

        // 확장 연출이 끝나면(컨트롤러가 사라진 경우 포함) 짧게 페이드 인하며 회색을 건다. 맵이 꺼지면 Cleanup이 대기를 취소한다.
        private void Update()
        {
            if (grayscalePending && (changeController == null || !changeController.IsRevealing)) ApplyGrayscale(fadeInSeconds);
        }

        /// <summary>묘지를 끈다. 효과(둔화)와 화면·충돌체·안개를 모두 지운다. 켜져 있지 않아도 안전하다.</summary>
        public void Deactivate()
        {
            if (host != null && host.Manager.Map == MapEffectMap.FearGraveyard) host.Manager.ClearMap();
            Cleanup();
        }

        public Transform RevealRoot => transform;

        /// <summary>#552 확산 연출: 지금 묘지 화면의 소유권을 넘긴다. 효과는 Deactivate가 지운다.</summary>
        public HunterMapGhost DetachVisuals()
        {
            if (visuals == null || visuals.Root == null) return null;
            var detached = visuals;
            visuals = null;
            return new HunterMapGhost(detached.Root, detached.Destroy);
        }

        private IMapEffect CreateEffect()
        {
            if (visuals == null || player == null) return null;
            effect = new HunterFearGraveyardEffect(player);
            return effect;
        }

        private void OnMapChanged(MapEffectMap map)
        {
            if (map != MapEffectMap.FearGraveyard) Cleanup();
        }

        private void Cleanup()
        {
            effect = null;
            grayscalePending = false;   // 예약된 회색 적용을 취소한다
            if (grayscale != null) { grayscale.Restore(); grayscale.enabled = false; } // 맵을 나가면 원래 색으로(컴포넌트는 재사용을 위해 남기고 끈다)
            grayscale = null;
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
            if (changeController == null) changeController = FindFirstObjectByType<HunterMapChangeController>();
            host = MapEffectHost.Instance;
            if (bossDirector != null && !directorSubscribed)
            {
                bossDirector.BossDefeated += OnBossDefeated;
                directorSubscribed = true;
            }
        }

        // 최종 보스(사냥꾼)를 처치하면 묘지를 끈다.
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
