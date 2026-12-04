using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.UI
{
    /// <summary>
    /// 공용 Scene·Prefab을 바꾸지 않고, GameFlow가 있는 게임 Scene에 웨이브 경고(#681)를 하나 만든다.
    /// 프리팹은 Resources/WaveWarning/WaveWarning(글꼴 연결용)이며 Tools/SoulShift/UI/Build Wave Warning Prefab으로 다시 만든다.
    /// </summary>
    public static class WaveWarningBootstrap
    {
        public const string ResourcePath = "WaveWarning/WaveWarning";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure(scene);

        /// <summary>scene에 GameFlow가 있고 웨이브 경고가 아직 없으면 하나 만든다. 만든(또는 이미 있던) 경고를 돌려준다.</summary>
        public static WaveWarningView Ensure(Scene scene)
        {
            foreach (var existing in Object.FindObjectsByType<WaveWarningView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (existing.gameObject.scene == scene) return existing;

            var hasFlow = false;
            foreach (var flow in Object.FindObjectsByType<GameFlow>(FindObjectsSortMode.None))
                if (flow.gameObject.scene == scene) { hasFlow = true; break; }
            if (!hasFlow) return null;

            var prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null) return null;
            var instance = Object.Instantiate(prefab);
            instance.name = "WaveWarning";
            SceneManager.MoveGameObjectToScene(instance, scene);
            var view = instance.GetComponent<WaveWarningView>();
            view.BindToScene();
            return view;
        }
    }
}
