using System;
using System.Collections.Generic;
using UnityEngine;

namespace SoulShift.Skills
{
    /// <summary>상점 구매 시도 결과. Success가 아니면 코인·보유 수량은 그대로다.</summary>
    public enum ShopPurchaseResult
    {
        Success,
        UnknownProduct,
        NoWallet,
        NotEnoughCoins,

        /// <summary>이미 종류당 최대 보유 수(5)를 들고 있다.</summary>
        HoldLimit,

        /// <summary>숫자키 슬롯 6칸이 모두 차서 새 종류를 받을 수 없다.</summary>
        SlotsFull,

        /// <summary>한 판 최대 구매 횟수에 도달했다(최대 체력 증가 5회).</summary>
        PurchaseLimit,
    }

    /// <summary>숫자키 슬롯 사용 결과. Used일 때만 수량이 줄어든다.</summary>
    public enum ShopUseResult
    {
        Used,
        InvalidSlot,
        EmptySlot,

        /// <summary>이 아이템의 효과 실행기가 아직 등록되지 않았다. 수량은 유지된다.</summary>
        NoEffect,

        /// <summary>효과 실행기가 사용을 막았다(만피 포션, 영혼 상태, 지속 중 쉴드 등). 수량은 유지된다.</summary>
        Rejected,
    }

    /// <summary>숫자키 슬롯 한 칸의 읽기 전용 상태.</summary>
    public readonly struct ShopSlot
    {
        public ShopSlot(string productId, int count)
        {
            ProductId = productId;
            Count = count;
        }

        public string ProductId { get; }
        public int Count { get; }
        public bool IsEmpty => Count <= 0 || string.IsNullOrEmpty(ProductId);
    }

    /// <summary>
    /// 한 판의 상점 구매 상태: 상품 목록·가격(Inspector), 코인 차감 구매, 종류당 최대 5개 보유,
    /// 숫자키 1~6 슬롯 자동 배치, 부활권·최대 체력 증가 집계(01 §18.1, #414).
    /// 이 컴포넌트가 슬롯 풀의 기준이라 환경 공격(#423)도 <see cref="TryGrant"/>로 같은 슬롯을 쓴다.
    /// 효과 실행은 각 상품 담당 시스템이 <see cref="SetUseEffect"/>로 등록한다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShopInventory : MonoBehaviour
    {
        public const int SlotCount = 6;

        [Tooltip("코인 지갑. 비우면 같은 오브젝트의 CoinWallet을 찾는다.")]
        [SerializeField] private CoinWallet wallet;

        [Tooltip("상품 목록·가격. 비우면 01 §18.1 가격표 기본 7종을 쓴다. 부활권 1,000만 확정이고 나머지는 시험값이다.")]
        [SerializeField] private ShopProduct[] products;

        private readonly string[] slotIds = new string[SlotCount];
        private readonly int[] slotCounts = new int[SlotCount];
        private readonly Dictionary<string, int> purchaseCounts = new Dictionary<string, int>();
        private readonly Dictionary<string, Func<bool>> useEffects = new Dictionary<string, Func<bool>>();
        private ShopProduct[] defaultProducts;
        private int tickets;

        /// <summary>슬롯·부활권·최대 체력 증가 수가 실제로 바뀐 뒤 한 번 호출된다. HUD는 이 이벤트로 갱신한다.</summary>
        public event Action Changed;

        /// <summary>구매가 성공한 뒤 호출된다. 최대 체력 증가처럼 즉시 적용 상품은 여기서 받아 적용한다.</summary>
        public event Action<ShopProduct> Purchased;

        public int ResurrectionTickets => tickets;

        /// <summary>쓰는 상품 목록. Inspector가 비어 있으면 기본 7종이다.</summary>
        public IReadOnlyList<ShopProduct> Products
        {
            get
            {
                if (products != null && products.Length > 0) return products;
                return defaultProducts ?? (defaultProducts = ShopProduct.CreateDefaults());
            }
        }

        /// <summary>상점으로 쌓인 최대 체력 증가 합계. 같은 판의 모든 육체에 더한다(A가 최대 HP 계산에 읽는다).</summary>
        public float MaxHealthBonus
        {
            get
            {
                var total = 0f;
                foreach (var product in Products)
                {
                    if (product != null && product.Kind == ShopProductKind.MaxHealthUp)
                    {
                        total += PurchaseCount(product.Id) * product.Amount;
                    }
                }

                return total;
            }
        }

        private CoinWallet Wallet
        {
            get
            {
                if (wallet == null) wallet = GetComponent<CoinWallet>();
                return wallet;
            }
        }

        private void Reset()
        {
            products = ShopProduct.CreateDefaults();
        }

        private void OnValidate()
        {
            if (products == null || products.Length == 0) products = ShopProduct.CreateDefaults();
        }

        /// <summary>코드·테스트에서 지갑을 직접 연결한다.</summary>
        public void Bind(CoinWallet coinWallet)
        {
            wallet = coinWallet;
        }

        public ShopProduct FindProduct(string productId)
        {
            if (string.IsNullOrEmpty(productId)) return null;

            foreach (var product in Products)
            {
                if (product != null && product.Id == productId) return product;
            }

            return null;
        }

        public int PurchaseCount(string productId)
        {
            return productId != null && purchaseCounts.TryGetValue(productId, out var count) ? count : 0;
        }

        /// <summary>슬롯에 든 수량 또는 부활권 보유 수. 없으면 0.</summary>
        public int CountOf(string productId)
        {
            var product = FindProduct(productId);
            if (product != null && product.Kind == ShopProductKind.ResurrectionTicket) return tickets;

            var index = FindSlot(productId);
            return index < 0 ? 0 : slotCounts[index];
        }

        /// <summary>슬롯 번호는 0~5다(키보드 1~6).</summary>
        public ShopSlot GetSlot(int index)
        {
            if (index < 0 || index >= SlotCount || slotCounts[index] <= 0) return new ShopSlot(null, 0);
            return new ShopSlot(slotIds[index], slotCounts[index]);
        }

        /// <summary>상품을 사본다. 제한·코인 부족이면 거부하고 코인을 차감하지 않는다.</summary>
        public ShopPurchaseResult TryPurchase(string productId)
        {
            var product = FindProduct(productId);
            if (product == null) return ShopPurchaseResult.UnknownProduct;

            var coins = Wallet;
            if (coins == null) return ShopPurchaseResult.NoWallet;

            var limit = CheckLimits(product);
            if (limit != ShopPurchaseResult.Success) return limit;

            if (coins.Balance < product.Price || !coins.TrySpend(product.Price))
            {
                return ShopPurchaseResult.NotEnoughCoins;
            }

            Apply(product);
            purchaseCounts[product.Id] = PurchaseCount(product.Id) + 1;
            Changed?.Invoke();
            Purchased?.Invoke(product);
            return ShopPurchaseResult.Success;
        }

        /// <summary>구매 전에 UI가 버튼을 막을 때 쓴다. 코인 부족은 따로 확인한다.</summary>
        public ShopPurchaseResult CheckPurchaseLimits(string productId)
        {
            var product = FindProduct(productId);
            return product == null ? ShopPurchaseResult.UnknownProduct : CheckLimits(product);
        }

        /// <summary>
        /// 코인 없이 슬롯 풀에 아이템을 넣는다(보스 상자 환경 공격 #423). 같은 종류는 같은 슬롯 수량으로 센다.
        /// 한도·빈 슬롯이 없으면 false이고 아무것도 바뀌지 않는다.
        /// </summary>
        public bool TryGrant(string itemId, int maxHold = ShopProduct.DefaultMaxHold)
        {
            if (!CanGrant(itemId, maxHold)) return false;

            AddToSlot(itemId);
            Changed?.Invoke();
            return true;
        }

        public bool CanGrant(string itemId, int maxHold = ShopProduct.DefaultMaxHold)
        {
            if (string.IsNullOrEmpty(itemId)) return false;

            var index = FindSlot(itemId);
            if (index >= 0) return slotCounts[index] < Mathf.Max(1, maxHold);

            return FindEmptySlot() >= 0;
        }

        /// <summary>
        /// 아이템 효과를 등록한다. 효과가 실제로 쓰였으면 true(수량 -1), 막혔으면 false(수량 유지)를 돌려준다.
        /// null이면 등록을 해제한다.
        /// </summary>
        public void SetUseEffect(string itemId, Func<bool> effect)
        {
            if (string.IsNullOrEmpty(itemId)) return;

            if (effect == null) useEffects.Remove(itemId);
            else useEffects[itemId] = effect;
        }

        /// <summary>숫자키 슬롯(0~5)의 아이템을 쓴다. 쓰였을 때만 수량이 줄고, 0이 되면 번호가 비워져 재사용된다.</summary>
        public ShopUseResult TryUseSlot(int index)
        {
            if (index < 0 || index >= SlotCount) return ShopUseResult.InvalidSlot;
            if (slotCounts[index] <= 0) return ShopUseResult.EmptySlot;

            var id = slotIds[index];
            if (!useEffects.TryGetValue(id, out var effect)) return ShopUseResult.NoEffect;

            bool consumed;
            try
            {
                consumed = effect();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                return ShopUseResult.Rejected;
            }

            if (!consumed) return ShopUseResult.Rejected;

            // 효과 안에서 슬롯이 바뀌었을 수 있으므로 같은 아이템이 남아 있을 때만 줄인다.
            if (slotCounts[index] > 0 && slotIds[index] == id)
            {
                slotCounts[index]--;
                if (slotCounts[index] <= 0) slotIds[index] = null;
            }

            Changed?.Invoke();
            return ShopUseResult.Used;
        }

        /// <summary>부활권 1개를 쓴다. 영혼 제한 시간 만료 처리에서 호출한다(A). 없으면 false.</summary>
        public bool TryConsumeResurrectionTicket()
        {
            if (tickets <= 0) return false;

            tickets--;
            Changed?.Invoke();
            return true;
        }

        /// <summary>새 판 시작 때 보유 상품·슬롯·부활권·최대 체력 증가 횟수를 비운다. 효과 등록은 유지한다.</summary>
        public void ResetForNewRun()
        {
            var hadState = tickets > 0 || purchaseCounts.Count > 0;
            for (var i = 0; i < SlotCount; i++)
            {
                hadState |= slotCounts[i] > 0;
                slotIds[i] = null;
                slotCounts[i] = 0;
            }

            tickets = 0;
            purchaseCounts.Clear();
            if (hadState) Changed?.Invoke();
        }

        private ShopPurchaseResult CheckLimits(ShopProduct product)
        {
            if (product.MaxPurchasesPerRun > 0 && PurchaseCount(product.Id) >= product.MaxPurchasesPerRun)
            {
                return ShopPurchaseResult.PurchaseLimit;
            }

            if (product.Kind == ShopProductKind.ResurrectionTicket)
            {
                return tickets >= product.MaxHold ? ShopPurchaseResult.HoldLimit : ShopPurchaseResult.Success;
            }

            if (!product.UsesSlot) return ShopPurchaseResult.Success;

            var index = FindSlot(product.Id);
            if (index >= 0)
            {
                return slotCounts[index] >= product.MaxHold ? ShopPurchaseResult.HoldLimit : ShopPurchaseResult.Success;
            }

            return FindEmptySlot() < 0 ? ShopPurchaseResult.SlotsFull : ShopPurchaseResult.Success;
        }

        private void Apply(ShopProduct product)
        {
            if (product.Kind == ShopProductKind.ResurrectionTicket)
            {
                tickets++;
            }
            else if (product.UsesSlot)
            {
                AddToSlot(product.Id);
            }
            // 최대 체력 증가는 구매 횟수만 센다. 적용은 Purchased를 받는 쪽(A)이 MaxHealthBonus로 한다.
        }

        private void AddToSlot(string itemId)
        {
            var index = FindSlot(itemId);
            if (index < 0)
            {
                // 비어 있는 가장 앞 번호에 놓고 기존 번호는 바꾸지 않는다.
                index = FindEmptySlot();
                slotIds[index] = itemId;
                slotCounts[index] = 0;
            }

            slotCounts[index]++;
        }

        private int FindSlot(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return -1;

            for (var i = 0; i < SlotCount; i++)
            {
                if (slotCounts[i] > 0 && slotIds[i] == itemId) return i;
            }

            return -1;
        }

        private int FindEmptySlot()
        {
            for (var i = 0; i < SlotCount; i++)
            {
                if (slotCounts[i] <= 0) return i;
            }

            return -1;
        }
    }
}
