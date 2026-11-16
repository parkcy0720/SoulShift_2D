using UnityEngine;

namespace SoulShift.ShopShield
{
    /// <summary>쉴드(#416)의 순수 규칙. 유니티 오브젝트 없이 EditMode에서 검증한다.</summary>
    public static class ShopShieldRules
    {
        /// <summary>상품 데이터에 지속 시간이 없을 때(0 이하·NaN) 쓰는 시험값(초).</summary>
        public const float DefaultDurationSeconds = 5f;

        /// <summary>지속 시간을 정한다. 상품 데이터(DurationSeconds)가 양수면 그것을, 아니면 실행기 설정값을, 그것도 잘못되면 기본값을 쓴다.</summary>
        public static float ResolveDuration(float productSeconds, float configuredSeconds)
        {
            if (productSeconds > 0f && !float.IsInfinity(productSeconds)) return productSeconds;
            if (configuredSeconds > 0f && !float.IsInfinity(configuredSeconds)) return configuredSeconds;
            return DefaultDurationSeconds;
        }

        /// <summary>남은 시간을 deltaTime만큼 줄인다. deltaTime이 0 이하(정지)이거나 NaN이면 그대로다.</summary>
        public static float Tick(float remaining, float deltaTime)
        {
            if (!(deltaTime > 0f)) return remaining;
            return Mathf.Max(0f, remaining - deltaTime);
        }

        /// <summary>쉴드를 새로 켤 수 있는지. 이미 켜져 있으면 다시 쓸 수 없고(아이템 유지) 지속 시간도 늘어나지 않는다.</summary>
        public static bool CanActivate(bool isActive, bool hasHost) => !isActive && hasHost;
    }
}
