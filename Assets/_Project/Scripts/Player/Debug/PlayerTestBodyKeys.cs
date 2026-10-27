using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// 테스트 Scene 전용. 시체·적이 없어도 육체 전환과 피해를 확인한다.
    /// B: 지정한 육체로 전환, G: 두 번째 육체로 전환, H: 세 번째 육체로 전환, K: 피해 주기. 실제 빙의는 E 키·시체 선택 작업에서 구현한다.
    /// </summary>
    public class PlayerTestBodyKeys : MonoBehaviour
    {
        [SerializeField] private PlayerStateController player;
        [SerializeField] private BodyDefinition testBody;

        [Tooltip("G 키로 전환할 두 번째 육체. 비워 두면 G 키를 무시한다.")]
        [SerializeField] private BodyDefinition alternateTestBody;

        [Tooltip("H 키로 전환할 세 번째 육체. 비워 두면 H 키를 무시한다.")]
        [SerializeField] private BodyDefinition thirdTestBody;

        [SerializeField, Min(0f)] private float testDamage = 10f;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || player == null) return;

            if (keyboard.bKey.wasPressedThisFrame)
            {
                player.EnterBody(testBody);
            }

            if (keyboard.gKey.wasPressedThisFrame && alternateTestBody != null)
            {
                player.EnterBody(alternateTestBody);
            }

            if (keyboard.hKey.wasPressedThisFrame && thirdTestBody != null)
            {
                player.EnterBody(thirdTestBody);
            }

            if (keyboard.kKey.wasPressedThisFrame)
            {
                bool applied = player.TakeDamage(testDamage);
                Debug.Log(applied ? $"[Test] Damage {testDamage}" : "[Test] Damage ignored");
            }
        }
    }
}
