using UnityEngine;
using SoulShift.Bosses;
using UnityEngine.SceneManagement;
using SoulShift.HunterMapChange;
using SoulShift.Integration;

namespace SoulShift.Player
{
    /// <summary>공용 Scene/Prefab을 수정하지 않는 A 연출 설치기.</summary>
    public sealed class BossAddedActionBootstrap : MonoBehaviour
    {
        private float nextScan;
        private BossDirector director;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
        }
        private static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (BossAddedActionLibrary.Load() == null) return;
            var go = new GameObject("BossAddedActionPresentation");
            SceneManager.MoveGameObjectToScene(go,scene);
            go.AddComponent<BossAddedActionBootstrap>().Scan();
        }
        private void Update()
        {
            if (Time.unscaledTime < nextScan) return;
            nextScan=Time.unscaledTime+0.5f; Scan();
        }
        private void Spawned(int index,GameObject boss)
        {
            if(boss!=null && boss.GetComponent<BossAddedPatternPresentation>()==null)boss.AddComponent<BossAddedPatternPresentation>();
        }
        private void OnDisable(){if(director!=null)director.BossSpawned-=Spawned;director=null;}
        public void Scan()
        {
            if(director==null){director=FindFirstObjectByType<BossDirector>();if(director!=null)director.BossSpawned+=Spawned;}
            foreach(var controller in FindObjectsByType<BossPatternController>(FindObjectsSortMode.None))
                if(controller.gameObject.scene==gameObject.scene && controller.GetComponent<BossAddedPatternPresentation>()==null)
                    controller.gameObject.AddComponent<BossAddedPatternPresentation>();
            foreach(var controller in FindObjectsByType<HunterMapChangeController>(FindObjectsSortMode.None))
                if(controller.gameObject.scene==gameObject.scene && controller.GetComponent<HunterMapChangePresentation>()==null)
                    controller.gameObject.AddComponent<HunterMapChangePresentation>();
            foreach(var player in FindObjectsByType<PlayerStateController>(FindObjectsSortMode.None))
                if(player.gameObject.scene==gameObject.scene && player.GetComponent<InputReversalPresentation>()==null)
                    player.gameObject.AddComponent<InputReversalPresentation>();
        }
    }
}
