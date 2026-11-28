using SoulShift.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Core
{
    /// <summary>
    /// 육체 HP가 0이 되어 영혼으로 돌아가는 순간(#620) 게임 시간을 잠깐 느리게 한다(#625).
    /// 플레이어 담당 코드는 고치지 않고 PlayerStateController.BodyDied만 구독하며, 배율·시간은 GameFlow의 사망 슬로우 값을 쓴다.
    /// 붕괴 0·자발 이탈은 BodyDied가 오지 않으므로 느려지지 않는다.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerStateController))]
    public sealed class BodyDeathSlowMotion : MonoBehaviour
    {
        private PlayerStateController player;

        // 공용 Scene·Player 프리팹을 고치지 않고, 씬이 열릴 때 플레이어에 붙인다(BossDefeatSlowMotion과 같은 방식).
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var state in FindObjectsByType<PlayerStateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (state.gameObject.scene == scene && state.GetComponent<BodyDeathSlowMotion>() == null)
                    state.gameObject.AddComponent<BodyDeathSlowMotion>();
        }

        private void OnEnable()
        {
            player = GetComponent<PlayerStateController>();
            player.BodyDied += OnBodyDied;
        }

        private void OnDisable()
        {
            if (player != null) player.BodyDied -= OnBodyDied;
        }

        private void OnBodyDied()
        {
            if (GameFlow.Instance != null) GameFlow.Instance.RequestDeathSlowMotion();
        }
    }
}
