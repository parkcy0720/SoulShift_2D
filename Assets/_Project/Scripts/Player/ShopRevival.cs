using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 상점 부활권(#420, AD-SH07). 영혼 제한 시간이 끝나면 부활권 1개를 쓰고 게임 오버 대신 복귀한다.
    /// 마지막 빙의 육체가 있으면 그 육체로(체력·붕괴 최대, 기존 빙의 연출 재사용), 없으면 영혼 상태로 시간을 늘린다.
    /// PlayerStateController의 영혼 만료 분기에만 끼어들며 빙의 이벤트·스택은 거치지 않는다(복귀는 스택에 집계하지 않고 스킬 선택창도 열지 않는다).
    /// 육체 HP 0은 영혼으로 돌아가고(#620), 중간 보스 120초 만료는 이 경로를 쓰지 않아 부활권이 소비되지 않는다.
    /// PossessionSystem이 플레이어에 코드로 붙인다. 부활권 보유 수는 ShopInventory가 센다(슬롯 미사용).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController))]
    public sealed class ShopRevival : MonoBehaviour
    {
        [Tooltip("부활권 보유 수를 가진 ShopInventory. 비우면 씬에서 찾는다.")]
        [SerializeField] private ShopInventory shop;

        [Tooltip("빙의 이력이 없을 때 영혼 상태로 늘려 주는 시간(초). 영혼 제한 시간과 같은 30초(2026-11-27, #620).")]
        [SerializeField, Min(1f)] private float soulExtendSeconds = ShopRevivalPolicy.DefaultExtendSeconds;

        private PlayerStateController player;
        private PossessionEffect effect;

        /// <summary>코드·테스트에서 상점을 직접 연결한다.</summary>
        public void Bind(ShopInventory inventory) => shop = inventory;

        private void Awake()
        {
            player = GetComponent<PlayerStateController>();
            effect = GetComponent<PossessionEffect>();
        }

        private void OnEnable() => player.SetSoulExpiryInterceptor(OnSoulExpired);

        private void OnDisable() => player.SetSoulExpiryInterceptor(null);

        private ShopInventory Shop
        {
            get
            {
                if (shop == null) shop = FindFirstObjectByType<ShopInventory>();
                return shop;
            }
        }

        private bool OnSoulExpired()
        {
            var inventory = Shop;
            if (inventory == null) return false;

            var lastBody = player.LastBody;
            var outcome = ShopRevivalPolicy.Decide(inventory.ResurrectionTickets, lastBody != null);
            if (outcome == SoulExpiryOutcome.GameOver) return false;
            if (!inventory.TryConsumeResurrectionTicket()) return false;

            if (outcome == SoulExpiryOutcome.ReturnToLastBody && ReturnToBody(lastBody)) return true;

            // 복귀가 막힌 경우에도 이미 쓴 부활권이 헛되지 않게 영혼 시간을 늘린다.
            var extended = player.ExtendSoulTime(ShopRevivalPolicy.ResolveExtendSeconds(soulExtendSeconds));
            Debug.Log($"{name}: 부활권 사용 — 빙의 이력 없음, 영혼 {soulExtendSeconds:0}초 연장", this);
            return extended;
        }

        private bool ReturnToBody(BodyDefinition body)
        {
            // 빙의와 같은 순서: 연출을 먼저 준비해야 FormChanged 구독자가 전용 연출 여부를 안다.
            var animated = effect != null && effect.WillPlayFor(body);
            if (animated) effect.Begin(body, PossessionKind.FromSoul, transform.position, default);

            if (!player.EnterBody(body))
            {
                if (animated) effect.Cancel();
                return false;
            }

            Debug.Log($"{name}: 부활권 사용 — 마지막 육체 {body.Id}로 복귀", this);
            return true;
        }
    }
}
