using SoulShift.Combat;
using SoulShift.Core;
using UnityEngine;

namespace SoulShift.Player
{
    /// <summary>
    /// 입력 반전(#555)을 새 판 시작·게임 오버·클리어에서 해제한다. 플레이어 오브젝트와 독립이라 빙의·영혼 전환으로는 해제되지 않는다.
    /// (새 판 해제는 PlayerMovement.ResetForNewRun도 한다. 이쪽은 게임 오버·클리어 순간까지 맡는다.)
    /// GameFlow가 생길 때까지 기다렸다가 한 번 구독한다. 씬마다 자동 설치되고 중복 설치되지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInputReversalRunBinding : MonoBehaviour
    {
        private GameFlow subscribed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindFirstObjectByType<PlayerInputReversalRunBinding>() != null) return;
            var go = new GameObject(nameof(PlayerInputReversalRunBinding));
            DontDestroyOnLoad(go);
            go.AddComponent<PlayerInputReversalRunBinding>();
        }

        private void Update()
        {
            var flow = GameFlow.Instance;
            if (flow == subscribed) return;

            Unsubscribe();
            if (flow == null) return;
            subscribed = flow;
            flow.RunResetRequested += OnRunReset;
            flow.StateChanged += OnStateChanged;
        }

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (subscribed == null) return;
            subscribed.RunResetRequested -= OnRunReset;
            subscribed.StateChanged -= OnStateChanged;
            subscribed = null;
        }

        private static void OnRunReset() => PlayerInputReversal.Clear();

        private static void OnStateChanged(GameState from, GameState to)
        {
            if (to == GameState.GameOver || to == GameState.Clear) PlayerInputReversal.Clear();
        }
    }
}
