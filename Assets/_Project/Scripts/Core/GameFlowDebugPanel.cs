using UnityEngine;

namespace SoulShift.Core
{
    /// <summary>테스트 Scene 전용. 상태 전이와 시간 정지를 화면에서 확인한다.</summary>
    public class GameFlowDebugPanel : MonoBehaviour
    {
        [SerializeField] private GameFlow gameFlow;

        [Tooltip("패널 위치와 크기(화면 픽셀). HUD 등 다른 UI를 가리지 않게 옮길 때 쓴다.")]
        [SerializeField] private Rect area = new Rect(10, 10, 260, 400);

        [Tooltip("켜면 area.x를 화면 오른쪽 끝에서부터 잰다.")]
        [SerializeField] private bool alignRight;

        private float scaledSeconds;

        private void Update()
        {
            scaledSeconds += Time.deltaTime; // PLAY가 아니면 늘지 않아야 한다.
        }

        private void OnGUI()
        {
            if (gameFlow == null)
            {
                GUILayout.Label("GameFlow 참조가 없습니다.");
                return;
            }

            var rect = area;
            if (alignRight)
            {
                rect.x = Screen.width - area.width - area.x;
            }

            GUILayout.BeginArea(rect);
            GUILayout.Label($"State: {gameFlow.State}");
            GUILayout.Label($"정지 사유: 메뉴={gameFlow.IsPausedFor(PauseReason.Menu)}, 선택={gameFlow.IsPausedFor(PauseReason.Selection)}");
            GUILayout.Label($"timeScale: {Time.timeScale}");
            GUILayout.Label($"게임 시간(scaled): {scaledSeconds:F1}s");
            GUILayout.Label($"실제 시간(unscaled): {Time.unscaledTime:F1}s");
            GUILayout.Space(8);

            if (GUILayout.Button("StartGame (START→PLAY)")) gameFlow.StartGame();
            if (GUILayout.Button("OpenShop (START→SHOP)")) gameFlow.OpenShop();
            if (GUILayout.Button("Pause (PLAY→PAUSE)")) gameFlow.Pause();
            if (GUILayout.Button("Resume (PAUSE→PLAY)")) gameFlow.Resume();

            // 능력 선택 화면이 아직 없어서 선택 사유 정지를 손으로 걸고 푼다.
            if (GUILayout.Button("Selection Pause")) gameFlow.Pause(PauseReason.Selection);
            if (GUILayout.Button("Selection Resume")) gameFlow.Resume(PauseReason.Selection);
            if (GUILayout.Button("BackToStart")) gameFlow.BackToStart();
            if (GUILayout.Button("GameOver (PLAY→GAME_OVER)")) gameFlow.GameOver();
            if (GUILayout.Button("Clear (PLAY→CLEAR)")) gameFlow.Clear();
            GUILayout.Label("ESC: Pause 메뉴 열기·닫기");
            GUILayout.EndArea();
        }
    }
}
