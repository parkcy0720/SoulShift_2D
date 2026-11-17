using System;
using UnityEngine;

namespace SoulShift.Skills
{
    /// <summary>인게임 상점 상품 종류(01 §18.1). 효과 실행은 각 상품 담당 시스템이 맡는다(#415~#420).</summary>
    public enum ShopProductKind
    {
        HealthPotion,
        Teleport,
        MaxHealthUp,
        Shield,
        Meteor,
        Freeze,
        ResurrectionTicket,
    }

    /// <summary>상품·슬롯 아이템 식별자. 환경 공격(#423)처럼 슬롯 풀을 같이 쓰는 아이템도 같은 문자열 키를 쓴다.</summary>
    public static class ShopProductIds
    {
        public const string HealthPotion = "shop.health_potion";
        public const string Teleport = "shop.teleport";
        public const string MaxHealthUp = "shop.max_health_up";
        public const string Shield = "shop.shield";
        public const string Meteor = "shop.meteor";
        public const string Freeze = "shop.freeze";
        public const string ResurrectionTicket = "shop.resurrection_ticket";
    }

    /// <summary>
    /// 상점 상품 1종의 가격·보유 한도·효과 수치. ShopInventory의 Inspector 목록에서 조정한다.
    /// 부활권 1,000코인만 확정값이고 나머지는 첫 플레이테스트용 시험값이다(01 §18).
    /// </summary>
    [Serializable]
    public sealed class ShopProduct
    {
        /// <summary>종류당 최대 보유 수(부활권 포함). 01 §18.1.</summary>
        public const int DefaultMaxHold = 5;

        [SerializeField] private string id;
        [SerializeField] private ShopProductKind kind;
        [SerializeField] private string displayName;
        [SerializeField, Min(0), Tooltip("구매 가격(코인). 부활권 1,000만 확정, 나머지는 시험값.")] private int price;
        [SerializeField, Min(1), Tooltip("종류당 최대 보유 수.")] private int maxHold = DefaultMaxHold;
        [SerializeField, Min(0), Tooltip("한 판 최대 구매 횟수. 0이면 제한 없음(보유 한도만 적용). 최대 체력 증가는 5.")] private int maxPurchasesPerRun;
        [SerializeField, Min(0f), Tooltip("효과 수치. 체력 포션 회복량, 순간이동 거리(유닛), 최대 체력 증가량, 메테오 폭발 피해. 효과 실행기가 읽는다.")] private float amount;
        [SerializeField, Min(0f), Tooltip("지속 시간(초). 쉴드·얼리기. 효과 실행기가 읽는다.")] private float durationSeconds;
        [SerializeField, Tooltip("슬롯·상점에 쓰는 아이콘. 비우면 임시 색 칸으로 표시한다.")] private Sprite icon;
        [SerializeField, Tooltip("아이콘이 없을 때 슬롯에 칠하는 임시 색.")] private Color placeholderTint = Color.white;

        public ShopProduct() { }

        public ShopProduct(string id, ShopProductKind kind, string displayName, int price, float amount = 0f,
            float durationSeconds = 0f, int maxPurchasesPerRun = 0, Color? tint = null)
        {
            this.id = id;
            this.kind = kind;
            this.displayName = displayName;
            this.price = price;
            this.amount = amount;
            this.durationSeconds = durationSeconds;
            this.maxPurchasesPerRun = maxPurchasesPerRun;
            placeholderTint = tint ?? Color.white;
        }

        public string Id => id;
        public ShopProductKind Kind => kind;
        public string DisplayName => displayName;
        public int Price => price;
        public int MaxHold => Mathf.Max(1, maxHold);
        public int MaxPurchasesPerRun => Mathf.Max(0, maxPurchasesPerRun);
        public float Amount => amount;
        public float DurationSeconds => durationSeconds;
        public Sprite Icon => icon;
        public Color PlaceholderTint => placeholderTint;

        /// <summary>
        /// 숫자키 슬롯을 차지하는 상품인지. 부활권(자동 발동)과 최대 체력 증가(즉시 적용)는 차지하지 않는다.
        /// </summary>
        public bool UsesSlot => kind != ShopProductKind.ResurrectionTicket && kind != ShopProductKind.MaxHealthUp;

        /// <summary>01 §18.1 가격표 그대로의 기본 7종.</summary>
        public static ShopProduct[] CreateDefaults()
        {
            return new[]
            {
                new ShopProduct(ShopProductIds.HealthPotion, ShopProductKind.HealthPotion, "체력 포션", 50, amount: 30f, tint: new Color(0.9f, 0.25f, 0.3f)),
                new ShopProduct(ShopProductIds.Teleport, ShopProductKind.Teleport, "순간이동", 70, amount: 4f, tint: new Color(0.6f, 0.4f, 0.95f)),
                new ShopProduct(ShopProductIds.MaxHealthUp, ShopProductKind.MaxHealthUp, "최대 체력 증가", 100, amount: 10f, maxPurchasesPerRun: 5, tint: new Color(0.95f, 0.5f, 0.5f)),
                new ShopProduct(ShopProductIds.Shield, ShopProductKind.Shield, "쉴드", 120, durationSeconds: 5f, tint: new Color(0.4f, 0.7f, 1f)),
                new ShopProduct(ShopProductIds.Meteor, ShopProductKind.Meteor, "메테오", 160, amount: 40f, tint: new Color(1f, 0.55f, 0.15f)),
                new ShopProduct(ShopProductIds.Freeze, ShopProductKind.Freeze, "얼리기", 200, durationSeconds: 5f, tint: new Color(0.55f, 0.9f, 1f)),
                new ShopProduct(ShopProductIds.ResurrectionTicket, ShopProductKind.ResurrectionTicket, "부활권", 1000, tint: new Color(1f, 0.9f, 0.4f)),
            };
        }
    }
}
