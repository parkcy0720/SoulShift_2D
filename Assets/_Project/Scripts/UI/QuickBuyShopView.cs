using System;
using System.Collections.Generic;
using SoulShift.Core;
using SoulShift.Skills;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SoulShift.UI
{
    [Serializable]
    public sealed class QuickBuyProductTile
    {
        public string productId;
        public Button button;
        public Image icon;
        public Sprite fallbackIcon;
        public Text blockedMark;
    }

    /// <summary>하단 빠른 구매 표시. 구매/슬롯 정책과 정지 관리는 기존 시스템에 위임한다.</summary>
    [DisallowMultipleComponent]
    public sealed class QuickBuyShopView : MonoBehaviour
    {
        [SerializeField] private InGameShopController controller;
        [SerializeField] private GameFlow gameFlow;
        [SerializeField] private ShopInventory inventory;
        [SerializeField] private CoinWallet wallet;
        [SerializeField] private RectTransform flyout;
        [SerializeField] private QuickBuyProductTile[] products = Array.Empty<QuickBuyProductTile>();
        [SerializeField] private Button openHandle;
        [SerializeField] private Button buyButton;
        [SerializeField] private Image detailIcon;
        [SerializeField] private Text nameText, kindText, descriptionText, stockText, reasonText, priceText, coinsText, buyText;
        [SerializeField, Min(0)] private float exitDelay = .22f;
        [SerializeField, Min(0)] private float openDuration = .12f;
        private readonly HashSet<int> hoveredAreas = new HashSet<int>();
        private readonly List<UnityEngine.Events.UnityAction> selectionActions = new List<UnityEngine.Events.UnityAction>();
        private string selectedId = ShopProductIds.HealthPotion;
        private string toast = "";
        private float closeAt = float.PositiveInfinity, openedAt;
        private Vector2 restingPosition;
        private bool wasOpen, blockHover, exitedSinceClose;
        private Vector2 pointerAtClose;
        private const int FlyoutArea = 2; // 상품 줄·상세 카드. 닫히면 숨어서 Exit가 오지 않는다.
        private const float PointerMoveThreshold = 2f; // 화면 픽셀. 이만큼 움직이면 사용자가 포인터를 옮긴 것으로 본다.
        private bool CanPurchase => controller != null && controller.IsOpen && gameFlow != null
            && gameFlow.IsPausedFor(PauseReason.Shop) && !gameFlow.IsPausedFor(PauseReason.Menu)
            && !gameFlow.IsPausedFor(PauseReason.Selection);

        private void OnEnable()
        {
            if (inventory != null) inventory.Changed += OnDataChanged;
            if (wallet != null) wallet.Changed += OnDataChanged;
            if (gameFlow != null)
            {
                gameFlow.PauseReasonsChanged += Refresh;
                gameFlow.RunResetRequested += ResetForNewRun;
            }
            if (buyButton != null) buyButton.onClick.AddListener(PurchaseSelected);
            if (openHandle != null) openHandle.onClick.AddListener(Open);
            selectionActions.Clear();
            foreach (var tile in products)
            {
                var id = tile.productId;
                UnityEngine.Events.UnityAction action = () => SelectProduct(id);
                selectionActions.Add(action);
                if (tile.button != null) tile.button.onClick.AddListener(action);
            }
            if (flyout != null) restingPosition = flyout.anchoredPosition;
            Refresh();
        }
        private void OnDisable()
        {
            if (inventory != null) inventory.Changed -= OnDataChanged;
            if (wallet != null) wallet.Changed -= OnDataChanged;
            if (gameFlow != null)
            {
                gameFlow.PauseReasonsChanged -= Refresh;
                gameFlow.RunResetRequested -= ResetForNewRun;
            }
            if (buyButton != null) buyButton.onClick.RemoveListener(PurchaseSelected);
            if (openHandle != null) openHandle.onClick.RemoveListener(Open);
            for (var i = 0; i < products.Length && i < selectionActions.Count; i++)
                if (products[i].button != null) products[i].button.onClick.RemoveListener(selectionActions[i]);
            if (controller != null) controller.Close();
            ResetHover();
            if (flyout != null) { flyout.anchoredPosition = restingPosition; flyout.localScale = Vector3.one; }
            wasOpen = false;
            blockHover = false;
        }
        private void ObserveVisibility()
        {
            var isOpen = controller != null && controller.IsOpen;
            if (isOpen && !wasOpen) { openedAt = Time.unscaledTime; Refresh(); }
            if (!isOpen && wasOpen)
            {
                // 숨겨진 카드 아래의 핸들로 raycast가 넘어가도 자동으로 다시 열지 않는다.
                blockHover = true;
                closeAt = float.PositiveInfinity;
                toast = "";
                // 숨은 상품 줄·카드에는 Exit가 오지 않으므로 그 기록을 지운다(#489 리뷰). 남겨 두면 핸들로 옮겨도 다시 열리지 않았다.
                // 대신 포인터가 움직이거나 영역을 한 번 벗어나기 전까지는 다시 열지 않아, 숨은 카드 아래 핸들로 넘어가는 순간의 재열림은 막는다.
                // 닫힐 때 아무 영역에도 없었으면 이미 벗어난 것으로 본다(바로 다음 호버로 열린다).
                exitedSinceClose = hoveredAreas.Count == 0;
                hoveredAreas.Remove(FlyoutArea);
                pointerAtClose = PointerPosition();
            }
            wasOpen = isOpen;
        }
        private void LateUpdate()
        {
            ObserveVisibility();
            // 같은 프레임 Exit→Enter 전환을 모두 받은 뒤 영역 이탈 여부를 판단한다.
            if (!wasOpen && blockHover && hoveredAreas.Count == 0 && exitedSinceClose) blockHover = false;
            // 닫힌 뒤 포인터를 실제로 옮겼으면 막음을 푼다. 그때 여전히 아이템창·핸들 위라면 호버로 다시 연다.
            if (!wasOpen && blockHover && PointerMovedSinceClose())
            {
                blockHover = false;
                if (hoveredAreas.Count > 0) ReopenKeepingAreas();
            }
        }
        private void Update()
        {
            ObserveVisibility();
            var isOpen = wasOpen;
            if (openHandle != null) openHandle.interactable = controller != null && (isOpen || controller.CanOpenNow);
            if (!isOpen) return;
            if (hoveredAreas.Count == 0 && Time.unscaledTime >= closeAt) { controller.Close(); return; }
            if (flyout != null)
            {
                var t = openDuration <= 0 ? 1 : Mathf.Clamp01((Time.unscaledTime - openedAt) / openDuration);
                t = 1 - Mathf.Pow(1 - t, 3);
                flyout.localScale = Vector3.one * Mathf.Lerp(.96f, 1, t);
                flyout.anchoredPosition = restingPosition + new Vector2(0, Mathf.Lerp(-4, 0, t));
            }
        }
        private void ResetForNewRun()
        {
            ResetHover();
            blockHover = false;
            wasOpen = false;
            selectedId = ShopProductIds.HealthPotion;
            toast = "";
            Refresh();
        }
        private void ResetHover() { hoveredAreas.Clear(); closeAt = float.PositiveInfinity; }
        public void Open()
        {
            if (!isActiveAndEnabled || controller == null) return;
            // 지금 열 수 없으면(메뉴 정지, 보스·빙의 연출 등) 영역 기록을 건드리지 않는다.
            if (!controller.IsOpen && controller.CanOpenNow)
            {
                // 지난번에 열려 있던 동안 Exit를 받지 못한 영역(닫히며 비활성화 등)이 남아 있으면
                // 새로 연 뒤 자동 닫힘이 막히므로, 닫힌 상태에서 새로 열 때 이전 기록을 비운다.
                // 닫는 순간에 비우면 숨은 카드 아래 핸들로 넘어가는 Enter를 막는 blockHover가 바로 풀려 다시 열린다.
                hoveredAreas.Clear();
                if (controller.Open() && EventSystem.current != null)
                {
                    // 마우스로 여는 하단 상점이라 버튼을 미리 선택하지 않는다. 상점이 고른 닫기 버튼이
                    // 열린 직후 Space·Enter에 눌려 바로 닫히지 않게 한다(ESC·×·영역 이탈로 닫는다).
                    EventSystem.current.SetSelectedGameObject(null);
                }
            }
            if (controller.IsOpen) blockHover = false;
            closeAt = float.PositiveInfinity;
            ObserveVisibility();
            Refresh();
        }
        public void EnterArea(int area)
        {
            if (!isActiveAndEnabled) return;
            ObserveVisibility();
            // Open이 이전 기록을 비울 수 있으므로 지금 들어온 영역은 그 뒤에 더한다.
            if (!blockHover) Open();
            hoveredAreas.Add(area);
        }
        public void ExitArea(int area)
        {
            hoveredAreas.Remove(area);
            if (blockHover) exitedSinceClose = true;
            if (hoveredAreas.Count == 0) closeAt = Time.unscaledTime + exitDelay;
        }
        // Open은 닫힌 상태에서 이전 영역 기록을 비우므로, 지금 올라가 있는 영역은 다시 더한다.
        private void ReopenKeepingAreas()
        {
            var current = new List<int>(hoveredAreas);
            Open();
            foreach (var area in current) hoveredAreas.Add(area);
        }
        private static Vector2 PointerPosition() => Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
        private bool PointerMovedSinceClose() =>
            Mouse.current != null && (PointerPosition() - pointerAtClose).sqrMagnitude > PointerMoveThreshold * PointerMoveThreshold;
        public void SelectProduct(string id)
        {
            if (inventory == null || inventory.FindProduct(id) == null) return;
            selectedId = id;
            toast = "";
            Refresh();
        }
        public void PurchaseSelected()
        {
            if (!CanPurchase || inventory == null) return;
            var result = inventory.TryPurchase(selectedId);
            toast = result == ShopPurchaseResult.Success ? "구매 완료" : ResultMessage(result, inventory.FindProduct(selectedId));
            Refresh();
        }
        private void OnDataChanged() { toast = ""; Refresh(); }
        private ShopPurchaseResult Availability(ShopProduct product)
        {
            if (product == null || inventory == null) return ShopPurchaseResult.UnknownProduct;
            if (wallet == null) return ShopPurchaseResult.NoWallet;
            var limit = inventory.CheckPurchaseLimits(product.Id);
            return limit != ShopPurchaseResult.Success ? limit : wallet.Balance < product.Price
                ? ShopPurchaseResult.NotEnoughCoins : ShopPurchaseResult.Success;
        }
        private void Refresh()
        {
            var product = inventory != null ? inventory.FindProduct(selectedId) : null;
            var result = Availability(product);
            if (coinsText != null) coinsText.text = "보유 코인 " + (wallet != null ? wallet.Balance.ToString("N0") : "—");
            if (nameText != null) nameText.text = product != null ? product.DisplayName : "상품을 불러오는 중";
            if (kindText != null) kindText.text = product == null ? "" : product.UsesSlot ? "슬롯 보관" : product.Kind == ShopProductKind.MaxHealthUp ? "즉시 적용" : "자동 발동";
            if (descriptionText != null) descriptionText.text = Description(product);
            if (stockText != null) stockText.text = product == null ? "" : product.Kind == ShopProductKind.MaxHealthUp
                ? $"구매 {inventory.PurchaseCount(selectedId)} / {product.MaxPurchasesPerRun}회 · 최대 체력 +{inventory.PurchaseCount(selectedId) * product.Amount:0.#}"
                : $"보유 {inventory.CountOf(selectedId)} / {product.MaxHold}개";
            if (reasonText != null)
            {
                reasonText.text = result == ShopPurchaseResult.Success ? toast : ResultMessage(result, product);
                reasonText.color = result == ShopPurchaseResult.Success ? new Color(.65f,.9f,.77f) : new Color(.97f,.62f,.56f);
            }
            if (priceText != null) priceText.text = product != null ? product.Price.ToString("N0") : "—";
            if (buyButton != null) buyButton.interactable = CanPurchase && result == ShopPurchaseResult.Success;
            if (buyText != null) buyText.text = result == ShopPurchaseResult.Success ? "구매" : result == ShopPurchaseResult.NotEnoughCoins ? "코인 부족" : "구매 불가";
            Sprite selectedIcon = null;
            foreach (var tile in products)
            {
                var p = inventory != null ? inventory.FindProduct(tile.productId) : null;
                var selected = selectedId == tile.productId;
                if (tile.icon != null)
                {
                    tile.icon.sprite = p != null && p.Icon != null ? p.Icon : tile.fallbackIcon;
                    tile.icon.color = tile.icon.sprite != null ? Color.white : p != null ? p.PlaceholderTint : Color.gray;
                    tile.icon.transform.localScale = Vector3.one * (selected ? 1.13f : 1);
                    if (selected) selectedIcon = tile.icon.sprite;
                }
                if (tile.button != null)
                {
                    tile.button.interactable = CanPurchase;
                    if (tile.button.targetGraphic != null) tile.button.targetGraphic.color = selected ? new Color(.78f,.82f,.88f) : new Color(.45f,.48f,.54f);
                }
                if (tile.blockedMark != null) tile.blockedMark.enabled = Availability(p) != ShopPurchaseResult.Success;
            }
            if (detailIcon != null) { detailIcon.sprite = selectedIcon; detailIcon.color = selectedIcon != null ? Color.white : product != null ? product.PlaceholderTint : Color.gray; }
        }
        private static string ResultMessage(ShopPurchaseResult result, ShopProduct product)
        {
            switch(result)
            {
                case ShopPurchaseResult.Success: return "";
                case ShopPurchaseResult.NotEnoughCoins: return "코인이 부족합니다.";
                case ShopPurchaseResult.HoldLimit: return "최대 보유 수에 도달했습니다.";
                case ShopPurchaseResult.SlotsFull: return "아이템 슬롯이 가득 찼습니다.";
                // 횟수는 상품 데이터(MaxPurchasesPerRun)를 따른다. 값이 바뀌어도 문구가 어긋나지 않게 한다.
                case ShopPurchaseResult.PurchaseLimit:
                    return product != null ? $"{product.DisplayName} {product.MaxPurchasesPerRun}회 구매 완료" : "구매 한도에 도달했습니다.";
                case ShopPurchaseResult.NoWallet: return "구매를 준비 중입니다.";
                default: return "상품을 구매할 수 없습니다.";
            }
        }
        private static string Description(ShopProduct p)
        {
            if (p == null) return "";
            switch(p.Kind)
            {
                case ShopProductKind.HealthPotion: return $"육체의 체력을 {p.Amount:0.#} 회복합니다.\n영혼 상태에서는 사용할 수 없습니다.";
                case ShopProductKind.Teleport: return $"바라보는 방향으로 {p.Amount:0.#}만큼 이동합니다.\n장애물을 통과하지 않습니다.";
                case ShopProductKind.MaxHealthUp: return $"모든 육체의 최대 체력 +{p.Amount:0.#}.\n이번 플레이 동안 즉시 적용됩니다.";
                case ShopProductKind.Shield: return $"{p.DurationSeconds:0.#}초 동안 피해와 상태 이상을 막습니다.\n슬롯에 보관 후 숫자키로 사용합니다.";
                case ShopProductKind.Meteor: return $"범위 안의 적에게 {p.Amount:0.#} 피해를 줍니다.\n슬롯에 보관 후 숫자키로 사용합니다.";
                case ShopProductKind.Freeze: return $"주변 적을 {p.DurationSeconds:0.#}초 동안 얼립니다.\n슬롯에 보관 후 숫자키로 사용합니다.";
                default: return "영혼의 제한 시간이 끝나면 자동 사용.\n육체의 체력이 0일 때는 발동하지 않습니다.";
            }
        }
    }
}
