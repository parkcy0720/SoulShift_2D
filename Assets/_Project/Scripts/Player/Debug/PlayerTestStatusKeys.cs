using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// 테스트 Scene 전용. 적 스킬이 없어도 육체의 상태이상을 직접 걸어 확인한다.
    /// 1: 기절, 2: 둔화, 3: 밀쳐내기(바라보는 방향의 반대로). 영혼 상태에서는 적용되지 않는 것이 정상이다.
    /// </summary>
    [RequireComponent(typeof(PlayerStatusEffects), typeof(PlayerMovement))]
    public class PlayerTestStatusKeys : MonoBehaviour
    {
        [Header("1: 기절")]
        [SerializeField, Min(0.1f)] private float stunSeconds = 1.5f;

        [Header("2: 둔화")]
        [Tooltip("이동 속도 배율. 0.5면 절반 속도.")]
        [SerializeField, Range(0.05f, 1f)] private float slowMultiplier = 0.5f;
        [SerializeField, Min(0.1f)] private float slowSeconds = 3f;

        [Header("3: 밀쳐내기")]
        [Tooltip("밀려나는 거리(유닛). 1유닛 = 32px.")]
        [SerializeField, Min(0.1f)] private float knockbackDistance = 2f;
        [SerializeField, Min(0.05f)] private float knockbackSeconds = 0.2f;

        private PlayerStatusEffects effects;
        private PlayerMovement movement;

        private void Awake()
        {
            effects = GetComponent<PlayerStatusEffects>();
            movement = GetComponent<PlayerMovement>();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.digit1Key.wasPressedThisFrame)
            {
                Log("Stun", effects.ApplyStun(stunSeconds));
            }

            if (keyboard.digit2Key.wasPressedThisFrame)
            {
                Log("Slow", effects.ApplySlow(slowMultiplier, slowSeconds));
            }

            if (keyboard.digit3Key.wasPressedThisFrame)
            {
                Log("Knockback", effects.ApplyKnockback(-movement.FacingDirection, knockbackDistance, knockbackSeconds));
            }
        }

        private static void Log(string effect, bool applied)
        {
            Debug.Log(applied ? $"[Test] {effect} applied" : $"[Test] {effect} ignored (영혼·무적·게임 오버 중에는 받지 않는다)");
        }
    }
}
