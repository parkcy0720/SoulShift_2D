using SoulShift.Skills;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 상점(C의 <see cref="ShopInventory"/>)과 플레이어 상태를 잇는다(#419·#415).
    /// 상점의 최대 체력 증가 합계를 <see cref="PlayerStateController.SetShopMaxHpBonus"/>로 넘기고,
    /// 체력 포션 사용 효과를 <see cref="ShopInventory.SetUseEffect"/>로 등록한다.
    /// 상점 수치(구매 횟수·가격·효과량)는 ShopInventory가 관리하고 이 컴포넌트는 읽기만 한다.
    /// 상점이 나중에 생길 수 있어 찾을 때까지 가끔 다시 찾는다. 상점 쪽 Scene·Prefab은 수정하지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerShopLink : MonoBehaviour
    {
        // 상점 상품 데이터가 없을 때 쓰는 값. 기획서 §18.1 시험값(체력 포션 +30).
        private const float FallbackPotionHeal = 30f;
        private const float SearchInterval = 0.5f;

        private PlayerStateController player;
        private ShopInventory shop;
        private float nextSearchTime;

        private void Awake() => player = GetComponent<PlayerStateController>();

        private void Update()
        {
            if (shop != null || Time.unscaledTime < nextSearchTime) return;

            nextSearchTime = Time.unscaledTime + SearchInterval;
            var found = FindFirstObjectByType<ShopInventory>();
            if (found != null) Bind(found);
        }

        private void OnDestroy() => Unbind();

        /// <summary>상점을 연결한다. 이미 연결돼 있으면 먼저 해제한다. 시험·씬 구성 코드에서 직접 호출할 수 있다.</summary>
        public void Bind(ShopInventory inventory)
        {
            Unbind();
            if (inventory == null) return;

            if (player == null) player = GetComponent<PlayerStateController>();
            shop = inventory;
            shop.Changed += SyncMaxHpBonus;
            shop.SetUseEffect(ShopProductIds.HealthPotion, UseHealthPotion);
            SyncMaxHpBonus();
        }

        private void Unbind()
        {
            if (shop == null) return;

            shop.Changed -= SyncMaxHpBonus;
            shop.SetUseEffect(ShopProductIds.HealthPotion, null);
            shop = null;
        }

        /// <summary>상점의 최대 체력 증가 합계를 플레이어에 반영한다. 구매·새 판 초기화 때 Changed로 호출된다.</summary>
        private void SyncMaxHpBonus()
        {
            if (player != null && shop != null) player.SetShopMaxHpBonus(shop.MaxHealthBonus);
        }

        /// <summary>
        /// 체력 포션 사용. 회복되면 true(수량 -1), 만피·영혼·정지 중이면 false(수량 유지).
        /// 판정은 <see cref="PlayerStateController.Heal"/>이 한다.
        /// </summary>
        private bool UseHealthPotion()
        {
            if (player == null) player = GetComponent<PlayerStateController>();
            if (player == null) return false;

            var product = shop != null ? shop.FindProduct(ShopProductIds.HealthPotion) : null;
            var amount = product != null ? product.Amount : FallbackPotionHeal;
            return player.Heal(amount);
        }
    }
}
