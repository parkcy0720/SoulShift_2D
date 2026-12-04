using SoulShift.Bosses;
using SoulShift.EnvironmentAttacks;
using SoulShift.ShopSlotWiring;
using SoulShift.Skills;
using UnityEngine;
using Wiring = SoulShift.ShopSlotWiring.ShopSlotWiring;

namespace SoulShift.ChestWiring
{
    /// <summary>
    /// 상자 환경 공격 지급 기본 구현(#690). C(#691)가 다른 구현을 BossChest에 끼우기 전까지 기존 슬롯 지급 경로(#423)를 쓴다.
    /// 인벤토리가 없거나 종류·슬롯이 가득이면 false(상자는 보류되어 E로 다시 열 수 있다).
    /// </summary>
    public sealed class ShopBossChestEnvironmentGrant : IBossChestEnvironmentGrant
    {
        private ShopInventory inventory;

        public ShopBossChestEnvironmentGrant(ShopInventory shop = null) => inventory = shop;

        public bool TryGrant(int environmentAttackId)
        {
            if (inventory == null) inventory = Object.FindFirstObjectByType<ShopInventory>();
            if (inventory == null) return false;
            return Wiring.TryGrantEnvironmentAttack(inventory, (EnvironmentAttackKind)environmentAttackId) == EnvironmentGrantResult.Granted;
        }
    }
}
