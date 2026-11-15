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
    /// 영혼 사냥꾼 나선형 탄막(#360, 제안, 팀 합의 대기)을 실제 Boss_Final·Player 프리팹으로 확인한다.
    /// BossPatternController·BossSpiralBarragePattern·BossSpiralProjectileFirer·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 기존 패턴 회귀는 BossPatternPlayModeTests·BossChainChargePlayModeTests가 그대로 맡는다(이 파일은 그 테스트를 바꾸지 않는다).
    /// 시간은 짧게 줄인 값(쿨다운·예고·발사 간격)으로 돌린다. 접촉 근접 공격은 패턴 피해와 섞이지 않도록 꺼서 격리한다.
    /// </summary>
    public sealed class BossSpiralBarragePlayModeTests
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
            public Component Firer;
            public readonly List<string> Events = new List<string>();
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
            int arms = 2, int volleys = 4, float interval = 0.1f, float step = 30f, float telegraph = 0.4f, float end = 0.2f,
            float damage = 1f, float cooldown = 0.2f)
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
                Module = Find(instance, "BossSpiralBarragePattern"),
                Firer = Find(instance, "BossSpiralProjectileFirer")
            };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Final에 BossPatternController가 있어야 한다");
            Assert.That(boss.Module, Is.Not.Null, "Boss_Final에 BossSpiralBarragePattern이 있어야 한다");
            Assert.That(boss.Firer, Is.Not.Null, "Boss_Final에 BossSpiralProjectileFirer가 있어야 한다");
            Set(boss.Controller, "patternOrder", order);
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Module, "armCount", arms);
            Set(boss.Module, "volleyCount", volleys);
            Set(boss.Module, "intervalSeconds", interval);
            Set(boss.Module, "stepDegrees", step);
            Set(boss.Module, "telegraphSeconds", telegraph);
            Set(boss.Module, "endSeconds", end);
            Set(boss.Module, "damageMultiplier", damage);
            // 값은 Awake에서 모듈·스케줄러로 옮겨지므로 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            Action<BossPatternKind> started = kind => boss.Events.Add("S" + (int)kind);
            Action<BossPatternKind> activated = kind => boss.Events.Add("A" + (int)kind);
            Action<BossPatternKind> finished = kind => { boss.Events.Add("F" + (int)kind); boss.Finished.Add(kind); };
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

        private static int Volleys(Boss boss) => (int)Get(boss.Module, "VolleysFired");

        private static int TotalFired(Boss boss) => (int)Get(boss.Firer, "TotalFired");

        private static string Step(Boss boss) => Get(boss.Module, "Step").ToString();

        private static int ExtraTelegraphs(Boss boss) => (int)Get(boss.Controller, "ExtraTelegraphCount");

        private static EnemyProjectile2D[] LiveProjectiles() =>
            Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None).Where(p => p.gameObject.activeInHierarchy).ToArray();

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

        private static readonly BossPatternKind[] Spiral = { BossPatternKind.SpiralBarrage };

        // ---- 구조 ----

        [Test]
        public void FinalBossPrefab_HasModuleAndFirer_AndOrderKeepsTheExistingFourPatternsFirst()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, "BossSpiralBarragePattern"), Is.Not.Null);
            Assert.That(Find(prefab, "BossSpiralProjectileFirer"), Is.Not.Null);
            Assert.That(Get(Find(prefab, "BossSpiralProjectileFirer"), "projectilePrefab"), Is.Not.Null, "발사 컴포넌트에 투사체 프리팹이 연결돼 있어야 한다");

            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            // 영혼 흡수(#359)·분신(#361) 등 다른 모듈도 뒤에 더해지므로 앞 4개만 고정하고 나선형 탄막은 포함 여부만 본다.
            Assert.That(order.Take(4).ToArray(), Is.EqualTo(new[]
            {
                BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave, BossPatternKind.ChainCharge
            }), "기존 4패턴 순서는 그대로");
            Assert.That(order.Count(k => k == BossPatternKind.SpiralBarrage), Is.EqualTo(1), "나선형 탄막이 순서에 한 번 들어 있다(임시, TBD)");
            Assert.That((int)BossPatternKind.SpiralBarrage, Is.EqualTo(102));
        }

        [Test]
        public void MidBossAndNormalEnemyPrefabs_HaveNoSpiralModule()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.That(Find(prefab, "BossSpiralBarragePattern"), Is.Null, path);
                Assert.That(Find(prefab, "BossSpiralProjectileFirer"), Is.Null, path);
            }
        }

        [Test]
        public void SetupMethod_IsIdempotent_AndDoesNotChangeThePrefab()
        {
            var setup = FindType("SoulShift.IntegrationEditor.BossSpiralPatternSetup");
            var before = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab).GetComponents<Component>().Count(c => c != null);

            setup.GetMethod("Setup").Invoke(null, null);
            setup.GetMethod("Setup").Invoke(null, null);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(prefab.GetComponents<Component>().Count(c => c != null), Is.EqualTo(before), "여러 번 실행해도 컴포넌트가 늘지 않는다");
            Assert.That(prefab.GetComponents<Component>().Count(c => c != null && c.GetType().Name == "BossSpiralBarragePattern"), Is.EqualTo(1));
            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            Assert.That(order.Count(k => k == BossPatternKind.SpiralBarrage), Is.EqualTo(1), "순서에 한 번만 들어 있다");
        }

        // ---- 예고 → 발사 → 종료 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_TelegraphsFirst_ThenFiresEveryVolley_AndEndsOnce_WithEventOrder()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, arms: 2, volleys: 4);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => ExtraTelegraphs(boss) > 0, 2f, "예고");
            Assert.That(ExtraTelegraphs(boss), Is.EqualTo(2), "팔마다 예고 선이 하나씩 뜬다");
            Assert.That(TotalFired(boss), Is.Zero, "예고 중에는 탄을 쏘지 않는다");
            Assert.That(Volleys(boss), Is.Zero);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "나선형 탄막 종료");

            Assert.That(Volleys(boss), Is.EqualTo(0), "종료 뒤 상태는 처음으로 돌아간다");
            Assert.That(TotalFired(boss), Is.EqualTo(8), "발사 4회 × 팔 2개 = 탄 8발");
            Assert.That(boss.Events, Is.EqualTo(new[] { "S102", "A102", "F102" }), "PatternStarted → PatternActivated → PatternFinished를 한 번씩");
            Assert.That(HasPatternTelegraph(), Is.False, "끝나면 예고가 남지 않는다");
            Assert.That(ExtraTelegraphs(boss), Is.Zero);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_Telegraph_IsGoneOnceActive_AndNoTelegraphDuringBarrage()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, volleys: 6, interval: 0.15f);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            var framesWithTelegraphWhileFiring = 0;
            var end = Time.realtimeSinceStartup + 6f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                if (Step(boss) == "Firing" && HasPatternTelegraph()) framesWithTelegraphWhileFiring++;
                yield return null;
            }

            StopTicking(boss);
            Assert.That(framesWithTelegraphWhileFiring, Is.Zero, "실행이 시작되면 컨트롤러가 예고를 지운다(그 뒤에는 탄이 방향을 보여 준다)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_ShotsRotateByStepPerVolley_ArmsEvenlySpaced_AndStartAtThePlayer()
        {
            CreatePlayer(new Vector2(0f, 40f));
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, arms: 2, volleys: 4, step: 30f, interval: 0.05f);

            // 컨트롤러를 끄면 탄도 지워지므로 끄지 않고 종료 직후에 읽는다(다음 패턴 예고가 0.4초 걸려 새 탄은 없다).
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "나선형 탄막 종료");

            float startAngle = (float)Get(boss.Module, "startAngle");
            Assert.That(startAngle, Is.EqualTo(90f).Within(0.5f), "시작 각도는 예고 때 플레이어 방향(+y)이다");
            var expected = new List<float>();
            for (int v = 0; v < 4; v++)
            {
                for (int a = 0; a < 2; a++) expected.Add(Mathf.Repeat(BossSpiralMath.ArmAngle(startAngle, v, 30f, a, 2, true), 360f));
            }

            var actual = LiveProjectiles()
                .Select(p => Mathf.Repeat(Mathf.Atan2(p.Direction.y, p.Direction.x) * Mathf.Rad2Deg, 360f)).OrderBy(x => x).ToList();
            expected.Sort();
            Assert.That(actual.Count, Is.EqualTo(8), "아직 날아가는 탄 8발(플레이어가 멀어 맞지 않는다)");
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.That(Mathf.DeltaAngle(actual[i], expected[i]), Is.EqualTo(0f).Within(0.5f), "각도 " + i);
            }

            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_EachBulletDamagesOnce_AtScaledDamage()
        {
            CreatePlayer(new Vector2(2f, 0f));
            float before = PlayerHp();
            // 회전 0도·팔 1개: 모든 탄이 플레이어를 향한다. 탄 하나가 한 번 닿으면 사라지므로 피해는 탄 수만큼이다.
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, arms: 1, volleys: 3, step: 0f, interval: 0.8f, damage: 0.5f, telegraph: 2.5f); // 빙의 직후 무적에 첫 탄이 가려지지 않도록 예고와 간격을 길게 둔다
            // 컨트롤러를 끄면 날아가는 탄도 지워지므로 탄이 다 맞을 때까지 끄지 않는다.

            yield return WaitUntil(() => boss.Finished.Count == 1, 15f, "나선형 탄막 종료");
            yield return WaitUntil(() => LiveProjectiles().Length == 0, 3f, "탄이 모두 맞고 사라짐");

            StopTicking(boss);
            Assert.That(TotalFired(boss), Is.EqualTo(3));
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedHit() * 0.5f * 3f).Within(0.01f), "탄마다 피해 1회(공격력 × 0.5)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_SoulForm_TakesNoDamage_ButPatternRunsNormally()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, new Vector2(2f, 0f), Quaternion.identity);
            var state = PlayerState();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, arms: 1, volleys: 3, step: 0f, interval: 0.15f);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "나선형 탄막 종료");
            StopTicking(boss);

            Assert.That(TotalFired(boss), Is.EqualTo(3), "영혼이어도 연출과 발사는 그대로 진행된다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
        }

        // ---- 피해 출처(#381 attacker) ----

        private sealed class DamageSink
        {
            public readonly List<GameObject> Sources = new List<GameObject>();

            public void On<T>(T result) => Sources.Add((GameObject)typeof(T).GetProperty("Source").GetValue(result));
        }

        private DamageSink SubscribeDamaged()
        {
            var state = PlayerState();
            var evt = state.GetType().GetEvent("Damaged");
            var sink = new DamageSink();
            var resultType = evt.EventHandlerType.GetGenericArguments()[0];
            var handler = Delegate.CreateDelegate(evt.EventHandlerType, sink, typeof(DamageSink).GetMethod("On").MakeGenericMethod(resultType));
            evt.AddEventHandler(state, handler);
            return sink;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_Damage_ReportsBossAsAttacker()
        {
            CreatePlayer(new Vector2(2f, 0f));
            var sink = SubscribeDamaged();
            // 빙의 직후 무적에 첫 탄이 가려지지 않도록 예고를 길게 둔다.
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, arms: 1, volleys: 2, step: 0f, interval: 0.3f, telegraph: 2.5f);

            yield return WaitUntil(() => boss.Finished.Count == 1, 15f, "나선형 탄막 종료");
            yield return WaitUntil(() => LiveProjectiles().Length == 0, 3f, "탄이 모두 맞고 사라짐");
            StopTicking(boss);

            Assert.That(sink.Sources.Count, Is.GreaterThan(0), "피해가 들어와야 한다");
            Assert.That(sink.Sources.All(s => s == boss.Object), Is.True, "Damaged.Source는 보스여야 한다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_BossDestroyedAfterFiring_NoExceptionAndBulletsCleared()
        {
            CreatePlayer(new Vector2(30f, 0f)); // 멀리 둬서 탄이 맞기 전에 보스를 지운다
            var sink = SubscribeDamaged();
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, arms: 1, volleys: 6, step: 0f, interval: 0.05f, telegraph: 0.2f);

            yield return WaitUntil(() => TotalFired(boss) >= 2, 6f, "탄 발사");
            Object.Destroy(boss.Object);
            yield return null;
            yield return null;
            yield return new WaitForSeconds(0.3f);

            // 보스 파괴 뒤 탄 콜백이 gameObject를 읽어 MissingReferenceException이 나면 Unity 테스트가 로그 오류로 실패한다.
            Assert.That(LiveProjectiles().Length, Is.EqualTo(0), "보스가 파괴되면 탄도 사라진다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "파괴 뒤에는 피해가 없다");
            Assert.That(sink.Sources.Count, Is.EqualTo(0));
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_Pause_FreezesVolleysAndBullets_ThenResumes()
        {
            CreatePlayer(new Vector2(0f, 40f));
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, arms: 1, volleys: 8, interval: 0.15f, step: 20f);

            yield return WaitUntil(() => Volleys(boss) >= 2, 4f, "발사 진행");
            Time.timeScale = 0f;
            yield return null;
            var volleysAt = Volleys(boss);
            var bullet = LiveProjectiles().First();
            var bulletAt = bullet.transform.position;
            yield return new WaitForSecondsRealtime(0.6f);

            Assert.That(Volleys(boss), Is.EqualTo(volleysAt), "정지 중에는 발사가 늘지 않는다");
            Assert.That(Vector2.Distance(bullet.transform.position, bulletAt), Is.LessThan(0.01f), "정지 중에는 탄도 멈춘다");
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "재개 후 끝까지 진행");
            Assert.That(TotalFired(boss), Is.EqualTo(8));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_Death_DuringBarrage_ClearsBulletsAndTelegraph_AndStopsFiring()
        {
            CreatePlayer(new Vector2(0f, 40f));
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, volleys: 12, interval: 0.1f);
            var lifecycle = boss.Lifecycle;
            var module = boss.Module;
            var firer = boss.Firer;

            yield return WaitUntil(() => Volleys(boss) >= 3, 4f, "발사 진행");
            Assert.That(LiveProjectiles().Length, Is.GreaterThan(0));
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(LiveProjectiles().Length, Is.Zero, "사망 시 남은 탄 제거");
            Assert.That(HasPatternTelegraph(), Is.False);
            var fired = (int)Get(firer, "TotalFired");
            yield return new WaitForSeconds(1f);
            Assert.That((int)Get(firer, "TotalFired"), Is.EqualTo(fired), "죽은 보스는 더 쏘지 않는다");
            Assert.That(boss.Finished, Is.Empty, "죽은 보스는 패턴을 끝까지 실행하지 않는다");
            Assert.That(Get(module, "Step").ToString(), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_Death_DuringTelegraph_RemovesArmTelegraphs()
        {
            CreatePlayer(new Vector2(0f, 40f));
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, telegraph: 1.5f);

            yield return WaitUntil(() => ExtraTelegraphs(boss) > 0, 3f, "예고");
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 예고 제거");
            Assert.That(TotalFired(boss), Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_RunReset_CancelsPattern_ClearsBullets_AndRestartsCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(0f, 40f));
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, volleys: 12, interval: 0.1f);
            yield return WaitUntil(() => Volleys(boss) >= 3, 4f, "발사 진행");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(LiveProjectiles().Length, Is.Zero, "게임 오버에서 탄 제거");
            Assert.That(HasPatternTelegraph(), Is.False, "게임 오버에서 예고 제거");
            Assert.That(Step(boss), Is.EqualTo("Idle"), "게임 오버에서 모듈 취소");

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(LiveProjectiles().Length, Is.Zero);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_Disable_ClearsBulletsAndTelegraph()
        {
            CreatePlayer(new Vector2(0f, 40f));
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, volleys: 12, interval: 0.1f);
            yield return WaitUntil(() => Volleys(boss) >= 2, 4f, "발사 진행");

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            Assert.That(LiveProjectiles().Length, Is.Zero, "컨트롤러가 꺼지면 탄도 지운다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Spiral_WhileEntrancePlays_DoesNotStart_ThenStartsAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, Spiral, telegraph: 0.1f, cooldown: 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.4f);
            Assert.That(boss.Events, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(TotalFired(boss), Is.Zero);

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Events.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            StopTicking(boss);
        }

        // ---- 기존 패턴과 함께 ----

        [UnityTest, Timeout(60000)]
        public IEnumerator FullCycle_RunsTheExistingFourPatternsThenSpiral_InOrder_WithoutLeftovers()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var order = new[]
            {
                BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave, BossPatternKind.ChainCharge, BossPatternKind.SpiralBarrage
            };
            var boss = SpawnBoss(Vector2.zero, player.transform, order, volleys: 3, interval: 0.05f, telegraph: 0.1f, end: 0.1f, cooldown: 0.1f);
            Set(boss.Controller, "chargeTelegraphSeconds", 0.1f);
            Set(boss.Controller, "chargeSeconds", 0.2f);
            Set(boss.Controller, "shockwaveTelegraphSeconds", 0.1f);
            var chain = Find(boss.Object, "BossChainChargePattern");
            Set(chain, "firstTelegraphSeconds", 0.1f);
            Set(chain, "retelegraphSeconds", 0.1f);
            Set(chain, "dashSeconds", 0.2f);
            Set(chain, "chargeCount", 2);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            Action<BossPatternKind> stop = kind => { if (kind == BossPatternKind.SpiralBarrage) StopTicking(boss); };
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count >= 5, 20f, "5개 패턴 한 바퀴");

            Assert.That(boss.Finished.Take(5).ToArray(), Is.EqualTo(order), "기존 4패턴 뒤에 나선형 탄막이 오고 순서가 바뀌지 않는다");
            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That(ExtraTelegraphs(boss), Is.Zero);
        }
    }
}
#endif
