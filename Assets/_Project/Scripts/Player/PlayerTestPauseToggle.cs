using UnityEngine;
using UnityEngine.InputSystem;

namespace SoulShift.Player
{
    /// <summary>
    /// 테스트 Scene 전용. P 키로 Time.timeScale을 0/1로 바꿔 일시정지 중 이동·타이머 정지를 확인한다.
    /// 실제 일시정지는 GameFlow(D 담당)가 처리하므로 공용 Scene·Prefab에는 넣지 않는다.
    /// </summary>
    public class PlayerTestPauseToggle : MonoBehaviour
    {
        private void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.pKey.wasPressedThisFrame) return;

            Time.timeScale = Time.timeScale > 0f ? 0f : 1f;
            Debug.Log(Time.timeScale > 0f ? "[Test] Resume" : "[Test] Pause");
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
        }
    }
}
