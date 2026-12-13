#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 영혼 감찰관 감시안 소환(#355, 제안, 팀 합의 대기)을 실제 Boss_Mid2·Player 프리팹으로 확인한다.
    /// BossPatternController·BossWatcherEyesPattern·BossProjectileLauncher·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 시간은 짧게 줄인 값으로 돌리고, 눈알 위치는 시드를 고정한다.
    /// </summary>
    public sealed class BossWatcherEyesPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Mid2.asset";
        private const string PatternTelegraphName = "BossPatternTelegraph";
        private const string HazardTelegraphName = "BossHazardTelegraph";
        private const string EyeName = "BossWatcherEye";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<Object> assets = new List<Object>();
        private GameObject player;
        private Type flowType;
        private Component flow;

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
            public Component Module;
            public Component Launcher;
            public readonly List<BossPatternKind> Started = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Activated = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var leftover in TelegraphsNamed(PatternTelegraphName).Concat(TelegraphsNamed(HazardTelegraphName)).Concat(TelegraphsNamed(EyeName))) Object.Destroy(leftover);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            foreach (var asset in assets) if (asset != null) Object.DestroyImmediate(asset);
            assets.Clear();
            if (player != null) Object.Destroy(player);
            player = null;
            flow = null;
            EnemyProjectile2D.DestroyAll();
        }

        // ---- 도우미 ----

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        private static Component Find(GameObject target, string typeName) =>
            target.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == typeName);

        private static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
        }

        private static object Get(object target, string member)
        {
            var type = target.GetType();
            var property = type.GetProperty(member, Any);
            return property != null ? property.GetValue(target) : type.GetField(member, Any).GetValue(target);
        }

        private static GameObject[] TelegraphsNamed(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == name).Select(t => t.gameObject).ToArray();

        private static GameObject[] LiveEyes() => TelegraphsNamed(EyeName).Where(t => t.activeInHierarchy).ToArray();

        private GameObject CreatePlayer(Vector2 position, bool bodyForm = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            if (bodyForm)
            {
                var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
                var state = PlayerState();
                Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
                // 큰 피해로 게임 오버가 걸리지 않게 HP를 크게 잡고 감소량만 본다.
                state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            }

            return player;
        }

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        private Boss SpawnBoss(Vector2 position, Transform target, float cooldown = 0.2f, int eyeCount = 3, int maxEyes = 6, float charge = 0.4f,
            int volleys = 2, float interval = 0.4f, float linger = 0.3f, float shotSpeed = 7f, float shotLifetime = 3f, int seed = 12345, bool isolate = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(instance);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);

            if (isolate)
            {
                foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
                {
                    if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
                }
            }

            var boss = new Boss
            {
                Object = instance,
                Lifecycle = lifecycle,
                Controller = Find(instance, "BossPatternController"),
                Module = Find(instance, "BossWatcherEyesPattern"),
                Launcher = Find(instance, "BossProjectileLauncher")
            };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Mid2에 BossPatternController가 있어야 한다");
            Assert.That(boss.Module, Is.Not.Null, "Boss_Mid2에 BossWatcherEyesPattern이 있어야 한다");
            Assert.That(boss.Launcher, Is.Not.Null, "Boss_Mid2에 BossProjectileLauncher가 있어야 한다");
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.WatcherEyes });
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Module, "eyeCount", eyeCount);
            Set(boss.Module, "maxConcurrentEyes", maxEyes);
            Set(boss.Module, "chargeSeconds", charge);
            Set(boss.Module, "volleyCount", volleys);
            Set(boss.Module, "volleyIntervalSeconds", interval);
            Set(boss.Module, "lingerSeconds", linger);
            Set(boss.Module, "shotSpeed", shotSpeed);
            Set(boss.Module, "shotLifetime", shotLifetime);
            Set(boss.Module, "placementSeed", seed);
            // 값은 Awake에서 모듈·스케줄러로 옮겨지므로 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            Action<BossPatternKind> started = kind => boss.Started.Add(kind);
            Action<BossPatternKind> activated = kind => boss.Activated.Add(kind);
            Action<BossPatternKind> finished = kind => boss.Finished.Add(kind);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, started);
            boss.Controller.GetType().GetEvent("PatternActivated").AddEventHandler(boss.Controller, activated);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, finished);
            return boss;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout, string message)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: " + message);
                yield return null;
            }
        }

        private static void StopTicking(Boss boss) => ((Behaviour)boss.Controller).enabled = false;

        // 컨트롤러를 끄면 OnDisable이 모듈·탄을 정리하므로, 정상 종료 뒤 탄을 보려는 테스트는 stopped 플래그로만 멈춘다.
        private static void Freeze(Boss boss) => Set(boss.Controller, "stopped", true);

        private static string Step(Boss boss) => Get(boss.Module, "Step").ToString();

        private static int Eyes(Boss boss) => (int)Get(boss.Module, "EyeCount");

        private static int Shots(Boss boss) => (int)Get(boss.Module, "ShotsFired");

        private static int Volleys(Boss boss) => (int)Get(boss.Module, "VolleysFired");

        private static int Live(Boss boss) => (int)Get(boss.Launcher, "Count");

        private static int ExtraTelegraphs(Boss boss) => (int)Get(boss.Controller, "ExtraTelegraphCount");

        private IEnumerator CreateFlow()
        {
            flowType = FindType("SoulShift.Core.GameFlow");
            foreach (var stale in Object.FindObjectsByType(flowType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(((Component)stale).gameObject);
            }

            var go = new GameObject("GameFlow");
            spawned.Add(go);
            flow = go.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
        }

        private static float ExpectedShot() =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * 0.6f;

        // ---- 구조 ----

        [Test]
        public void InspectorBossPrefab_HasEyesModuleAndLauncher_WithProjectileAndEyeTelegraphWired()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, "BossWatcherEyesPattern"), Is.Not.Null);
            var launcher = Find(prefab, "BossProjectileLauncher");
            Assert.That(launcher, Is.Not.Null);
            Assert.That(Get(launcher, "projectilePrefab"), Is.Not.Null, "투사체 프리팹이 연결돼 있다");
            Assert.That(Get(Find(prefab, "BossWatcherEyesPattern"), "eyeTelegraphPrefab"), Is.Not.Null, "눈알 충전 예고 프리팹이 연결돼 있다");

            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            Assert.That(order.Take(4).ToArray(), Is.EqualTo(new[] { BossPatternKind.TrackingBeam, BossPatternKind.WatcherEyes, BossPatternKind.HomingBarrage, BossPatternKind.Teleport }),
                "감찰관 순서: 추적 광선 → 감시안 → 유도탄 → 순간이동(임시, 팀 합의 대기)");
        }

        [Test]
        public void EyesModuleAndLauncher_AreOnlyOnTheInspectorBoss()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(Find(prefab, "BossWatcherEyesPattern"), Is.Null, path);
                Assert.That(Find(prefab, "BossProjectileLauncher"), Is.Null, path);
            }
        }

        [Test]
        public void KindNumber_IsExplicitInTheInspectorRange()
        {
            Assert.That((int)BossPatternKind.WatcherEyes, Is.EqualTo(301));
        }

        // ---- 설치 → 충전(예고) → 발사 → 정리 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_AppearWithATelegraphEach_ThenShootPerEyePerVolley_ThenAllDisappear()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => Eyes(boss) > 0, 3f, "눈알 설치");
            Assert.That(Eyes(boss), Is.EqualTo(3), "지정한 수만큼 설치된다");
            Assert.That(LiveEyes().Length, Is.EqualTo(3));
            Assert.That(ExtraTelegraphs(boss), Is.EqualTo(3), "눈알마다 충전 예고가 하나씩 뜬다");
            Assert.That(Shots(boss), Is.Zero, "충전 중에는 쏘지 않는다");
            var eyePositions = (List<Vector2>)boss.Module.GetType().GetMethod("EyePositions").Invoke(boss.Module, null);
            foreach (var position in eyePositions)
            {
                Assert.That(Vector2.Distance(position, new Vector2(6f, 0f)), Is.InRange(3.99f, 8.01f), "플레이어 둘레에 놓인다");
            }

            var sawShots = false;
            var maxEyes = 0;
            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                maxEyes = Mathf.Max(maxEyes, Eyes(boss));
                if (Live(boss) > 0) sawShots = true;
                yield return null;
            }

            Assert.That(sawShots, Is.True, "탄이 실제로 날아간다");
            Assert.That(maxEyes, Is.EqualTo(3));
            Assert.That(Volleys(boss), Is.EqualTo(2));
            Assert.That(Shots(boss), Is.EqualTo(6), "눈알 3 × 발사 2회");
            Assert.That(Eyes(boss), Is.Zero, "끝나면 눈알이 남지 않는다");
            Assert.That(LiveEyes(), Is.Empty);
            Assert.That(ExtraTelegraphs(boss), Is.Zero, "끝나면 예고가 남지 않는다");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.WatcherEyes }));
            Assert.That(boss.Activated, Is.EqualTo(new[] { BossPatternKind.WatcherEyes }));
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_AreNotEnemies_NoLifecycleNoColliderNoHealth()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform);
            var enemiesBefore = Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None).Length;

            yield return WaitUntil(() => Eyes(boss) == 3, 3f, "눈알 설치");

            Assert.That(Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None).Length, Is.EqualTo(enemiesBefore),
                "눈알은 적이 아니라서 일반 적 처치 수·드롭·아군 전환 대상이 늘지 않는다");
            foreach (var eye in LiveEyes())
            {
                Assert.That(eye.GetComponent<EnemyLifecycle2D>(), Is.Null);
                Assert.That(eye.GetComponent<EnemyHealth>(), Is.Null);
                Assert.That(eye.GetComponentInChildren<Collider2D>(true), Is.Null, "충돌체가 없어 스킬·공격의 대상이 아니다");
            }

            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_NeverExceedTheConcurrentCap()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, eyeCount: 8, maxEyes: 3);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
            var maxSeen = 0;

            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                maxSeen = Mathf.Max(maxSeen, LiveEyes().Length);
                yield return null;
            }

            Assert.That(maxSeen, Is.EqualTo(3), "설치 수 8을 요청해도 상한 3을 넘지 않는다");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Eyes_RepeatedPatterns_DoNotLeakEyesOrTelegraphs()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, cooldown: 0.1f);
            var maxSeen = 0;

            var end = Time.realtimeSinceStartup + 20f;
            while (boss.Finished.Count < 3)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                maxSeen = Mathf.Max(maxSeen, LiveEyes().Length);
                yield return null;
            }

            Assert.That(maxSeen, Is.LessThanOrEqualTo(3), "패턴이 반복돼도 동시에 3개를 넘지 않는다");
            Assert.That(Volleys(boss), Is.GreaterThanOrEqualTo(2));
            yield return null;
            StopTicking(boss);
            if (Step(boss) == "Idle")
            {
                Assert.That(LiveEyes(), Is.Empty);
                Assert.That(ExtraTelegraphs(boss), Is.Zero);
            }
        }

        // ---- 피해 ----

        private List<GameObject> CaptureDamageSources()
        {
            var sources = new List<GameObject>();
            var state = PlayerState();
            state.GetType().GetEvent("Damaged").AddEventHandler(state,
                (Action<SoulShift.Combat.PlayerDamageResult>)(result => sources.Add(result.Source)));
            return sources;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_Damage_CarriesTheBossAsAttacker()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var sources = CaptureDamageSources();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");
            yield return WaitUntil(() => Live(boss) == 0, 6f, "탄이 모두 맞거나 사라진다");

            Assert.That(sources.Count, Is.GreaterThan(0), "피해가 들어갔다");
            Assert.That(sources, Is.All.EqualTo(boss.Object), "피해의 공격자는 보스다(#381)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_DamagePlayerOncePerShot_AndVanishOnHit()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");
            yield return WaitUntil(() => Live(boss) == 0, 6f, "탄이 모두 맞거나 사라진다");

            Assert.That(Shots(boss), Is.EqualTo(6));
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedShot() * 6f).Within(0.05f), "가만히 있으면 탄마다 피해 1회(공격력 × 0.6)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_AreNotFiredWhileCharging_NoDamageBeforeTheFirstVolley()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, charge: 0.8f);

            yield return WaitUntil(() => Eyes(boss) == 3, 3f, "눈알 설치");
            yield return new WaitForSeconds(0.5f);

            Assert.That(Step(boss), Is.EqualTo("Charge"));
            Assert.That(Shots(boss), Is.Zero);
            Assert.That(PlayerHp(), Is.EqualTo(before), "충전(예고) 중에는 피해가 없다");
            StopTicking(boss);
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_Pause_FreezesChargeAndShots_ThenResumes()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, charge: 0.6f);

            yield return WaitUntil(() => Eyes(boss) == 3, 3f, "눈알 설치");
            yield return new WaitForSeconds(0.2f);
            Time.timeScale = 0f;
            yield return null;
            var shots = Shots(boss);
            var eyes = Eyes(boss);
            yield return new WaitForSecondsRealtime(1.0f);

            Assert.That(Shots(boss), Is.EqualTo(shots), "정지 중에는 충전 시간이 흐르지 않아 쏘지 않는다");
            Assert.That(Step(boss), Is.EqualTo("Charge"));
            Assert.That(Eyes(boss), Is.EqualTo(eyes));
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "재개 후 끝까지 진행");
            Assert.That(Shots(boss), Is.EqualTo(6));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_Death_DuringCharge_RemovesEyesAndTelegraphs()
        {
            CreatePlayer(new Vector2(6f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, charge: 1.0f);
            var lifecycle = boss.Lifecycle;
            var module = boss.Module;

            yield return WaitUntil(() => Eyes(boss) == 3 && ExtraTelegraphs(boss) == 3, 3f, "눈알과 예고");
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            yield return null;

            Assert.That(LiveEyes(), Is.Empty, "사망 시 눈알 제거");
            Assert.That(TelegraphsNamed(PatternTelegraphName).Any(t => t.activeInHierarchy), Is.False, "사망 시 예고 제거");
            Assert.That((int)Get(module, "EyeCount"), Is.Zero);
            yield return new WaitForSeconds(1.5f);
            Assert.That((int)Get(module, "ShotsFired"), Is.Zero, "죽은 보스의 눈알은 쏘지 않는다");
            Assert.That(boss.Finished, Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_Death_WhileShotsAreFlying_RemovesTheShotsToo()
        {
            CreatePlayer(new Vector2(40f, 0f)); // 먼 곳: 탄이 날아가는 동안 맞지 않는다
            var boss = SpawnBoss(Vector2.zero, player.transform, charge: 0.3f, shotSpeed: 1f, shotLifetime: 10f);
            var lifecycle = boss.Lifecycle;
            var launcher = boss.Launcher;

            yield return WaitUntil(() => Shots(boss) >= 3, 4f, "첫 발사");
            Assert.That((int)Get(launcher, "Count"), Is.GreaterThan(0));
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That((int)Get(launcher, "Count"), Is.Zero, "사망 시 날아가던 탄도 지운다");
            Assert.That(EnemyProjectile2D.LiveCount, Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_NormalFinish_LeavesFlyingShotsUntilTheirLifetime_ButNoEyes()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, charge: 0.3f, volleys: 1, linger: 0.1f, shotSpeed: 1f, shotLifetime: 10f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");

            Assert.That(LiveEyes(), Is.Empty, "정상 종료에서도 눈알은 남지 않는다");
            Assert.That(Live(boss), Is.GreaterThan(0), "날아가던 탄은 수명까지 남는다(피할 수 있어야 한다)");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            Assert.That(Live(boss), Is.Zero, "그 뒤 보스가 죽으면 지운다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_GameOverAndRunReset_RemovesEyesAndShots_AndRestartsCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, charge: 0.3f, shotSpeed: 1f, shotLifetime: 10f);
            yield return WaitUntil(() => Shots(boss) >= 3, 4f, "첫 발사");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(LiveEyes(), Is.Empty, "게임 오버 때 눈알이 남지 않는다");
            Assert.That(Live(boss), Is.Zero, "게임 오버 때 탄이 남지 않는다");
            Assert.That(ExtraTelegraphs(boss), Is.Zero);

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(LiveEyes(), Is.Empty);
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_ComponentDisabled_RemovesEyesAndShots()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, charge: 0.3f, shotSpeed: 1f, shotLifetime: 10f);
            yield return WaitUntil(() => Shots(boss) >= 3, 4f, "첫 발사");

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            Assert.That(LiveEyes(), Is.Empty);
            Assert.That(Live(boss), Is.Zero);
            Assert.That(ExtraTelegraphs(boss), Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_WhileEntrancePlays_DoNotStart_ThenStartAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, cooldown: 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.4f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(LiveEyes(), Is.Empty);

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            StopTicking(boss);
        }

        // ---- 영혼 상태 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_SoulForm_ShowsEyesAndShootsButTakesNoDamage()
        {
            CreatePlayer(new Vector2(6f, 0f), bodyForm: false);
            var state = PlayerState();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
            var sawEyes = false;

            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                if (LiveEyes().Length > 0) sawEyes = true;
                yield return null;
            }

            yield return WaitUntil(() => Live(boss) == 0, 6f, "탄이 사라진다");
            Assert.That(sawEyes, Is.True, "영혼일 때도 눈알과 예고 연출은 그대로 진행된다");
            Assert.That(Shots(boss), Is.EqualTo(6));
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
        }

        // ---- 기본 공격·환경 공격과 함께 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_WithBasicAttackEnabled_StillCompletesAndBossChasesAgain()
        {
            CreatePlayer(new Vector2(2f, 0f)); // 기본 공격 사거리(2.65) 안
            var boss = SpawnBoss(Vector2.zero, player.transform, isolate: false);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "기본 공격이 켜져 있어도 패턴이 끝까지 간다");

            Assert.That(Volleys(boss), Is.EqualTo(2));
            Assert.That(boss.Lifecycle.Brain.enabled, Is.True, "패턴이 끝나면 추적·기본 공격이 다시 켜진다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_RunTogetherWithEnvironmentHazard_WithoutInterference()
        {
            var origin = new Vector2(500f, 500f);
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(400f, 400f, 200f, 200f), new Rect(410f, 410f, 180f, 180f) });

            CreatePlayer(origin + new Vector2(6f, 0f));
            var boss = SpawnBoss(origin, player.transform);

            var settings = ScriptableObject.CreateInstance<BossHazardSettings>();
            settings.Configure(0, "test", BossHazardKind.Circle, 0.3f, 0.6f, 1, 0.5f, 1.5f, 0.1f, 1.5f, 10f);
            assets.Add(settings);
            var directorObject = new GameObject("HazardDirector");
            spawned.Add(directorObject);
            var director = directorObject.AddComponent(FindType("SoulShift.Bosses.BossEnvironmentHazardDirector"));
            Set(director, "mapBounds", bounds);
            Set(director, "player", PlayerState());
            Set(director, "settings", new[] { settings });
            Set(director, "areaTelegraphPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Area.prefab"));
            Set(director, "lineTelegraphPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Charge.prefab"));
            var resolved = 0;
            director.GetType().GetEvent("HazardResolved").AddEventHandler(director,
                (Action<int, BossHazardShape, bool>)((_, _, _) => resolved++));
            for (var i = 0; i < 3; i++) yield return null;
            director.GetType().GetMethod("BeginFor").Invoke(director, new object[] { 0, boss.Object });

            var sawBoth = false;
            var maxEyes = 0;
            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                maxEyes = Mathf.Max(maxEyes, LiveEyes().Length);
                if (ExtraTelegraphs(boss) > 0 && TelegraphsNamed(HazardTelegraphName).Any(t => t.activeInHierarchy)) sawBoth = true;
                yield return null;
            }

            StopTicking(boss);
            Assert.That(Volleys(boss), Is.EqualTo(2), "환경 공격이 있어도 감시안은 발사를 모두 채운다");
            Assert.That(maxEyes, Is.EqualTo(3));
            Assert.That(resolved, Is.GreaterThan(0), "감시안이 진행되는 동안 환경 공격도 정상적으로 터진다");
            Assert.That(sawBoth, Is.True, "눈알 예고와 환경 공격 예고는 서로 다른 객체로 동시에 존재한다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Eyes_WithMapBounds_AreInsideThePlayableArea()
        {
            var origin = new Vector2(500f, 500f);
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(480f, 480f, 40f, 40f), new Rect(490f, 490f, 20f, 20f) });
            var playable = new Rect(490f, 490f, 20f, 20f);

            CreatePlayer(origin + new Vector2(8f, 8f)); // 모서리 근처
            var boss = SpawnBoss(origin, player.transform, seed: 7);

            yield return WaitUntil(() => Eyes(boss) > 0, 3f, "눈알 설치");
            var positions = (List<Vector2>)boss.Module.GetType().GetMethod("EyePositions").Invoke(boss.Module, null);

            Assert.That(positions.Count, Is.GreaterThan(0));
            foreach (var position in positions)
            {
                Assert.That(playable.Contains(position), Is.True, "맵 밖에는 설치하지 않는다: " + position);
            }

            StopTicking(boss);
        }
    }
}
#endif
