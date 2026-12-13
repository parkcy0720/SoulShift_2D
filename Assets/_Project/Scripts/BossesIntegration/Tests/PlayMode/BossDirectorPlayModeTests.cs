using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 실제 프레임 루프에서 BossDirector를 확인한다. GameFlow·RunClock·SpawnDirector는 Assembly-CSharp(Core)에 있어
    /// 테스트 어셈블리가 직접 참조할 수 없으므로 리플렉션으로 만들고 연결한다. 보스 시각은 RunClock.debugTimeScale로 가속한다.
    /// </summary>
    public sealed class BossDirectorPlayModeTests
    {
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // 기본 보스 시각 180/480/780초(3·8·13분)를 600배로 돌리면 실제 0.3·0.8·1.3초에 도달한다.
        private const float TimeScale = 600f;

        private readonly List<Object> created = new List<Object>();

        private Component gameFlow;
        private Component runClock;
        private Component bossDirectorComponent;
        private IBossDirector director;
        private GameObject prefabTemplate;
        private BossDefinition mid1;
        private BossDefinition mid2;
        private BossDefinition final;
        private readonly List<(int index, int coin, int hp)> defeated = new List<(int, int, int)>();
        private readonly List<int> spawned = new List<int>();

        [SetUp]
        public void SetUp()
        {
            defeated.Clear();
            spawned.Clear();
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }

            created.Clear();
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(actor.gameObject);
            }

            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator Bosses_SpawnOncePerIndexAtTheirTimes()
        {
            BuildScene(true);
            Play();

            yield return WaitUntil(() => spawned.Count >= 3, 5f);
            // 인덱스가 모두 도달한 뒤에도 더 기다려 중복 생성이 없는지 본다.
            yield return new WaitForSeconds(0.5f);

            Assert.AreEqual(new[] { 0, 1, 2 }, spawned.ToArray(), "3·8·13분 보스가 순서대로 한 번씩 생성돼야 한다.");
            Assert.AreEqual(3, CountBosses());
            Assert.IsTrue(director.HasSpawned(0) && director.HasSpawned(1) && director.HasSpawned(2));
        }

        [UnityTest]
        public IEnumerator NextBoss_SpawnsWhileEarlierBossesAreAlive()
        {
            BuildScene(true);
            Play();

            yield return WaitUntil(() => spawned.Count >= 3, 5f);

            // 누구도 죽이지 않았는데 3종이 모두 살아 있다(FR-B05).
            Assert.AreEqual(3, director.AliveCount);
            Assert.AreEqual(0, defeated.Count);
        }

        [UnityTest]
        public IEnumerator NormalEnemySpawning_ContinuesWhileBossesAppear()
        {
            BuildScene(true);
            var spawnDirector = BuildSpawnDirector();
            Play();

            yield return WaitUntil(() => spawned.Count >= 1, 5f);
            var aliveAtBoss = (int)Call(spawnDirector, "CountAlive");
            yield return WaitUntil(() => spawned.Count >= 3, 5f);
            yield return new WaitForSeconds(0.6f);
            var aliveAfterBosses = (int)Call(spawnDirector, "CountAlive");

            Assert.Greater(aliveAfterBosses, aliveAtBoss, "보스가 등장한 뒤에도 일반 적 생성이 이어져야 한다.");
            Assert.AreEqual(3, director.AliveCount);
        }

        [UnityTest]
        public IEnumerator Pause_StopsBossTimeAndSpawning()
        {
            BuildScene(true);
            Play();

            yield return WaitUntil(() => spawned.Count >= 1, 5f);
            Call(gameFlow, "Pause");
            Assert.AreEqual(0f, Time.timeScale);

            var elapsed = (float)Get(runClock, "Elapsed");
            var countAtPause = spawned.Count;
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.AreEqual(elapsed, (float)Get(runClock, "Elapsed"), "정지 중에는 진행 시간이 흐르지 않아야 한다.");
            Assert.AreEqual(countAtPause, spawned.Count, "정지 중에는 다음 보스를 생성하지 않아야 한다.");

            Call(gameFlow, "Resume");
            yield return WaitUntil(() => spawned.Count >= 3, 5f);
            Assert.AreEqual(3, CountBosses());
        }

        [UnityTest]
        public IEnumerator Restart_ClearsBossesAndDoesNotDuplicateEvents()
        {
            BuildScene(true);
            Play();
            yield return WaitUntil(() => spawned.Count >= 3, 5f);

            // 재시작(GAME_OVER → PLAY)은 RunResetRequested를 거쳐 보스를 모두 정리한다.
            var firstRun = AllBosses();
            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            // 새 런 직후에는 시간이 0이라 보스가 아직 없다.
            Assert.AreEqual(0, director.AliveCount);
            Assert.IsFalse(director.HasSpawned(0));
            yield return null;
            foreach (var boss in firstRun)
            {
                Assert.IsTrue(boss == null, "이전 런 보스가 남아 있다.");
            }

            spawned.Clear();
            yield return WaitUntil(() => spawned.Count >= 1, 5f);
            // 새 런에서 0번 보스를 하나 죽인다. 이벤트는 정확히 한 번만 와야 한다.
            var first = AllBosses()[0];
            first.GetComponent<EnemyLifecycle2D>().ApplyDamage(10000f);
            first.GetComponent<EnemyLifecycle2D>().ApplyDamage(10000f);
            yield return null;

            Assert.AreEqual(1, defeated.Count, "이전 런의 구독이 남아 이벤트가 중복되면 안 된다.");
            Assert.AreEqual(1, new HashSet<int>(spawned).Count);
        }

        [UnityTest]
        public IEnumerator Boss_IsNotPossessableAndLeavesNoCorpse()
        {
            // 프리팹이 시체를 남기는 적 정의를 들고 있어도 BossDefinition의 정의가 적용돼야 한다.
            BuildScene(true);
            Play();
            yield return WaitUntil(() => spawned.Count >= 1, 5f);

            var boss = AllBosses()[0];
            var lifecycle = boss.GetComponent<EnemyLifecycle2D>();
            var corpse = boss.GetComponent<EnemyCorpse>();
            Assert.IsNotNull(corpse, "EnemyCorpse 컴포넌트는 프리팹에 남아 있어야 한다.");
            Assert.AreSame(mid1.Enemy, lifecycle.Definition);
            Assert.IsFalse(lifecycle.Definition.LeavesPossessableCorpse);

            lifecycle.ApplyDamage(10000f);
            Assert.IsFalse(corpse.IsAvailable, "보스는 빙의 가능한 시체가 되면 안 된다.");

            yield return null;
            Assert.IsTrue(boss == null, "보스는 사망 후 시체 없이 사라져야 한다.");
        }

        [UnityTest]
        public IEnumerator Reward_IsReportedOncePerInstance()
        {
            BuildScene(true);
            Play();
            yield return WaitUntil(() => spawned.Count >= 2, 5f);

            var bosses = AllBosses();
            var mid = Array.Find(bosses, b => b.GetComponent<EnemyLifecycle2D>().Definition == mid2.Enemy);
            var lifecycle = mid.GetComponent<EnemyLifecycle2D>();
            for (var i = 0; i < 3; i++)
            {
                lifecycle.ApplyDamage(10000f);
            }

            yield return null;
            Assert.AreEqual(1, defeated.Count);
            Assert.AreEqual((1, 100, 50), defeated[0]);
        }

        [UnityTest]
        public IEnumerator FinalBossDeath_ClearsEvenWithMidBossesAlive()
        {
            BuildScene(true);
            Play();
            yield return WaitUntil(() => spawned.Count >= 3, 5f);

            var finalBoss = Array.Find(AllBosses(), b => b.GetComponent<EnemyLifecycle2D>().Definition == final.Enemy);
            var lifecycle = finalBoss.GetComponent<EnemyLifecycle2D>();
            lifecycle.ApplyDamage(10000f);
            lifecycle.ApplyDamage(10000f);

            Assert.AreEqual("Clear", Get(gameFlow, "State").ToString(), "최종 보스를 처치하면 중간 보스가 남아 있어도 CLEAR여야 한다.");
            Assert.AreEqual(2, director.AliveCount, "중간 보스 2종은 그대로 살아 있다.");
            Assert.AreEqual(1, defeated.Count);
            Assert.AreEqual(2, defeated[0].index);
        }

        [UnityTest]
        public IEnumerator Clear_IsNotRequestedTwiceInOneRun()
        {
            BuildScene(true);
            Play();
            yield return WaitUntil(() => spawned.Count >= 3, 5f);

            var finalBoss = Array.Find(AllBosses(), b => b.GetComponent<EnemyLifecycle2D>().Definition == final.Enemy);
            finalBoss.GetComponent<EnemyLifecycle2D>().ApplyDamage(10000f);
            Assert.AreEqual("Clear", Get(gameFlow, "State").ToString());

            // 이후 중간 보스가 죽어도 같은 런에서 클리어를 다시 요청하지 않고 상태가 유지된다.
            foreach (var boss in AllBosses())
            {
                if (boss != null) boss.GetComponent<EnemyLifecycle2D>().ApplyDamage(10000f);
            }

            yield return null;
            Assert.AreEqual("Clear", Get(gameFlow, "State").ToString());
            Assert.AreEqual(3, defeated.Count);
        }

        // ---- 구성 ----

        private void BuildScene(bool withDefinitions)
        {
            prefabTemplate = new GameObject("BossTemplate (test)");
            created.Add(prefabTemplate);
            prefabTemplate.transform.position = new Vector3(9000f, 9000f, 0f);
            prefabTemplate.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            prefabTemplate.AddComponent<CircleCollider2D>();
            prefabTemplate.AddComponent<EnemyHealth>();
            prefabTemplate.AddComponent<EnemyBrain2D>();
            prefabTemplate.AddComponent<EnemyCorpse>();
            var templateLifecycle = prefabTemplate.AddComponent<EnemyLifecycle2D>();
            // Enemy_Warrior처럼 시체를 남기는 정의를 프리팹에 둬도 보스 정의가 덮어써야 한다.
            templateLifecycle.Configure(CreateEnemyDefinition("test.warrior", 100f, true));

            mid1 = CreateBoss(0, false, 300f, 50, 30);
            mid2 = CreateBoss(1, false, 500f, 100, 50);
            final = CreateBoss(2, true, 1000f, 0, 0);

            var flowObject = Inactive("GameFlow");
            var flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            Set(flow, "logTransitions", false);
            flowObject.SetActive(true);
            gameFlow = flow;

            var clockObject = Inactive("RunClock");
            var clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            Set(clock, "gameFlow", gameFlow);
            Set(clock, "debugTimeScale", TimeScale);
            clockObject.SetActive(true);
            runClock = clock;

            var directorObject = Inactive("BossDirector");
            var component = directorObject.AddComponent(CoreType("SoulShift.Bosses.BossDirector"));
            Set(component, "gameFlow", gameFlow);
            Set(component, "runClock", runClock);
            Set(component, "bosses", new[] { mid1, mid2, final });
            directorObject.SetActive(true);
            bossDirectorComponent = component;
            director = (IBossDirector)component;
            director.BossSpawned += (index, _) => spawned.Add(index);
            director.BossDefeated += (index, coin, hp) => defeated.Add((index, coin, hp));
        }

        private Component BuildSpawnDirector()
        {
            var cameraObject = new GameObject("Main Camera (test)") { tag = "MainCamera" };
            created.Add(cameraObject);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;

            var boundsObject = new GameObject("MapBounds (test)");
            created.Add(boundsObject);
            var bounds = boundsObject.AddComponent(CoreType("SoulShift.Core.MapBounds"));
            Call(bounds, "Configure", new Rect(-60f, -60f, 120f, 120f), new Rect(-50f, -50f, 100f, 100f));

            var settings = ScriptableObject.CreateInstance(CoreType("SoulShift.Core.SpawnSettings"));
            created.Add(settings);
            var weightType = CoreType("SoulShift.Core.SpawnSettings+EnemyWeight");
            var weight = Activator.CreateInstance(weightType);
            weightType.GetField("prefab").SetValue(weight, prefabTemplate);
            var weights = Array.CreateInstance(weightType, 1);
            weights.SetValue(weight, 0);

            var phaseType = CoreType("SoulShift.Core.SpawnSettings+Phase");
            var phase = Activator.CreateInstance(phaseType);
            phaseType.GetField("startTime").SetValue(phase, 0f);
            phaseType.GetField("spawnInterval").SetValue(phase, 0.05f);
            phaseType.GetField("maxAlive").SetValue(phase, 200);
            phaseType.GetField("enemies").SetValue(phase, weights);
            var phases = Array.CreateInstance(phaseType, 1);
            phases.SetValue(phase, 0);
            Set(settings, "phases", phases);

            var spawnObject = Inactive("SpawnDirector");
            var spawn = spawnObject.AddComponent(CoreType("SoulShift.Core.SpawnDirector"));
            Set(spawn, "gameFlow", gameFlow);
            Set(spawn, "runClock", runClock);
            Set(spawn, "mapBounds", bounds);
            Set(spawn, "settings", settings);
            Set(spawn, "viewCamera", camera);
            spawnObject.SetActive(true);
            return spawn;
        }

        private GameObject Inactive(string name)
        {
            var go = new GameObject(name + " (test)");
            go.SetActive(false);
            created.Add(go);
            return go;
        }

        private BossDefinition CreateBoss(int index, bool isFinal, float hp, int coin, int rewardHp)
        {
            var boss = ScriptableObject.CreateInstance<BossDefinition>();
            created.Add(boss);
            var enemy = CreateEnemyDefinition(isFinal ? "test.boss.final" : $"test.boss.{index}", hp, false);
            Set(boss, "enemy", enemy);
            Set(boss, "spawnIndex", index);
            Set(boss, "isFinal", isFinal);
            Set(boss, "rewardCoin", coin);
            Set(boss, "rewardHp", rewardHp);
            Set(boss, "prefab", prefabTemplate);
            return boss;
        }

        private EnemyDefinition CreateEnemyDefinition(string id, float hp, bool leavesCorpse)
        {
            var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            created.Add(definition);
            Set(definition, "id", id);
            Set(definition, "maxHealth", hp);
            Set(definition, "moveSpeed", 0f); // 테스트에서 이동하지 않게 한다.
            Set(definition, "alwaysChase", true);
            Set(definition, "leavesPossessableCorpse", leavesCorpse);
            return definition;
        }

        private void Play()
        {
            Assert.IsTrue((bool)Call(gameFlow, "StartGame"));
        }

        // ---- 도우미 ----

        private GameObject[] AllBosses()
        {
            var result = new List<GameObject>();
            foreach (var lifecycle in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                var definition = lifecycle.Definition;
                if (definition != null && definition.Id.StartsWith("test.boss", StringComparison.Ordinal))
                {
                    result.Add(lifecycle.gameObject);
                }
            }

            result.Sort((a, b) => string.CompareOrdinal(a.GetComponent<EnemyLifecycle2D>().Definition.Id, b.GetComponent<EnemyLifecycle2D>().Definition.Id));
            return result.ToArray();
        }

        private int CountBosses() => AllBosses().Length;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            var start = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - start < timeoutSeconds)
            {
                yield return null;
            }

            Assert.IsTrue(condition(), "시간 안에 조건이 충족되지 않았다.");
        }

        private static System.Type CoreType(string name)
        {
            var type = System.Type.GetType($"{name}, Assembly-CSharp");
            Assert.IsNotNull(type, name);
            return type;
        }

        private static void Set(object target, string field, object value)
        {
            var type = target.GetType();
            while (type != null)
            {
                var info = type.GetField(field, AnyInstance | BindingFlags.DeclaredOnly);
                if (info != null)
                {
                    info.SetValue(target, value);
                    return;
                }

                type = type.BaseType;
            }

            Assert.Fail($"{target.GetType().Name}.{field} 필드가 없다.");
        }

        private static object Get(object target, string member)
        {
            var property = target.GetType().GetProperty(member, AnyInstance);
            Assert.IsNotNull(property, member);
            return property.GetValue(target);
        }

        private static object Call(object target, string method, params object[] args)
        {
            var info = target.GetType().GetMethod(method, AnyInstance, null, Array.ConvertAll(args, a => a.GetType()), null);
            Assert.IsNotNull(info, method);
            return info.Invoke(target, args);
        }
    }
}
