using SoulShift.EnvironmentAttacks;
using SoulShift.ShopEffects;
using SoulShift.ShopFreeze;
using SoulShift.Skills;

namespace SoulShift.ShopSlotWiring
{
    /// <summary>환경 공격 지급 결과(#423). 선택창이 "슬롯 6칸 가득"과 "종류당 5개 가득"을 다른 문구로 보여 줄 때 쓴다.</summary>
    public enum EnvironmentGrantResult
    {
        /// <summary>종류가 잘못됐거나 인벤토리가 없다. 0번이라 초기화되지 않은 값(default)이 성공으로 읽히지 않는다.</summary>
        Invalid = 0,
        /// <summary>지급했다(미리 보기에서는 지급할 수 있다).</summary>
        Granted = 1,
        /// <summary>이미 가진 종류가 종류당 최대 수량(5)이다.</summary>
        KindFull = 2,
        /// <summary>아직 안 가진 종류인데 빈 슬롯이 없다.</summary>
        SlotsFull = 3
    }

    /// <summary>
    /// 상점 슬롯 연결 정책(순수). 상품 데이터(ShopProduct)가 효과 수치의 기준이고, 환경 공격(#423)은 같은 슬롯 풀을 "env.*" 키로 쓴다.
    /// </summary>
    public static class ShopSlotWiringRules
    {
        public const string EnvironmentPrefix = "env.";
        public const string BrazierFlameId = "env.brazier_flame";
        public const string WatcherBeamId = "env.watcher_beam";
        public const string SoulRiftId = "env.soul_rift";

        /// <summary>환경 공격 종류를 슬롯 풀 키로 바꾼다. 잘못된 종류면 null.</summary>
        public static string EnvironmentItemId(EnvironmentAttackKind kind)
        {
            switch (kind)
            {
                case EnvironmentAttackKind.BrazierFlame: return BrazierFlameId;
                case EnvironmentAttackKind.WatcherBeam: return WatcherBeamId;
                case EnvironmentAttackKind.SoulRift: return SoulRiftId;
                default: return null;
            }
        }

        /// <summary>
        /// 지급 판정(순수). heldCount는 같은 종류를 가진 수량(없으면 0), hasEmptySlot은 빈 슬롯 유무다.
        /// 같은 종류가 있으면 수량만 보고(가득이면 KindFull), 없으면 빈 슬롯만 본다(없으면 SlotsFull).
        /// </summary>
        public static EnvironmentGrantResult ClassifyGrant(int heldCount, bool hasEmptySlot, int maxHold)
        {
            if (heldCount > 0) return heldCount >= System.Math.Max(1, maxHold) ? EnvironmentGrantResult.KindFull : EnvironmentGrantResult.Granted;
            return hasEmptySlot ? EnvironmentGrantResult.Granted : EnvironmentGrantResult.SlotsFull;
        }

        /// <summary>슬롯 풀 키에서 환경 공격 종류를 읽는다. 환경 공격 키가 아니면 false.</summary>
        public static bool TryParseEnvironmentItemId(string itemId, out EnvironmentAttackKind kind)
        {
            switch (itemId)
            {
                case BrazierFlameId: kind = EnvironmentAttackKind.BrazierFlame; return true;
                case WatcherBeamId: kind = EnvironmentAttackKind.WatcherBeam; return true;
                case SoulRiftId: kind = EnvironmentAttackKind.SoulRift; return true;
                default: kind = default; return false;
            }
        }

        /// <summary>
        /// 메테오 상품의 Amount(폭발 피해)를 실행기 수치로 바꾼다. 개수·간격·반경은 상품 데이터에 없으니 실행기의 현재 값을 유지한다.
        /// 상품이 없거나 메테오가 아니거나 피해가 0 이하면 false(실행기 기본값을 그대로 쓴다).
        /// </summary>
        public static bool TryBuildMeteorSettings(ShopProduct product, int currentCount, float currentInterval, float currentRadius,
            out int count, out float interval, out float radius, out float damage)
        {
            count = currentCount;
            interval = currentInterval;
            radius = currentRadius;
            damage = 0f;
            if (product == null || product.Kind != ShopProductKind.Meteor || !(product.Amount > 0f)) return false;

            damage = product.Amount;
            return ShopMeteorRules.IsValidSettings(count, interval, radius, damage, ShopMeteorRules.DefaultFallSeconds);
        }

        /// <summary>얼리기 상품의 DurationSeconds를 얼림 시간으로 읽는다. 잘못된 값이면 false.</summary>
        public static bool TryGetFreezeSeconds(ShopProduct product, out float seconds)
        {
            seconds = 0f;
            if (product == null || product.Kind != ShopProductKind.Freeze) return false;

            seconds = product.DurationSeconds;
            return ShopFreezeRules.IsValidSeconds(seconds);
        }
    }
}
