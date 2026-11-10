#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using System.Linq;
using NUnit.Framework;
using SoulShift.Enemies;
using SoulShift.Combat;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    public class BossMapThemePlayModeTests
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object obj, string method, params object[] args) => obj.GetType().GetMethods(Instance).First(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(obj, args);
        private static Component Component(Type type) => (Component)Object.FindFirstObjectByType(type);
        private static int Active(Component controller) => (int)controller.GetType().GetProperty("ActiveThemeIndex").GetValue(controller);

        [UnityTest]
        public IEnumerator MainScene_HasOneBossHudAndOneThemeControllerAndNoArrivalSequence()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Assert.That(Object.FindObjectsByType(Find("UI.BossHealthHUD"), FindObjectsSortMode.None).Length, Is.EqualTo(1), "#327: 보스 체력바는 Main에 하나만 있다.");
            Assert.That(Object.FindObjectsByType(Find("Core.BossMapThemeController"), FindObjectsSortMode.None).Length, Is.EqualTo(1), "#327: 맵 테마 컨트롤러는 Main에 하나만 있다.");
            Assert.That(Object.FindObjectsByType(Find("Bosses.BossArrivalSequence"), FindObjectsSortMode.None), Is.Empty,
                "등장 연출(120초 제한·스폰 정지)은 AD-Q05/Q06 합의 전 Main에 두지 않는다.");
            var flow = Component(Find("Core.GameFlow"));
            var director = Component(Find("Bosses.BossDirector"));
            var controller = Component(Find("Core.BossMapThemeController"));
            Call(flow, "StartGame");
            yield return null;
            Call(director, "OnBossTimeReached", 0);
            Assert.That(Active(controller), Is.EqualTo(0), "실제 Main의 보스 생성이 맵 테마와 연결된다.");
            var hud = Component(Find("UI.BossHealthHUD"));
            yield return null;
            Assert.That((bool)hud.GetType().GetProperty("IsVisible").GetValue(hud), Is.True, "보스가 나오면 체력바가 보인다.");
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator MainScene_BossEventsPauseReactivationDefeatAndRestartKeepOriginalMap()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            var flow = Component(Find("Core.GameFlow"));
            var director = Component(Find("Bosses.BossDirector"));
            var map = Component(Find("Core.MapBounds"));
            var ground = map.GetComponentInChildren<Tilemap>();
            var cell = ground.cellBounds.position;
            var originalColor = ground.GetColor(cell);
            var originalFlags = ground.GetTileFlags(cell);
            var originalColliders = map.GetComponentsInChildren<Collider2D>(true).Length;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Map/BossThemes/BossMapThemes.prefab");
            // Main에 이미 배치돼 있으면(#327) 그 인스턴스를 쓴다. 두 개를 두면 서로 맵을 덮어쓴다.
            var placed = Component(Find("Core.BossMapThemeController"));
            var instance = placed != null ? placed.gameObject : Object.Instantiate(prefab);
            var controller = instance.GetComponent(Find("Core.BossMapThemeController"));
            try
            {
                Call(flow, "StartGame");
                yield return null;
                Call(director, "OnBossTimeReached", 0);
                Assert.That(Active(controller), Is.EqualTo(0), "실제 보스 생성 이벤트가 맵과 연결된다.");
                yield return null;
                Call(flow, "Pause");
                var beforePause = ground.GetColor(cell);
                yield return null; yield return null;
                Assert.That(ground.GetColor(cell), Is.EqualTo(beforePause), "일시정지 중 파동도 정지한다.");
                Call(flow, "Resume");
                Call(director, "OnBossTimeReached", 1);
                Assert.That(Active(controller), Is.EqualTo(1));
                instance.SetActive(false);
                Assert.That(ground.GetColor(cell), Is.EqualTo(originalColor));
                instance.SetActive(true);
                Assert.That(Active(controller), Is.EqualTo(1), "재활성화 시 살아 있는 보스를 다시 읽는다.");
                var inspector = Array.Find(Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None), a => a.Definition != null && a.Definition.Id == "boss.mid2");
                Assert.That(inspector, Is.Not.Null);
                inspector.Health.IsInvulnerable = false;
                inspector.Health.TryTakeDamage(new DamageInfo(100000f, instance));
                Assert.That(Active(controller), Is.EqualTo(0), "뒤 보스 처치 후 살아 있는 앞 보스 테마로 복귀한다.");
                Call(controller, "AdvanceTransition", 10f);
                Call(flow, "GameOver");
                Assert.That(Active(controller), Is.EqualTo(-1));
                Assert.That(ground.GetColor(cell), Is.EqualTo(originalColor));
                Assert.That(ground.GetTileFlags(cell), Is.EqualTo(originalFlags));
                Call(flow, "StartGame");
                yield return null;
                Assert.That(Active(controller), Is.EqualTo(-1));
                Assert.That(map.GetComponentsInChildren<Collider2D>(true).Length, Is.EqualTo(originalColliders));
            }
            finally
            {
                if (instance != null) Object.DestroyImmediate(instance);
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
                Time.timeScale = 1f;
            }
        }
    }
}
#endif
