using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 테스트 Scene 전용. 화면 왼쪽 위에 상태와 영혼 남은 시간을 표시한다. 실제 HUD는 D 담당.
    /// </summary>
    public class PlayerSoulTimerDebugLabel : MonoBehaviour
    {
        [SerializeField] private PlayerStateController player;
        private CollapseSystem collapse;
        private PlayerMovement movement;

        private void Awake()
        {
            if (player == null) return;
            player.TryGetComponent(out collapse);
            player.TryGetComponent(out movement);
        }

        private void OnGUI()
        {
            if (player == null) return;

            GUI.Label(new Rect(10, 10, 300, 20), $"Form: {player.Form}");
            GUI.Label(new Rect(10, 30, 300, 20), $"Soul time left: {player.SoulTimeRemaining:0.0}s");
            GUI.Label(new Rect(10, 50, 300, 20), $"timeScale: {Time.timeScale}");
            GUI.Label(new Rect(10, 110, 300, 20), $"Body: {(player.CurrentBody != null ? player.CurrentBody.Id : "-")}  HP: {player.CurrentHp}/{player.MaxHp}");

            if (collapse != null)
            {
                GUI.Label(new Rect(10, 130, 300, 20), $"Collapse: {collapse.Value:0.0}/{collapse.Max}");
            }

            if (movement != null)
            {
                GUI.Label(new Rect(10, 70, 300, 20), $"MoveInput: {movement.MoveInput}");
                GUI.Label(new Rect(10, 90, 300, 20), $"Facing: {movement.FacingDirection}");
            }
        }
    }
}
