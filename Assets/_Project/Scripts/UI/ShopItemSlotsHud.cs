using System;
using SoulShift.Skills;
using UnityEngine;
using UnityEngine.UI;

namespace SoulShift.UI
{
    /// <summary>
    /// HUD 하단 아이템 6칸(Item_1~Item_6, 숫자키 1~6)에 ShopInventory 슬롯을 표시한다(#414).
    /// 읽기만 하고 게임 데이터는 바꾸지 않는다. 아이콘이 없는 상품은 상품의 임시 색 칸으로 보인다.
    /// 상품 데이터에 없는 슬롯 키(보스 상자 환경 공격 "env.*", #423·#467)는 extraIcons 표에서 아이콘을 찾는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopItemSlotsHud : MonoBehaviour
    {
        [SerializeField] private ShopInventory inventory;

        [Tooltip("Item_1~Item_6 칸을 자식으로 가진 ItemSlots 루트.")]
        [SerializeField] private Transform slotsRoot;

        [Tooltip("상품이 아닌 슬롯 키의 아이콘(예: 보스 상자 환경 공격 env.brazier_flame). 상품 데이터에 있는 키는 상품 아이콘이 우선이다.")]
        [SerializeField] private ExtraSlotIcon[] extraIcons = Array.Empty<ExtraSlotIcon>();

        /// <summary>상품이 아닌 슬롯 키 하나와 그 아이콘.</summary>
        [Serializable]
        public struct ExtraSlotIcon
        {
            public string itemId;
            public Sprite icon;
        }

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
                        // 상품이면 상품 아이콘, 상품이 아니면(env.* 등) 추가 아이콘 표에서 찾는다.
                        var sprite = product != null ? product.Icon : FindExtraIcon(slot.ProductId);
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

        private Sprite FindExtraIcon(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || extraIcons == null) return null;
            foreach (var entry in extraIcons)
            {
                if (entry.itemId == itemId) return entry.icon;
            }

            return null;
        }
    }
}
