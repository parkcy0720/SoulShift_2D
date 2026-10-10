using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// 테스트 Scene 전용. 시체·적이 없어도 육체 전환과 피해를 확인한다.
    /// B: 지정한 육체로 전환, K: 피해 주기. 실제 빙의는 E 키·시체 선택 작업에서 구현한다.
    /// </summary>
    public class PlayerTestBodyKeys : MonoBehaviour
    {
        [SerializeField] private PlayerStateController player;
        [SerializeField] private BodyDefinition testBody;
        [SerializeField, Min(0f)] private float testDamage = 10f;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || player == null) return;

            if (keyboard.bKey.wasPressedThisFrame)
            {
                player.EnterBody(testBody);
            }

            if (keyboard.kKey.wasPressedThisFrame)
            {
                bool applied = player.TakeDamage(testDamage);
                Debug.Log(applied ? $"[Test] Damage {testDamage}" : "[Test] Damage ignored");
            }
        }
    }
}
