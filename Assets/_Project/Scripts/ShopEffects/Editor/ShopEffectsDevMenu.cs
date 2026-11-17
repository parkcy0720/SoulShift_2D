using UnityEditor;
using UnityEngine;

namespace SoulShift.ShopEffects.EditorTools
{
    /// <summary>
    /// 개발자용 상점 효과 확인 메뉴. 구매·슬롯(C #414)이 붙기 전에 플레이 모드에서 효과 실행기를 직접 부른다.
    /// 빌드에 포함되지 않는다(Editor 전용).
    /// </summary>
    internal static class ShopEffectsDevMenu
    {
        private const string MeteorMenu = "Tools/SoulShift/Dev/Shop/Cast Meteor (Play Mode)";

        [MenuItem(MeteorMenu)]
        private static void CastMeteor()
        {
            var effect = Object.FindFirstObjectByType<ShopMeteorEffect>();
            if (effect == null)
            {
                effect = new GameObject("ShopMeteorDev").AddComponent<ShopMeteorEffect>();
            }

            if (!effect.Cast())
            {
                Debug.LogWarning("[ShopEffects] 메테오를 시작하지 못했습니다. 정사영 Camera.main이 있는지 확인하세요.");
            }
        }

        [MenuItem(MeteorMenu, true)]
        private static bool CanCastMeteor() => Application.isPlaying;
    }
}
