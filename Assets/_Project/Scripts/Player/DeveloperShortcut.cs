#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#393). 릴리스 빌드에는 컴파일되지 않는다.
using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// QA용 개발자 창(#393)의 단축키 Ctrl + Shift + D 판정을 한 곳에 둔다.
    /// 창(DeveloperWindow)과 이동(PlayerMovement)이 같은 판정을 써야 D가 창 토글과 이동에 동시에 쓰이지 않는다.
    /// 에디터와 개발 빌드에서만 켜지고, 릴리스 빌드에서는 항상 false라 기존 입력과 같다.
    /// </summary>
    public static class DeveloperShortcut
    {
        /// <summary>개발자 기능을 쓸 수 있는 빌드인지. 에디터 또는 Development Build.</summary>
        public static bool IsAvailable => Application.isEditor || Debug.isDebugBuild;

        /// <summary>Ctrl과 Shift를 모두 누르고 있는지(좌우 구분 없음).</summary>
        public static bool AreModifiersHeld(Keyboard keyboard)
        {
            return keyboard != null && keyboard.ctrlKey.isPressed && keyboard.shiftKey.isPressed;
        }

        /// <summary>이번 프레임에 Ctrl + Shift를 누른 채 D를 눌렀는지. 창 토글은 이 순간에만 일어난다.</summary>
        public static bool WasPressedThisFrame(Keyboard keyboard)
        {
            return IsAvailable && keyboard != null && keyboard.dKey.wasPressedThisFrame && AreModifiersHeld(keyboard);
        }

        /// <summary>이번 프레임에 Ctrl + Shift를 누른 채 K를 눌렀는지. 살아 있는 보스를 모두 처치하는 QA 명령이다.</summary>
        public static bool KillBossWasPressedThisFrame(Keyboard keyboard)
        {
            return IsAvailable && keyboard != null && keyboard.kKey.wasPressedThisFrame && AreModifiersHeld(keyboard);
        }
    }
}
#endif
