#if UNITY_EDITOR || DEVELOPMENT_BUILD
// QA용 개발자 기능(#393). 릴리스 빌드에는 컴파일되지 않는다.
using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player.DeveloperMode
{
    /// <summary>
    /// 공용 Scene을 고치지 않고 개발자 창을 띄우기 위한 자동 생성기(#393).
    /// 에디터·개발 빌드에서 GameFlow와 플레이어가 있는 Scene이 열리면 Resources/DeveloperWindow 프리팹을 한 개 만든다.
    /// 릴리스 빌드와 batch 모드(자동 테스트)에서는 만들지 않는다. 창은 그 Scene에 속해 Scene과 함께 사라진다.
    /// </summary>
    public static class DeveloperWindowBootstrap
    {
        public const string ResourcePath = "DeveloperWindow";

        private static bool warnedMissingPrefab;

        // 도메인 리로드를 끈 에디터 설정에서도 이전 플레이의 구독이 남지 않게 한다.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            warnedMissingPrefab = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!DeveloperShortcut.IsAvailable || Application.isBatchMode) return;

            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            TrySpawn();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TrySpawn();

        /// <summary>조건이 맞으면 창을 만들고 반환한다. 이미 있거나 조건이 맞지 않으면 기존 창 또는 null.</summary>
        public static DeveloperWindow TrySpawn()
        {
            if (DeveloperWindow.Instance != null) return DeveloperWindow.Instance;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            var player = Object.FindFirstObjectByType<PlayerStateController>();
            if (flow == null || player == null) return null;

            var prefab = Resources.Load<DeveloperWindow>(ResourcePath);
            if (prefab == null)
            {
                if (!warnedMissingPrefab)
                    Debug.LogWarning($"[DeveloperWindow] Resources/{ResourcePath} 프리팹이 없습니다. " +
                                     "메뉴 SoulShift/Player/Build Developer Window Prefab으로 만드세요.");
                warnedMissingPrefab = true;
                return null;
            }

            var window = Object.Instantiate(prefab);
            window.name = "DeveloperWindow";
            // 플레이어와 같은 Scene에 둬서 Scene을 내릴 때 함께 정리되게 한다.
            if (window.gameObject.scene != flow.gameObject.scene)
                SceneManager.MoveGameObjectToScene(window.gameObject, flow.gameObject.scene);
            return window;
        }
    }
}
#endif
