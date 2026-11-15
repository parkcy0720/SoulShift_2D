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
    /// 영혼 감찰관 순간이동(#356, 제안, 팀 합의 대기)을 실제 Boss_Mid2·Player 프리팹으로 확인한다.
    /// BossPatternController·BossTeleportPattern·BossProjectileLauncher·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 시간은 짧게 줄인 값으로 돌리고, 눈알 위치는 시드를 고정한다.
    /// </summary>
    public sealed class BossTeleportPlayModeTests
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

        private Boss SpawnBoss(Vector2 position, Transform target, float cooldown = 0.2f, float vanish = 0.3f, float hidden = 0.5f, float warn = 0.5f,
            float recover = 0.2f, float strikeRadius = 3f, int seed = 777, bool blockAll = false, bool isolate = true)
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
                Module = Find(instance, "BossTeleportPattern")
            };
            Assert.That(boss.Module, Is.Not.Null, "Boss_Mid2에 BossTeleportPattern이 있어야 한다");
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.Teleport });
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Module, "vanishSeconds", vanish);
            Set(boss.Module, "hiddenSeconds", hidden);
            Set(boss.Module, "warnSeconds", warn);
            Set(boss.Module, "recoverSeconds", recover);
            Set(boss.Module, "strikeRadius", strikeRadius);
            Set(boss.Module, "placementSeed", seed);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            Action<BossPatternKind> started = kind => boss.Started.Add(kind);
            Action<BossPatternKind> activated = kind => boss.Activated.Add(kind);
            Action<BossPatternKind> finished = kind => boss.Finished.Add(kind);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, started);
            boss.Controller.GetType().GetEvent("PatternActivated").AddEventHandler(boss.Controller, activated);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, finished);
            return boss;
        }

        private GameObject AddObstacle(Vector2 center, Vector2 size)
        {
            int layer = LayerMask.NameToLayer("Obstacle");
            Assert.That(layer, Is.GreaterThanOrEqualTo(0), "Obstacle 레이어가 있어야 한다");
            var wall = new GameObject("TestObstacle") { layer = layer };
            wall.transform.position = new Vector3(center.x, center.y, 0f);
            var box = wall.AddComponent<BoxCollider2D>();
            box.size = size;
            box.isTrigger = true; // 물리적으로 플레이어·보스를 밀어내지 않고 겹침 질의에만 걸린다
            spawned.Add(wall);
            return wall;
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

        private static bool Hidden(Boss boss) => (bool)Get(boss.Module, "IsHidden");

        private static Vector2 Destination(Boss boss) => (Vector2)Get(boss.Module, "Destination");

        private static int Strikes(Boss boss) => (int)Get(boss.Module, "Strikes");

        private static int StrikeHits(Boss boss) => (int)Get(boss.Module, "StrikeHits");

        private static int ExtraTelegraphs(Boss boss) => (int)Get(boss.Controller, "ExtraTelegraphCount");

        private static bool Invulnerable(Boss boss) => boss.Lifecycle.Health.IsInvulnerable;

        private static bool BodyColliderEnabled(Boss boss) => boss.Object.GetComponents<Collider2D>().Any(c => c.enabled);

        private static bool BodyVisible(Boss boss) => boss.Object.GetComponentsInChildren<SpriteRenderer>(true).Any(r => r.enabled);

        private static float DamageOf(float multiplier) =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * multiplier;

        private static void AssertBodyRestored(Boss boss, string reason)
        {
            Assert.That(Invulnerable(boss), Is.False, reason + ": 무적이 남아 있으면 안 된다(영구 무적 방지)");
            Assert.That(BodyColliderEnabled(boss), Is.True, reason + ": 충돌체가 다시 켜진다");
            Assert.That(BodyVisible(boss), Is.True, reason + ": 스프라이트가 다시 보인다");
            Assert.That(Hidden(boss), Is.False, reason);
        }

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


        // ---- 구조 ----

        [Test]
        public void InspectorBossPrefab_HasTeleportModule_WithTelegraphAndObstacleLayerWired()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var module = Find(prefab, "BossTeleportPattern");
            Assert.That(module, Is.Not.Null);
            Assert.That(Get(module, "telegraphPrefab"), Is.Not.Null);
            int layer = LayerMask.NameToLayer("Obstacle");
            Assert.That(layer, Is.GreaterThanOrEqualTo(0));
            var mask = (LayerMask)Get(module, "blockingLayers");
            Assert.That(mask.value, Is.EqualTo(1 << layer), "도착 위치가 겹치면 안 되는 레이어 = Obstacle");
            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            Assert.That(order.Contains(BossPatternKind.Teleport), Is.True);
            Assert.That((int)BossPatternKind.Teleport, Is.EqualTo(302));
            Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Final.prefab"), "BossTeleportPattern"), Is.Null);
        }

        // ---- 사라짐 → 숨음(예고) → 나타남 → 타격 ----

        private List<GameObject> CaptureDamageSources()
        {
            var sources = new List<GameObject>();
            var state = PlayerState();
            state.GetType().GetEvent("Damaged").AddEventHandler(state,
                (Action<SoulShift.Combat.PlayerDamageResult>)(result => sources.Add(result.Source)));
            return sources;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_Strike_CarriesTheBossAsAttacker()
        {
            CreatePlayer(new Vector2(12f, 0f));
            var sources = CaptureDamageSources();
            var boss = SpawnBoss(Vector2.zero, player.transform, strikeRadius: 8f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");

            Assert.That(sources.Count, Is.GreaterThan(0), "피해가 들어갔다");
            Assert.That(sources, Is.All.EqualTo(boss.Object), "피해의 공격자는 보스다(#381)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_VanishesInvulnerable_Reappears_AtDestinationNearPlayer_ThenStrikesOnce()
        {
            CreatePlayer(new Vector2(12f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, strikeRadius: 8f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => Step(boss) == "Vanish", 3f, "사라지는 중");
            Assert.That(Invulnerable(boss), Is.True, "사라지는 동안 이미 무적");
            Assert.That(boss.Lifecycle.ApplyDamage(5f), Is.False, "무적이라 피해가 들어가지 않는다");

            yield return WaitUntil(() => Step(boss) == "Hidden", 3f, "숨음");
            Assert.That(Hidden(boss), Is.True);
            Assert.That(BodyColliderEnabled(boss), Is.False, "숨는 동안 충돌체를 끈다");
            Assert.That(BodyVisible(boss), Is.False, "숨는 동안 스프라이트를 끈다");
            Assert.That(Invulnerable(boss), Is.True);
            Assert.That(ExtraTelegraphs(boss), Is.EqualTo(1), "숨은 동안 도착 위치에 예고가 뜬다");
            Assert.That(Vector2.Distance(boss.Object.transform.position, Vector2.zero), Is.LessThan(1.2f), "숨는 동안 아직 이동하지 않았다");
            var destination = Destination(boss);
            Assert.That((bool)Get(boss.Module, "FoundDestination"), Is.True);
            Assert.That(Vector2.Distance(destination, new Vector2(12f, 0f)), Is.InRange(2.49f, 5.01f), "플레이어 근처(2.5~5)");
            var telegraph = TelegraphsNamed(PatternTelegraphName).First(t => t.activeInHierarchy);
            Assert.That(Vector2.Distance(telegraph.transform.position, destination), Is.LessThan(0.01f), "예고는 도착 위치에 뜬다");

            yield return WaitUntil(() => Step(boss) == "Warn", 3f, "나타남");
            Assert.That(Vector2.Distance(boss.Object.transform.position, destination), Is.LessThan(0.05f), "도착 위치에 나타난다");
            Assert.That(BodyColliderEnabled(boss), Is.True);
            Assert.That(BodyVisible(boss), Is.True);
            Assert.That(Invulnerable(boss), Is.False, "나타난 뒤에는 무적이 풀린다");
            Assert.That(ExtraTelegraphs(boss), Is.EqualTo(1), "타격 전까지 예고가 남아 있다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 중에는 피해가 없다");
            Assert.That(Strikes(boss), Is.Zero);

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            Assert.That(Strikes(boss), Is.EqualTo(1), "타격은 한 번");
            Assert.That(StrikeHits(boss), Is.EqualTo(1));
            Assert.That(before - PlayerHp(), Is.EqualTo(DamageOf(1f)).Within(0.05f), "원 안의 플레이어는 공격력 x 1.0을 한 번 맞는다");
            Assert.That(ExtraTelegraphs(boss), Is.Zero, "끝나면 예고가 남지 않는다");
            AssertBodyRestored(boss, "정상 종료");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.Teleport }));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_PlayerOutsideTheStrikeCircle_IsNotHit()
        {
            CreatePlayer(new Vector2(12f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, strikeRadius: 1f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");

            Assert.That(Strikes(boss), Is.EqualTo(1));
            Assert.That(StrikeHits(boss), Is.Zero, "도착 위치는 플레이어에서 2.5 이상 떨어져 있어 반지름 1 원 밖이다");
            Assert.That(PlayerHp(), Is.EqualTo(before));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_SoulForm_StrikesButTakesNoDamage()
        {
            CreatePlayer(new Vector2(12f, 0f), bodyForm: false);
            var state = PlayerState();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, strikeRadius: 8f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
            var sawTelegraph = false;

            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                if (ExtraTelegraphs(boss) > 0) sawTelegraph = true;
                yield return null;
            }

            Assert.That(sawTelegraph, Is.True, "영혼일 때도 예고는 그대로 진행된다");
            Assert.That(StrikeHits(boss), Is.EqualTo(1), "타격 판정은 진행된다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
        }

        // ---- 도착 위치 규칙 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_DestinationKeepsTheWholeBodyInsideTheMap_AcrossSeeds()
        {
            var origin = new Vector2(500f, 500f);
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(480f, 480f, 40f, 40f), new Rect(490f, 490f, 20f, 20f) });
            var playable = new Rect(490f, 490f, 20f, 20f);

            CreatePlayer(origin + new Vector2(8f, 8f)); // 모서리 근처
            foreach (var seed in new[] { 1, 2, 3, 4, 5 })
            {
                var boss = SpawnBoss(origin, player.transform, seed: seed, vanish: 0.05f, hidden: 0.05f, warn: 0.3f);
                yield return WaitUntil(() => Step(boss) == "Warn", 3f, "나타남, seed " + seed);

                var collider = boss.Object.GetComponents<Collider2D>().First(c => !c.isTrigger);
                var b = collider.bounds;
                Assert.That(playable.Contains(b.min) && playable.Contains(b.max), Is.True, "몸체 전체가 맵 안, seed " + seed + " " + b);
                Freeze(boss);
                Object.Destroy(boss.Object);
                yield return null;
            }
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_DestinationNeverOverlapsAnObstacle()
        {
            CreatePlayer(new Vector2(0f, 0f));
            // 플레이어 오른쪽 전체가 장애물(x > 0). 보스는 왼쪽에서 시작한다.
            var wall = AddObstacle(new Vector2(25f, 0f), new Vector2(50f, 100f));
            var wallCollider = wall.GetComponent<BoxCollider2D>();
            var boss = SpawnBoss(new Vector2(-15f, 0f), player.transform, vanish: 0.05f, hidden: 0.05f, warn: 0.3f);
            var module = boss.Module;
            Set(module, "blockingLayers", (LayerMask)(1 << LayerMask.NameToLayer("Obstacle")));
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            yield return WaitUntil(() => Step(boss) == "Warn", 3f, "나타남");

            if ((bool)Get(module, "FoundDestination"))
            {
                var bodyBounds = boss.Object.GetComponents<Collider2D>().First(c => !c.isTrigger).bounds;
                Assert.That(wallCollider.bounds.Intersects(bodyBounds), Is.False, "장애물 안에 나타나지 않는다");
            }

            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_EverywhereBlocked_BossStaysPutAndIsRestored()
        {
            CreatePlayer(new Vector2(0f, 0f));
            AddObstacle(Vector2.zero, new Vector2(24f, 24f)); // 플레이어 둘레 후보가 모두 걸리고 보스 시작 위치(-15)는 밖
            Physics2D.SyncTransforms();
            var boss = SpawnBoss(new Vector2(-15f, 0f), player.transform, vanish: 0.05f, hidden: 0.05f, warn: 0.3f);
            Set(boss.Module, "blockingLayers", (LayerMask)(1 << LayerMask.NameToLayer("Obstacle")));
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => Step(boss) == "Warn", 3f, "나타남");

            Assert.That((bool)Get(boss.Module, "FoundDestination"), Is.False, "놓을 곳이 없으면 찾지 못한다: dest=" + Destination(boss) + " mask=" + ((LayerMask)Get(boss.Module, "blockingLayers")).value + " wall=" + GameObject.Find("TestObstacle").GetComponent<BoxCollider2D>().bounds );
            Assert.That(Vector2.Distance(boss.Object.transform.position, new Vector2(-15f, 0f)), Is.LessThan(1.2f), "제자리에 나타난다");
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            AssertBodyRestored(boss, "도착 위치를 못 찾은 종료");
        }

        // ---- 정지·취소: 무적·충돌체·스프라이트 원복 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_Pause_FreezesEverything_ThenResumes()
        {
            CreatePlayer(new Vector2(12f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, hidden: 0.6f);
            yield return WaitUntil(() => Step(boss) == "Hidden", 3f, "숨음");
            Time.timeScale = 0f;
            yield return null;
            yield return new WaitForSecondsRealtime(1.0f);

            Assert.That(Step(boss), Is.EqualTo("Hidden"), "정지 중에는 단계가 넘어가지 않는다");
            Assert.That(Hidden(boss), Is.True);
            Assert.That(ExtraTelegraphs(boss), Is.EqualTo(1));

            Time.timeScale = 1f;
            yield return WaitUntil(() => Step(boss) == "Warn", 3f, "재개 후 나타남");
            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_GameOverWhileHidden_RestoresBodyAndRemovesTelegraph()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(12f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, hidden: 2f);
            yield return WaitUntil(() => Step(boss) == "Hidden", 3f, "숨음");
            Assert.That(Hidden(boss), Is.True);

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            AssertBodyRestored(boss, "게임 오버");
            Assert.That(ExtraTelegraphs(boss), Is.Zero);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(Vector2.Distance(boss.Object.transform.position, Vector2.zero), Is.LessThan(1.2f), "취소되면 원래 자리에 그대로 나타난다");
            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_RunResetWhileHidden_RestoresBody_AndRestartsCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(12f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, hidden: 2f);
            yield return WaitUntil(() => Step(boss) == "Hidden", 3f, "숨음");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            AssertBodyRestored(boss, "새 런");
            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_ComponentDisabledWhileHidden_RestoresBody()
        {
            CreatePlayer(new Vector2(12f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, hidden: 2f);
            yield return WaitUntil(() => Step(boss) == "Hidden", 3f, "숨음");

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            AssertBodyRestored(boss, "컨트롤러 비활성");
            Assert.That(ExtraTelegraphs(boss), Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_ComponentDisabledWhileVanishing_RemovesInvulnerability()
        {
            CreatePlayer(new Vector2(12f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, vanish: 2f);
            yield return WaitUntil(() => Step(boss) == "Vanish", 3f, "사라지는 중");
            Assert.That(Invulnerable(boss), Is.True);

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            AssertBodyRestored(boss, "사라지는 중 비활성");
            Assert.That(boss.Lifecycle.ApplyDamage(5f), Is.True, "다시 피해를 받는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_DeathAfterReappearing_StopsStrikeAndDoesNotReHideTheCorpse()
        {
            CreatePlayer(new Vector2(12f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, strikeRadius: 8f, warn: 1f);
            var module = boss.Module;
            yield return WaitUntil(() => Step(boss) == "Warn", 3f, "나타남");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True, "나타난 뒤에는 피해를 받는다");
            yield return null;
            yield return new WaitForSeconds(1.2f);

            Assert.That(ExtraTelegraphs(boss), Is.Zero);
            Assert.That((int)Get(module, "Strikes"), Is.Zero, "죽은 보스는 타격하지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before));
            Assert.That(boss.Lifecycle.Health.IsInvulnerable, Is.False);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_WhileEntrancePlays_DoesNotStart_ThenStartsAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, cooldown: 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.4f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(Hidden(boss), Is.False);

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Teleport_WithBasicAttackEnabled_StillCompletesAndBossChasesAgain()
        {
            CreatePlayer(new Vector2(2f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, isolate: false);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "기본 공격이 켜져 있어도 패턴이 끝까지 간다");

            Assert.That(Strikes(boss), Is.EqualTo(1));
            Assert.That(boss.Lifecycle.Brain.enabled, Is.True, "패턴이 끝나면 추적·기본 공격이 다시 켜진다");
            AssertBodyRestored(boss, "기본 공격과 함께");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Teleport_RepeatedPatterns_NeverLeaveTheBossHiddenOrInvulnerable()
        {
            CreatePlayer(new Vector2(12f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, cooldown: 0.1f, vanish: 0.1f, hidden: 0.1f, warn: 0.2f, recover: 0.1f, seed: 0);

            var end = Time.realtimeSinceStartup + 20f;
            while (boss.Finished.Count < 4)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                yield return null;
            }

            Freeze(boss);
            yield return null;
            if (Step(boss) == "Idle")
            {
                AssertBodyRestored(boss, "반복 실행 뒤");
            }
        }
    }
}
#endif
