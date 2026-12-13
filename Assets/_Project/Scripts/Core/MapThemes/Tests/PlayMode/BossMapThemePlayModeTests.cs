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

        // PR #335 리뷰 P1: 이동이 잠긴 연출 중 적 투사체에 맞아 죽지 않는다. 피해는 육체만 받으므로 육체로 확인한다.
        [UnityTest]
        public IEnumerator MainScene_CinematicProtectsPlayer()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Component(Find("Core.GameFlow"));
            var director = Component(Find("Bosses.BossDirector"));
            var arrival = Component(Find("Bosses.BossArrivalSequence"));
            var player = Component(Find("Player.PlayerStateController"));
            bool Get(string name) => (bool)arrival.GetType().GetProperty(name).GetValue(arrival);
            float Hp() => (float)player.GetType().GetProperty("CurrentHp").GetValue(player);

            try
            {
                Call(flow, "StartGame");
                yield return null;
                var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
                Assert.That(Call(player, "EnterBody", body), Is.EqualTo(true));
                Call(player, "ClearInvincibility");

                // 연출 직전에 플레이어를 향해 날아오는 적 투사체.
                var shot = new GameObject("IncomingEnemyShot").AddComponent<EnemyProjectile2D>();
                shot.transform.position = player.transform.position + Vector3.right * 3f;
                Assert.That(shot.Launch(Vector2.left, 6f, 5f, 0.2f, _ => true), Is.True);
                Assert.That(EnemyProjectile2D.LiveCount, Is.GreaterThanOrEqualTo(1));

                Call(director, "OnBossTimeReached", 0);
                yield return null;
                Assert.That(Get("IsCinematic"), Is.True);
                Assert.That(EnemyProjectile2D.LiveCount, Is.Zero, "연출이 시작되면 날아오던 적 투사체가 사라진다.");
                var hp = Hp();
                Assert.That(Call(player, "TakeDamage", 50f), Is.EqualTo(false), "이동이 잠긴 연출 중에는 피해를 받지 않는다.");
                Assert.That(Hp(), Is.EqualTo(hp));

                var deadline = Time.realtimeSinceStartup + 20f;
                while (Time.realtimeSinceStartup < deadline && Get("IsCinematic")) yield return null;
                Assert.That(Get("IsCinematic"), Is.False, "연출이 끝난다.");
                Assert.That(Hp(), Is.EqualTo(hp), "연출 내내 HP가 유지된다.");
            }
            finally
            {
                // 중간에 실패해도 연출 정지를 먼저 풀고 씬을 정리해 다음 테스트를 오염시키지 않는다.
                if (arrival != null) ((Behaviour)arrival).enabled = false;
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
                Time.timeScale = 1f;
            }
        }

        // PR #335 리뷰 P2: 영혼 시간이 적어 시야가 좁아도(#707 이후 시야 축소는 영혼 붕괴) 연출 중에는 포탈·보스가 가려지지 않는다.
        [UnityTest]
        public IEnumerator MainScene_CinematicShowsPortalAtLowSoulTime()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var flow = Component(Find("Core.GameFlow"));
            var director = Component(Find("Bosses.BossDirector"));
            var arrival = Component(Find("Bosses.BossArrivalSequence"));
            var player = Component(Find("Player.PlayerStateController"));
            var mask = Component(Find("UI.CollapseVisionMask"));
            var camera = Camera.main;
            bool Get(string name) => (bool)arrival.GetType().GetProperty(name).GetValue(arrival);
            float Radius() => (float)mask.GetType().GetProperty("CurrentRadius").GetValue(mask);
            var softness = (float)mask.GetType().GetField("edgeSoftness", Instance).GetValue(mask);

            try
            {
                Call(flow, "StartGame");
                yield return null;
                Assert.That(player.GetType().GetProperty("Form").GetValue(player).ToString(), Is.EqualTo("Soul"));
                // 영혼 6%: 시야가 5.25유닛보다 좁아 4유닛 거리의 보스는 평소라면 어둠 속이다. 테스트 동안 시간이 줄지 않게 멈춘다.
                player.GetType().GetProperty("IsSoulTimerSuspended").SetValue(player, true);
                var limit = (float)player.GetType().GetProperty("SoulTimeLimit").GetValue(player);
                player.GetType().GetField("soulTimeRemaining", Instance).SetValue(player, limit * 0.06f);
                var settle = Time.realtimeSinceStartup + 1f;
                while (Time.realtimeSinceStartup < settle) yield return null;
                Assert.That(Radius(), Is.LessThan(5.25f), "영혼 시간이 적어 시야가 좁다.");

                Call(director, "OnBossTimeReached", 0);
                yield return null;
                Assert.That(Get("IsCinematic"), Is.True);

                // 연출 동안 시야는 화면 전체로 넓어진다(가장 먼 화면 모서리까지 밝다).
                // 반경은 0.35초 보간으로 따라가므로 충분히 기다린 뒤 잰다(경고 단계만 약 3.4초다).
                settle = Time.realtimeSinceStartup + 1.6f;
                while (Time.realtimeSinceStartup < settle && Get("IsCinematic")) yield return null;
                Assert.That(Get("IsCinematic"), Is.True, "확인하는 동안 아직 연출 중이다.");
                var halfHeight = camera.orthographicSize;
                var corner = new Vector2(halfHeight * camera.aspect, halfHeight).magnitude;
                Assert.That(Radius() - softness * 0.5f, Is.GreaterThanOrEqualTo(corner - 0.5f), "연출 중에는 화면 전체가 보인다.");

                // 보스가 나타난 뒤에도 연출 중이면 보스 자리는 밝은 범위 안이다.
                var deadline = Time.realtimeSinceStartup + 20f;
                EnemyLifecycle2D boss = null;
                while (Time.realtimeSinceStartup < deadline && boss == null && Get("IsCinematic"))
                {
                    boss = Array.Find(Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None),
                        a => a.Definition != null && a.Definition.Id.StartsWith("boss.", StringComparison.Ordinal));
                    yield return null;
                }

                Assert.That(boss, Is.Not.Null, "연출 중에 보스가 나타난다.");
                var distance = Vector2.Distance(player.transform.position, boss.transform.position);
                Assert.That(distance, Is.LessThan(Radius() - softness * 0.5f), "포탈·보스 자리가 시야 마스크에 가려지지 않는다.");

                // 전투가 시작되면 시야는 다시 영혼 시간 반경으로 돌아간다.
                while (Time.realtimeSinceStartup < deadline && Get("IsCinematic")) yield return null;
                settle = Time.realtimeSinceStartup + 1.2f;
                while (Time.realtimeSinceStartup < settle) yield return null;
                Assert.That(Radius(), Is.LessThan(5.25f), "전투가 시작되면 영혼 시간 시야로 돌아간다.");
            }
            finally
            {
                // 중간에 실패해도 연출 정지를 먼저 풀고 씬을 정리해 다음 테스트를 오염시키지 않는다.
                if (arrival != null) ((Behaviour)arrival).enabled = false;
                foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
                Time.timeScale = 1f;
            }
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
                Assert.That(Active(controller), Is.EqualTo(0), "#781: 게임 오버 창 뒤에 보스 맵이 그대로 남는다.");
                Call(flow, "StartGame");
                yield return null;
                Assert.That(Active(controller), Is.EqualTo(-1));
                Assert.That(ground.GetColor(cell), Is.EqualTo(originalColor));
                Assert.That(ground.GetTileFlags(cell), Is.EqualTo(originalFlags));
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
