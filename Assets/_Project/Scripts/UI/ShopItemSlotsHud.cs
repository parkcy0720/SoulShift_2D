using SoulShift.Skills;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// HUD 하단 아이템 6칸(Item_1~Item_6, 숫자키 1~6)에 ShopInventory 슬롯을 표시한다(#414).
    /// 읽기만 하고 게임 데이터는 바꾸지 않는다. 아이콘이 없는 상품은 상품의 임시 색 칸으로 보인다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopItemSlotsHud : MonoBehaviour
    {
        [SerializeField] private ShopInventory inventory;

        [Tooltip("Item_1~Item_6 칸을 자식으로 가진 ItemSlots 루트.")]
        [SerializeField] private Transform slotsRoot;

        private Image[] icons;
        private Text[] counts;
        private bool subscribed;

        private void OnEnable()
        {
            CacheSlots();
            Subscribe();
            Refresh();
        }

        private void OnDisable()
        {
            if (subscribed && inventory != null) inventory.Changed -= Refresh;
            subscribed = false;
        }

        /// <summary>코드·테스트에서 연결한다. 켜져 있으면 바로 다시 그린다.</summary>
        public void Bind(ShopInventory shop, Transform root)
        {
            if (subscribed && inventory != null) inventory.Changed -= Refresh;
            subscribed = false;
            inventory = shop;
            slotsRoot = root;
            if (!isActiveAndEnabled) return;

            CacheSlots();
            Subscribe();
            Refresh();
        }

        private void Subscribe()
        {
            if (subscribed || inventory == null) return;

            inventory.Changed += Refresh;
            subscribed = true;
        }

        private void CacheSlots()
        {
            icons = new Image[ShopInventory.SlotCount];
            counts = new Text[ShopInventory.SlotCount];
            if (slotsRoot == null) return;

            for (var i = 0; i < ShopInventory.SlotCount; i++)
            {
                var slot = slotsRoot.Find($"Item_{i + 1}");
                if (slot == null) continue;

                var icon = slot.Find("Icon");
                var count = slot.Find("Count");
                icons[i] = icon != null ? icon.GetComponent<Image>() : null;
                counts[i] = count != null ? count.GetComponent<Text>() : null;
            }
        }

        public void Refresh()
        {
            if (icons == null) return;

            for (var i = 0; i < ShopInventory.SlotCount; i++)
            {
                var slot = inventory != null ? inventory.GetSlot(i) : default;
                var occupied = !slot.IsEmpty;
                var product = occupied ? inventory.FindProduct(slot.ProductId) : null;

                if (icons[i] != null)
                {
                    icons[i].enabled = occupied;
                    if (occupied)
                    {
                        var sprite = product != null ? product.Icon : null;
                        icons[i].sprite = sprite;
                        icons[i].color = sprite != null || product == null ? Color.white : product.PlaceholderTint;
                    }
                }

                if (counts[i] != null)
                {
                    counts[i].text = occupied ? slot.Count.ToString() : string.Empty;
                }
            }
        }
    }
}
