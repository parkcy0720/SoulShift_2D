#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 보스 패턴 모듈 구조(IBossPatternModule)와 영혼 사냥꾼 연속 돌진(#358, 제안, 팀 합의 대기)을 실제 Boss_Final·Player 프리팹으로 확인한다.
    /// BossPatternController·BossChainChargePattern·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 기존 3패턴 회귀는 BossPatternPlayModeTests가 그대로 맡는다(이 파일은 그 테스트를 바꾸지 않는다).
    /// 시간은 짧게 줄인 값(쿨다운·예고·돌진)으로 돌린다. 접촉 근접 공격은 패턴 피해와 섞이지 않도록 꺼서 격리한다.
    /// </summary>
    public sealed class BossChainChargePlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string PatternTelegraphName = "BossPatternTelegraph";
        private const string HazardTelegraphName = "BossHazardTelegraph";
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
            public readonly List<BossPatternKind> Started = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var leftover in TelegraphsNamed(PatternTelegraphName).Concat(TelegraphsNamed(HazardTelegraphName))) Object.Destroy(leftover);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            foreach (var asset in assets) if (asset != null) Object.DestroyImmediate(asset);
            assets.Clear();
            if (player != null) Object.Destroy(player);
            player = null;
            flow = null;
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

        private static bool HasPatternTelegraph() => TelegraphsNamed(PatternTelegraphName).Any(t => t.activeInHierarchy);

        private GameObject CreatePlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            var state = PlayerState();
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            // 큰 피해로 게임 오버가 걸리지 않게 HP를 크게 잡고 감소량만 본다.
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            return player;
        }

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        private static Transform DummyTarget(Vector2 position) =>
            new GameObject("DummyTarget") { transform = { position = position } }.transform;

        private Boss SpawnBoss(Vector2 position, Transform target, BossPatternKind[] order,
            float cooldown = 0.2f, float firstTelegraph = 0.4f, float retelegraph = 0.3f, float dash = 0.5f, int count = 3)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(instance);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);

            foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
            }

            var boss = new Boss
            {
                Object = instance,
                Lifecycle = lifecycle,
                Controller = Find(instance, "BossPatternController"),
                Module = Find(instance, "BossChainChargePattern")
            };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Final에 BossPatternController가 있어야 한다");
            Assert.That(boss.Module, Is.Not.Null, "Boss_Final에 BossChainChargePattern이 있어야 한다");
            Set(boss.Controller, "patternOrder", order);
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Module, "chargeCount", count);
            Set(boss.Module, "firstTelegraphSeconds", firstTelegraph);
            Set(boss.Module, "retelegraphSeconds", retelegraph);
            Set(boss.Module, "dashSeconds", dash);
            // 값은 Awake에서 모듈·스케줄러로 옮겨지므로 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            Action<BossPatternKind> started = kind => boss.Started.Add(kind);
            Action<BossPatternKind> finished = kind => boss.Finished.Add(kind);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, started);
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

        private static int Dashes(Boss boss) => (int)Get(boss.Module, "DashesStarted");

        private static string Step(Boss boss) => Get(boss.Module, "Step").ToString();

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

        private static float ExpectedHit() =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * 1f;

        // ---- 구조 ----

        [Test]
        public void FinalBossPrefab_HasModule_AndOrderKeepsTheThreeBuiltinPatternsFirst()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, "BossChainChargePattern"), Is.Not.Null);

            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            // 뒤에 다른 패턴(#359 영혼 흡수, #360 나선형 탄막, #361 분신 등)이 더해질 수 있어 앞 4개만 고정한다.
            Assert.That(order.Take(4).ToArray(), Is.EqualTo(new[]
            {
                BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave, BossPatternKind.ChainCharge
            }), "기존 3패턴 순서는 그대로이고 연속 돌진은 맨 끝에 더한다(임시, TBD)");
        }

        [Test]
        public void MidBossAndNormalEnemyPrefabs_HaveNoPatternModule()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>(path), "BossChainChargePattern"), Is.Null, path);
            }
        }

        [UnityTest]
        public IEnumerator KindWithoutModule_IsSkippedWithWarning_AndFallsBackToBuiltinPatterns()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.ChainCharge });
            Object.DestroyImmediate(boss.Module);
            boss.Module = null;

            LogAssert.Expect(LogType.Warning, new Regex("ChainCharge"));
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "기본 패턴이 시작돼야 한다");
            StopTicking(boss);
            Assert.That(boss.Started[0], Is.EqualTo(BossPatternKind.Charge), "모듈 없는 종류만 있으면 기본 3패턴으로 돈다");
        }

        // ---- 연속 돌진: 예고 → 지정 횟수 돌진 → 돌진마다 피해 1회 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_TelegraphsFirst_ThenDashesCountTimes_DamagingOncePerDash()
        {
            CreatePlayer(new Vector2(2f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.ChainCharge });
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "첫 예고");
            Assert.That(Dashes(boss), Is.Zero, "예고 중에는 돌진하지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 중에는 피해가 없다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "연속 돌진 종료");

            Assert.That(Dashes(boss), Is.EqualTo(3), "지정한 횟수만큼 돌진한다");
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedHit() * 3f).Within(0.01f), "돌진마다 피해 1회(공격력 × 1.0)");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.ChainCharge }));
            Assert.That(HasPatternTelegraph(), Is.False, "끝나면 예고가 남지 않는다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(boss.Object.GetComponent<Rigidbody2D>().linearVelocity.magnitude, Is.LessThan(3f), "끝나면 돌진 속도(6)가 남지 않는다(추적이 다시 켜져 이속 2로 움직일 수 있다)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_ShowsTelegraphAgainBeforeEachFollowingDash()
        {
            CreatePlayer(new Vector2(2f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.ChainCharge });
            var telegraphFramesBetweenDashes = 0;
            var dashFramesWithTelegraph = 0;
            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                var step = Step(boss);
                if (step == "Telegraph" && HasPatternTelegraph()) telegraphFramesBetweenDashes++;
                if (step == "Dash" && HasPatternTelegraph()) dashFramesWithTelegraph++;
                yield return null;
            }

            StopTicking(boss);
            Assert.That(telegraphFramesBetweenDashes, Is.GreaterThan(0), "돌진 사이에 예고가 다시 뜬다");
            Assert.That(dashFramesWithTelegraph, Is.Zero, "돌진 중에는 예고가 사라진다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_SecondDashIsReaimedAtThePlayersCurrentPosition()
        {
            CreatePlayer(new Vector2(2f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.ChainCharge });
            var directions = new List<Vector2>();
            var lastDashes = 0;
            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                if (Dashes(boss) != lastDashes)
                {
                    lastDashes = Dashes(boss);
                    directions.Add((Vector2)Get(boss.Module, "direction"));
                    if (lastDashes == 1)
                    {
                        // 첫 돌진 중에 플레이어가 반대편으로 옮겨 간다(물리 밀림과 무관하게 재조준만 확인한다).
                        var playerBody = player.GetComponent<Rigidbody2D>();
                        if (playerBody != null) playerBody.position = new Vector2(-8f, 0f);
                        player.transform.position = new Vector3(-8f, 0f, 0f);
                    }
                }

                yield return null;
            }

            StopTicking(boss);
            Assert.That(directions.Count, Is.EqualTo(3));
            Assert.That(directions[0].x, Is.GreaterThan(0.5f), "첫 돌진은 플레이어(+x) 쪽");
            Assert.That(directions[1].x, Is.LessThan(-0.5f), "두 번째 돌진은 예고 시작 때의 플레이어 위치(-x)로 다시 겨눈다");
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_Pause_FreezesDashAndTelegraph_ThenResumes()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.ChainCharge }, 0.2f, 0.3f, 0.3f, 0.6f);

            yield return WaitUntil(() => Step(boss) == "Dash" && boss.Object.transform.position.x > 0.3f, 4f, "첫 돌진 진행");
            Time.timeScale = 0f;
            yield return null;
            var frozenAt = boss.Object.transform.position;
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(Step(boss), Is.EqualTo("Dash"), "정지 중에는 단계가 넘어가지 않는다");
            Assert.That(Vector2.Distance(boss.Object.transform.position, frozenAt), Is.LessThan(0.01f), "정지 중에는 움직이지 않는다");
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "재개 후 끝까지 진행");
            Assert.That(Dashes(boss), Is.EqualTo(3));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_Death_DuringSecondDash_StopsEverything()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.ChainCharge });
            var lifecycle = boss.Lifecycle;
            var module = boss.Module;

            yield return WaitUntil(() => Dashes(boss) >= 2, 4f, "두 번째 돌진 시작");
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 예고 제거");
            Assert.That((int)Get(module, "DashesStarted"), Is.EqualTo(2));
            yield return new WaitForSeconds(1.5f);
            Assert.That((int)Get(module, "DashesStarted"), Is.EqualTo(2), "죽은 보스는 다음 돌진을 시작하지 않는다");
            Assert.That(boss.Finished, Is.Empty, "죽은 보스는 패턴을 끝까지 실행하지 않는다");
            Assert.That(Get(module, "Step").ToString(), Is.EqualTo("Idle"));
            if (boss.Object != null)
            {
                Assert.That(boss.Object.GetComponent<Rigidbody2D>().linearVelocity, Is.EqualTo(Vector2.zero), "죽은 보스는 멈춘다");
            }
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_WhileEntrancePlays_DoesNotStart_ThenStartsAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.ChainCharge }, 0.1f, 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.4f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(Dashes(boss), Is.Zero);

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_RunReset_CancelsPattern_AndRestartsCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.ChainCharge });
            yield return WaitUntil(() => Dashes(boss) >= 1, 4f, "첫 돌진 시작");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(boss.Object.GetComponent<Rigidbody2D>().linearVelocity.magnitude, Is.LessThan(3f), "돌진 속도(6)가 남지 않는다(추적이 다시 켜져 이속 2로 움직일 수 있다)");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_SoulForm_TakesNoDamage()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, new Vector2(2f, 0f), Quaternion.identity);
            var state = PlayerState();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.ChainCharge });

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "연속 돌진 종료");
            StopTicking(boss);

            Assert.That(Dashes(boss), Is.EqualTo(3));
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
        }

        // ---- 환경 공격과 함께 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_RunsTogetherWithEnvironmentHazard_WithoutInterference()
        {
            var origin = new Vector2(500f, 500f);
            var boundsObject = new GameObject("TestMapBounds");
            spawned.Add(boundsObject);
            var bounds = boundsObject.AddComponent(FindType("SoulShift.Core.MapBounds"));
            bounds.GetType().GetMethod("Configure").Invoke(bounds, new object[] { new Rect(400f, 400f, 200f, 200f), new Rect(410f, 410f, 180f, 180f) });

            CreatePlayer(origin + new Vector2(2f, 0f));
            var boss = SpawnBoss(origin, player.transform, new[] { BossPatternKind.ChainCharge });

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

            var sawBothTelegraphs = false;
            var end = Time.realtimeSinceStartup + 8f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                if (HasPatternTelegraph() && TelegraphsNamed(HazardTelegraphName).Any(t => t.activeInHierarchy)) sawBothTelegraphs = true;
                yield return null;
            }

            StopTicking(boss);
            Assert.That(Dashes(boss), Is.EqualTo(3), "환경 공격이 있어도 연속 돌진은 지정 횟수를 채운다");
            Assert.That(resolved, Is.GreaterThan(0), "연속 돌진이 진행되는 동안 환경 공격도 정상적으로 터진다");
            Assert.That(sawBothTelegraphs, Is.True, "패턴 예고와 환경 공격 예고는 서로 다른 객체로 동시에 존재한다");
        }
    }
}
#endif
