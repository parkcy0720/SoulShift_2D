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
    /// 영혼 감찰관 유도탄 살포(#357, 제안, 팀 합의 대기)을 실제 Boss_Mid2·Player 프리팹으로 확인한다.
    /// BossPatternController·BossHomingBarragePattern·BossProjectileLauncher·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 시간은 짧게 줄인 값으로 돌리고, 눈알 위치는 시드를 고정한다.
    /// </summary>
    public sealed class BossHomingBarragePlayModeTests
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

        private Boss SpawnBoss(Vector2 position, Transform target, float cooldown = 0.2f, int shots = 4, float spread = 90f, float windup = 0.4f,
            float linger = 0.3f, float speed = 3.5f, float lifetime = 4f, float turn = 60f, bool isolate = true)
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
                Module = Find(instance, "BossHomingBarragePattern"),
                Launcher = Find(instance, "BossProjectileLauncher")
            };
            Assert.That(boss.Module, Is.Not.Null, "Boss_Mid2에 BossHomingBarragePattern이 있어야 한다");
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.HomingBarrage });
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Module, "shotCount", shots);
            Set(boss.Module, "spreadDegrees", spread);
            Set(boss.Module, "windupSeconds", windup);
            Set(boss.Module, "lingerSeconds", linger);
            Set(boss.Module, "shotSpeed", speed);
            Set(boss.Module, "shotLifetime", lifetime);
            Set(boss.Module, "turnSpeedDegrees", turn);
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

        private static int Shots(Boss boss) => (int)Get(boss.Module, "ShotsFired");

        private static int Live(Boss boss) => (int)Get(boss.Launcher, "Count");

        private static int Homing(Boss boss) => (int)Get(boss.Launcher, "HomingCount");

        private static int ExtraTelegraphs(Boss boss) => (int)Get(boss.Controller, "ExtraTelegraphCount");

        private static Component[] HomingShots() =>
            Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(m => m.GetType().Name == "BossHomingProjectile").Cast<Component>().ToArray();

        private static float DamageOf(float multiplier) =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * multiplier;

        private void MovePlayer(Vector2 position)
        {
            var playerBody = player.GetComponent<Rigidbody2D>();
            if (playerBody != null) playerBody.position = position;
            player.transform.position = new Vector3(position.x, position.y, 0f);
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
        public void InspectorBossPrefab_HasHomingModule_WithTelegraphWired_AndKindNumber()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var module = Find(prefab, "BossHomingBarragePattern");
            Assert.That(module, Is.Not.Null);
            Assert.That(Get(module, "telegraphPrefab"), Is.Not.Null);
            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            Assert.That(order.Contains(BossPatternKind.HomingBarrage), Is.True);
            Assert.That((int)BossPatternKind.HomingBarrage, Is.EqualTo(303));
            Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Final.prefab"), "BossHomingBarragePattern"), Is.Null);
        }

        // ---- 예고 → 발사 → 유도 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Barrage_TelegraphsFirst_ThenFiresAllShotsAtOnce_AndTelegraphGoes()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, windup: 0.6f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => ExtraTelegraphs(boss) == 1, 3f, "예고");
            Assert.That(Shots(boss), Is.Zero, "예고 중에는 쏘지 않는다");
            Assert.That(Homing(boss), Is.Zero);

            yield return WaitUntil(() => Shots(boss) > 0, 3f, "발사");
            Assert.That(Shots(boss), Is.EqualTo(4));
            Assert.That(Homing(boss), Is.EqualTo(4), "유도탄 4발이 날아간다");
            Assert.That(ExtraTelegraphs(boss), Is.Zero, "발사와 함께 예고가 사라진다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.HomingBarrage }));
            Assert.That(boss.Activated, Is.EqualTo(new[] { BossPatternKind.HomingBarrage }));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_FanOutAroundThePlayerDirection()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, spread: 90f, turn: 0f, speed: 1f);
            yield return WaitUntil(() => Homing(boss) == 4, 3f, "발사");
            var directions = HomingShots().Select(s => (Vector2)Get(s, "Direction")).ToArray();

            var angles = directions.Select(d => Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg).OrderBy(a => a).ToArray();
            Assert.That(angles[0], Is.EqualTo(-45f).Within(3f), "플레이어 방향(0도) 기준 -45도부터");
            Assert.That(angles[3], Is.EqualTo(45f).Within(3f), "+45도까지");
            Freeze(boss);
        }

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
            var boss = SpawnBoss(Vector2.zero, player.transform, spread: 120f, turn: 360f, speed: 4f, lifetime: 6f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");
            yield return WaitUntil(() => Live(boss) == 0, 8f, "탄이 모두 맞거나 사라진다");

            Assert.That(sources.Count, Is.GreaterThan(0), "피해가 들어갔다");
            Assert.That(sources, Is.All.EqualTo(boss.Object), "피해의 공격자는 보스다(#381)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_HomeInOnThePlayer_AndHit()
        {
            CreatePlayer(new Vector2(6f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, spread: 120f, turn: 360f, speed: 4f, lifetime: 6f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");
            yield return WaitUntil(() => Live(boss) == 0, 8f, "탄이 모두 맞거나 사라진다");

            var lost = before - PlayerHp();
            Assert.That(lost, Is.GreaterThan(0f), "부채꼴 바깥쪽 탄도 돌아서 플레이어를 맞힌다");
            Assert.That(lost / DamageOf(0.8f), Is.EqualTo(4f).Within(0.05f), "탄 4발이 모두 한 번씩 맞는다(공격력 x 0.8)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_WithNoTurning_MissAPlayerWhoMovesAside()
        {
            CreatePlayer(new Vector2(8f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, shots: 1, turn: 0f, speed: 5f, lifetime: 3f);

            yield return WaitUntil(() => Homing(boss) == 1, 3f, "발사");
            Freeze(boss);
            MovePlayer(new Vector2(8f, 8f));
            yield return WaitUntil(() => Live(boss) == 0, 6f, "탄이 사라진다");

            Assert.That(PlayerHp(), Is.EqualTo(before), "회전 속도 0이면 직선이라 비켜선 플레이어는 맞지 않는다");
            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_TurnIsLimitedBySpeed()
        {
            CreatePlayer(new Vector2(30f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, shots: 1, turn: 60f, speed: 1f, lifetime: 10f);
            yield return WaitUntil(() => Homing(boss) == 1, 3f, "발사");
            MovePlayer(new Vector2(-30f, 0f)); // 180도 반대편
            float start = Time.time;
            yield return new WaitForSeconds(0.5f);

            var shot = HomingShots().First();
            var direction = (Vector2)Get(shot, "direction");
            float turned = Mathf.Abs(Mathf.DeltaAngle(0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
            float elapsed = Time.time - start;
            Assert.That(turned, Is.GreaterThan(5f), "조금은 따라 돈다");
            Assert.That(turned, Is.LessThanOrEqualTo(60f * elapsed + 6f), "초당 60도를 넘지 못한다");
            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_DisappearAfterTheirLifetime()
        {
            CreatePlayer(new Vector2(60f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, speed: 1f, lifetime: 0.6f);
            yield return WaitUntil(() => Homing(boss) == 4, 3f, "발사");
            Freeze(boss);

            yield return WaitUntil(() => Live(boss) == 0, 2f, "수명이 끝나면 사라진다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_DisappearAtTheMapEdge_BeforeTheirLifetimeEnds()
        {
            var origin = new Vector2(500f, 500f);
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(480f, 480f, 40f, 40f), new Rect(490f, 490f, 20f, 20f) });
            CreatePlayer(origin + new Vector2(8f, 0f));
            var boss = SpawnBoss(origin, player.transform, shots: 1, turn: 0f, speed: 12f, lifetime: 30f);

            yield return WaitUntil(() => Homing(boss) == 1, 3f, "발사");
            Freeze(boss);
            yield return WaitUntil(() => Live(boss) == 0, 3f, "수명(30초)보다 훨씬 일찍 맵 경계에서 사라진다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_PassThroughObstacles_AndStillHitThePlayer()
        {
            CreatePlayer(new Vector2(8f, 0f));
            float before = PlayerHp();
            int layer = LayerMask.NameToLayer("Obstacle");
            Assert.That(layer, Is.GreaterThanOrEqualTo(0), "Obstacle 레이어가 있어야 한다");
            var wall = new GameObject("TestObstacle") { layer = layer };
            wall.transform.position = new Vector3(4f, 0f, 0f);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 20f);
            spawned.Add(wall);
            var boss = SpawnBoss(Vector2.zero, player.transform, shots: 1, turn: 360f, speed: 6f, lifetime: 6f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");
            yield return WaitUntil(() => Live(boss) == 0, 6f, "탄이 사라진다");

            Assert.That(before - PlayerHp(), Is.EqualTo(DamageOf(0.8f)).Within(0.05f), "장애물을 통과해 플레이어를 맞힌다(맵 경계에서만 제거, 확정 규칙)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_SoulForm_KeepHomingButDealNoDamage()
        {
            CreatePlayer(new Vector2(6f, 0f), bodyForm: false);
            var state = PlayerState();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, shots: 1, turn: 60f, speed: 2f, lifetime: 10f);
            yield return WaitUntil(() => Homing(boss) == 1, 3f, "발사");
            var shot = HomingShots().First();
            Assert.That(Get(shot, "target"), Is.Not.Null, "영혼일 때도 목표(플레이어)를 가진다");
            Freeze(boss);

            yield return WaitUntil(() => Live(boss) == 0, 12f, "탄이 영혼에 닿아 사라진다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_SoulForm_StillTurnTowardThePlayer()
        {
            CreatePlayer(new Vector2(30f, 0f), bodyForm: false);
            var boss = SpawnBoss(Vector2.zero, player.transform, shots: 1, turn: 90f, speed: 1f, lifetime: 10f);
            yield return WaitUntil(() => Homing(boss) == 1, 3f, "발사");
            MovePlayer(new Vector2(0f, 30f)); // 90도 위
            yield return new WaitForSeconds(0.6f);

            var direction = (Vector2)Get(HomingShots().First(), "direction");
            Assert.That(direction.y, Is.GreaterThan(0.2f), "영혼일 때도 유도는 계속된다(확정)");
            Freeze(boss);
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Shots_Pause_FreezesThem_ThenResume()
        {
            CreatePlayer(new Vector2(60f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, speed: 3f, lifetime: 20f, spread: 0f, shots: 1);
            yield return WaitUntil(() => Homing(boss) == 1, 3f, "발사");
            Freeze(boss);
            yield return new WaitForSeconds(0.2f);
            Time.timeScale = 0f;
            yield return null;
            var position = HomingShots().First().transform.position;
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.That(Vector2.Distance(HomingShots().First().transform.position, position), Is.LessThan(0.01f), "정지 중에는 움직이지 않는다");
            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.3f);
            Assert.That(Vector2.Distance(HomingShots().First().transform.position, position), Is.GreaterThan(0.3f), "재개하면 다시 움직인다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Barrage_Pause_FreezesTheWindup()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, windup: 0.8f);
            yield return WaitUntil(() => ExtraTelegraphs(boss) == 1, 3f, "예고");
            Time.timeScale = 0f;
            yield return null;
            yield return new WaitForSecondsRealtime(1.2f);

            Assert.That(Shots(boss), Is.Zero, "정지 중에는 예고 시간이 흐르지 않아 쏘지 않는다");
            Assert.That(ExtraTelegraphs(boss), Is.EqualTo(1));
            Time.timeScale = 1f;
            yield return WaitUntil(() => Shots(boss) == 4, 3f, "재개 후 발사");
            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Barrage_Death_DuringWindup_RemovesTelegraph_AndNeverFires()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, windup: 1f);
            var lifecycle = boss.Lifecycle;
            var module = boss.Module;
            yield return WaitUntil(() => ExtraTelegraphs(boss) == 1, 3f, "예고");

            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            Assert.That(TelegraphsNamed(PatternTelegraphName).Any(t => t.activeInHierarchy), Is.False);
            yield return new WaitForSeconds(1.5f);
            Assert.That((int)Get(module, "ShotsFired"), Is.Zero, "죽은 보스는 쏘지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Barrage_Death_WhileShotsFly_RemovesThem()
        {
            CreatePlayer(new Vector2(60f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, speed: 1f, lifetime: 20f);
            var launcher = boss.Launcher;
            yield return WaitUntil(() => Homing(boss) == 4, 3f, "발사");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That((int)Get(launcher, "Count"), Is.Zero, "사망 시 날아가던 유도탄도 지운다");
            Assert.That(HomingShots(), Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Barrage_NormalFinish_LeavesFlyingShots_ThenGameOverClearsThem()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(60f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, speed: 1f, lifetime: 20f, linger: 0.1f);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");
            Assert.That(Live(boss), Is.EqualTo(4), "정상 종료 뒤에도 날아가던 탄은 수명까지 남는다(피할 수 있어야 한다)");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(Live(boss), Is.Zero, "게임 오버 때 탄이 남지 않는다");
            Assert.That(HomingShots(), Is.Empty);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Barrage_RunReset_CancelsPatternAndShots()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(60f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, speed: 1f, lifetime: 20f, linger: 2f);
            yield return WaitUntil(() => Homing(boss) == 4, 3f, "발사");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Live(boss), Is.Zero);
            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Barrage_ComponentDisabled_RemovesTelegraphAndShots()
        {
            CreatePlayer(new Vector2(60f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, speed: 1f, lifetime: 20f);
            yield return WaitUntil(() => Homing(boss) == 4, 3f, "발사");

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            Assert.That(Live(boss), Is.Zero);
            Assert.That(ExtraTelegraphs(boss), Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Barrage_WhileEntrancePlays_DoesNotStart_ThenStartsAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, cooldown: 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.4f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            Freeze(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Barrage_WithBasicAttackEnabled_StillCompletesAndBossChasesAgain()
        {
            CreatePlayer(new Vector2(2f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, isolate: false);
            Action<BossPatternKind> stop = _ => Freeze(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "기본 공격이 켜져 있어도 패턴이 끝까지 간다");

            Assert.That(Shots(boss), Is.EqualTo(4));
            Assert.That(boss.Lifecycle.Brain.enabled, Is.True, "패턴이 끝나면 추적·기본 공격이 다시 켜진다");
        }
    }
}
#endif
