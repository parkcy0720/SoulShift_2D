using SoulShift.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SoulShift.Player
{
    /// <summary>공용 Scene/Prefab을 변경하지 않고 플레이어가 있는 게임 씬에 전용 UI를 한 개 만든다.</summary>
    public static class SoulMonologueBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ensure(SceneManager.GetActiveScene());
        }
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Ensure(scene);
        private static void Ensure(Scene scene)
        {
            foreach (var existing in Object.FindObjectsByType<SoulMonologueController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (existing.gameObject.scene == scene) return;
            // 미리보기 씬에는 게임 UI를 더 만들지 않는다.
            foreach (var preview in Object.FindObjectsByType<SoulMonologueView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (preview.gameObject.scene == scene) return;
            var hasPlayer = false; var hasFlow = false;
            foreach (var player in Object.FindObjectsByType<PlayerStateController>(FindObjectsSortMode.None))
                if (player.gameObject.scene == scene) { hasPlayer = true; break; }
            foreach (var flow in Object.FindObjectsByType<GameFlow>(FindObjectsSortMode.None))
                if (flow.gameObject.scene == scene) { hasFlow = true; break; }
            if (!hasPlayer || !hasFlow) return;
            var prefab = Resources.Load<GameObject>("SoulMonologue/SoulMonologue");
            if (prefab == null) return;
            var instance = Object.Instantiate(prefab);
            instance.name = "SoulMonologue";
            SceneManager.MoveGameObjectToScene(instance, scene);
            instance.GetComponent<SoulMonologueController>().BindToScene();
        }
    }
}
