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
        public IEnumerator MainScene_HasOneOfEachBossPresentationPart()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            Assert.That(Object.FindObjectsByType(Find("UI.BossHealthHUD"), FindObjectsSortMode.None).Length, Is.EqualTo(1), "#327: 보스 체력바는 Main에 하나만 있다.");
            Assert.That(Object.FindObjectsByType(Find("Core.BossMapThemeController"), FindObjectsSortMode.None).Length, Is.EqualTo(1), "#327: 맵 테마 컨트롤러는 Main에 하나만 있다.");
            Assert.That(Object.FindObjectsByType(Find("Bosses.BossEnvironmentHazardDirector"), FindObjectsSortMode.None).Length, Is.EqualTo(1), "#286: 보스 환경 공격 Director는 Main에 하나만 있다.");
            Assert.That(Object.FindObjectsByType(Find("Bosses.BossArrivalSequence"), FindObjectsSortMode.None).Length, Is.EqualTo(1), "#329: 등장 연출은 Main에 하나만 있다.");
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator MainScene_MidBossHasTwoMinuteLimitAndFinalBossHasNone()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Component(Find("Core.GameFlow"));
            var director = Component(Find("Bosses.BossDirector"));
            var arrival = Component(Find("Bosses.BossArrivalSequence"));
            bool Get(string name) => (bool)arrival.GetType().GetProperty(name).GetValue(arrival);
            var spawner = (Behaviour)Component(Find("Core.SpawnDirector"));
            var collapse = (Behaviour)Component(Find("Player.CollapseSystem"));
            Call(flow, "StartGame");
            yield return null;
            // 화면 밖에 있던 적. 연출 동안 대기했다가 전투가 시작되면 돌아와야 한다.
            var camera = Camera.main;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var offscreen = Object.Instantiate(prefab,
                camera.ViewportToWorldPoint(new Vector3(1.3f, .5f, -camera.transform.position.z)), Quaternion.identity);
            Call(director, "OnBossTimeReached", 0);
            yield return null;
            Assert.That(Get("IsCinematic"), Is.True, "중간 보스 시각에 등장 연출이 시작된다.");
            Assert.That(spawner.enabled || collapse.enabled, Is.False, "등장 연출 동안 생성·붕괴가 멈춘다.");
            Assert.That(offscreen.activeSelf, Is.False, "등장 연출 동안 화면 밖 적은 대기한다.");
            var deadline = Time.realtimeSinceStartup + 40f;
            while (Get("IsCinematic") && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Get("IsCinematic"), Is.False, "연출이 끝나고 전투로 넘어간다.");
            // PR #335 리뷰 P2: 보스가 화면 밖에서 등장하면 연출이 보이지 않는다. 생성된 자리가 카메라 안이어야 한다.
            var boss = Array.Find(Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None),
                a => a.Definition != null && a.Definition.Id.StartsWith("boss.", StringComparison.Ordinal));
            Assert.That(boss, Is.Not.Null, "연출 뒤 보스가 생성된다.");
            var onScreen = camera.WorldToViewportPoint(boss.transform.position);
            Assert.That(onScreen.x, Is.InRange(0f, 1f), "보스가 화면 가로 안에 나타난다.");
            Assert.That(onScreen.y, Is.InRange(0f, 1f), "보스가 화면 세로 안에 나타난다.");
            // 2026-11-12 개정(01 §17): 필드 확장이 끝나면 보스전 중에도 생성·붕괴가 재개되고 화면 밖 적이 돌아온다.
            Assert.That(Get("IsEncounterActive"), Is.True, "아직 보스전 중이다.");
            Assert.That(spawner.enabled && collapse.enabled, Is.True, "전투 시작과 함께 생성·붕괴가 재개된다.");
            Assert.That(offscreen != null && offscreen.activeSelf, Is.True, "화면 밖에서 대기하던 적이 돌아온다.");
            Assert.That(Get("HasTimeLimit"), Is.True, "중간 보스는 제한 시간이 있다.");
            var remaining = (float)arrival.GetType().GetProperty("RemainingSeconds").GetValue(arrival);
            Assert.That(remaining, Is.InRange(100f, 120f), "제한 시간은 120초에서 시작한다.");
            Assert.That(Active(Component(Find("Core.BossMapThemeController"))), Is.EqualTo(0), "연출 뒤 생성된 보스가 맵 테마와 연결된다.");
            var hud = Component(Find("UI.BossHealthHUD"));
            Assert.That((bool)hud.GetType().GetProperty("IsVisible").GetValue(hud), Is.True, "보스전 중 체력바가 보인다.");
            ((Behaviour)arrival).enabled = false; // 정지·생성 복구를 먼저 끝낸 뒤 정리한다.
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
        }

        [UnityTest]
        public IEnumerator MainScene_BossEventsPauseReactivationDefeatAndRestartKeepOriginalMap()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            // 이 테스트는 맵 테마만 본다. 등장 연출(보스 생성 지연)은 끄고 보스가 바로 나오게 한다.
            var arrivalPart = Component(Find("Bosses.BossArrivalSequence"));
            if (arrivalPart != null) ((Behaviour)arrivalPart).enabled = false;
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
