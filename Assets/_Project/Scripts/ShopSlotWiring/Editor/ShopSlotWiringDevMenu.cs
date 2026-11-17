using SoulShift.EnvironmentAttacks;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;

namespace SoulShift.ShopSlotWiring.EditorTools
{
    /// <summary>
    /// 개발자용 상점 슬롯 확인 메뉴(Editor 전용). 플레이 모드에서 메테오·얼리기를 사고 환경 공격 3종을 지급해
    /// 숫자키 1~6으로 실제 사용 경로(ShopInventory.TryUseSlot)를 확인한다.
    /// </summary>
    internal static class ShopSlotWiringDevMenu
    {
        private const string Menu = "Tools/SoulShift/Dev/Shop/Fill Slots For Wiring Check (Play Mode)";

        [MenuItem(Menu)]
        private static void Fill()
        {
            var shop = Object.FindFirstObjectByType<ShopInventory>();
            if (shop == null)
            {
                Debug.LogWarning("[ShopSlotWiring] ShopInventory가 있는 씬(Main)에서 실행하세요.");
                return;
            }

            ShopSlotWiring.EnsureInstalled();
            var wallet = shop.GetComponent<CoinWallet>();
            if (wallet != null) wallet.TryAdd(1000);

            Debug.Log($"[ShopSlotWiring] 메테오 구매={shop.TryPurchase(ShopProductIds.Meteor)}, 얼리기 구매={shop.TryPurchase(ShopProductIds.Freeze)}");
            foreach (EnvironmentAttackKind kind in System.Enum.GetValues(typeof(EnvironmentAttackKind)))
            {
                Debug.Log($"[ShopSlotWiring] 환경 공격 지급 {kind}={ShopSlotWiring.TryGrantEnvironmentAttack(shop, kind)}");
            }
        }

        [MenuItem(Menu, true)]
        private static bool CanFill() => Application.isPlaying;
    }
}
