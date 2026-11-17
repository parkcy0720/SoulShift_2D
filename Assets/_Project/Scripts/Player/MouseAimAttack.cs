using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// 기본 공격을 마우스로 조준하는 시험 모드. 켜면 왼쪽 버튼을 누르는 동안(꾹 누르면 계속) 커서 방향으로 공격하고,
    /// 클릭하지 않을 때는 자동 공격이 나가지 않는다. 끄면 원래 자동 공격이다.
    /// 켜고 끄는 곳은 개발자 창(에디터·개발 빌드)뿐이라 릴리스 빌드에서는 항상 꺼져 있다. 값은 저장하지 않고 새 런에서 꺼진다.
    /// </summary>
    public static class MouseAimAttack
    {
        /// <summary>마우스 조준 모드 사용 여부. 기본 꺼짐.</summary>
        public static bool Enabled { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnLoad() => Enabled = false;

        /// <summary>모드가 켜져 있고 왼쪽 버튼이 눌려 있는지. 누르고 있는 동안 매 프레임 true라 쿨타임마다 반복 공격이 나간다.</summary>
        public static bool IsFiring()
        {
            if (!Enabled) return false;
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.isPressed;
        }

        /// <summary>origin에서 커서까지의 단위 방향. 카메라·마우스가 없거나 커서가 origin과 거의 같으면 false.</summary>
        public static bool TryGetAimDirection(Vector2 origin, out Vector2 direction)
        {
            direction = default;
            var mouse = Mouse.current;
            var camera = Camera.main;
            if (mouse == null || camera == null) return false;

            var screen = mouse.position.ReadValue();
            var world = (Vector2)camera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -camera.transform.position.z));
            var offset = world - origin;
            if (offset.sqrMagnitude < 0.0001f) return false;

            direction = offset.normalized;
            return true;
        }
    }
}
