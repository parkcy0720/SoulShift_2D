using UnityEditor;
using UnityEngine;

namespace SoulShift.ShopFreeze.EditorTools
{
    /// <summary>
    /// 개발자용 상점 얼리기 확인 메뉴. 구매·슬롯(C #414)이 붙기 전에 플레이 모드에서 실행기를 직접 부른다. 빌드에 포함되지 않는다.
    /// </summary>
    internal static class ShopFreezeDevMenu
    {
        private const string FreezeMenu = "Tools/SoulShift/Dev/Shop/Cast Freeze (Play Mode)";

        [MenuItem(FreezeMenu)]
        private static void CastFreeze()
        {
            var effect = Object.FindFirstObjectByType<ShopFreezeEffect>();
            if (effect == null)
            {
                effect = new GameObject("ShopFreezeDev").AddComponent<ShopFreezeEffect>();
            }

            if (!effect.Cast(out var count))
            {
                Debug.LogWarning("[ShopFreeze] 얼리기를 시작하지 못했습니다. 정사영 Camera.main이 있는지 확인하세요.");
                return;
            }

            Debug.Log($"[ShopFreeze] 화면 안 {count}마리를 얼렸습니다.");
        }

        [MenuItem(FreezeMenu, true)]
        private static bool CanCastFreeze() => Application.isPlaying;
    }
}
