using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// 테스트 Scene 전용. 지정한 키를 누르면 지정한 육체로 바로 전환한다.
    /// 기본 테스트 육체(B 키, PlayerTestBodyKeys) 외의 육체를 같은 Scene에서 확인할 때 하나씩 붙인다.
    /// </summary>
    public class PlayerTestBodyHotkey : MonoBehaviour
    {
        [SerializeField] private PlayerStateController player;
        [SerializeField] private BodyDefinition body;
        [SerializeField] private Key key = Key.M;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || player == null || body == null || key == Key.None) return;

            if (keyboard[key].wasPressedThisFrame)
            {
                player.EnterBody(body);
            }
        }
    }
}
