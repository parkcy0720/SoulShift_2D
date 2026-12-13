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
    /// 보스 패턴 공통 기반(제안, 팀 합의 대기)의 공통 규칙: 게임 상태(게임 오버·클리어·타이틀) 정리, 추가 예고 API, 패턴 이벤트 순서.
    /// 패턴마다 새 테스트 파일을 만든다는 규칙에 따라 개별 패턴 테스트(BossChainChargePlayModeTests)와 분리했다.
    /// BossPatternController·GameFlow·Player는 Assembly-CSharp에 있어 리플렉션을 쓴다.
    /// </summary>
    public sealed class BossPatternFoundationPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string AreaTelegraph = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/Telegraph_Area.prefab";
        private const string PatternTelegraphName = "BossPatternTelegraph";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private GameObject player;
        private Type flowType;
        private Component flow;

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
            public readonly List<string> Events = new List<string>();
        }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            // 앞선 시험이 남긴 투사체가 static LiveCount에 섞이지 않게 시작 때도 비운다(#530).
            EnemyProjectile2D.DestroyAll();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var projectile in Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None)) Object.Destroy(projectile.gameObject);
            EnemyProjectile2D.DestroyAll();
            foreach (var t in Telegraphs()) Object.Destroy(t);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            if (player != null) Object.Destroy(player);
            player = null;
            flow = null;
        }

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

        private static GameObject[] Telegraphs() =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == PatternTelegraphName).Select(t => t.gameObject).ToArray();

        private static int ActiveTelegraphCount() => Telegraphs().Count(t => t.activeInHierarchy);

        private static Transform DummyTarget(Vector2 position) =>
            new GameObject("DummyTarget") { transform = { position = position } }.transform;

        private Boss SpawnBoss(Vector2 position, Transform target, BossPatternKind[] order, float cooldown = 0.2f)
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab), position, Quaternion.identity);
            spawned.Add(instance);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);
            foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
            }

            var boss = new Boss { Object = instance, Lifecycle = lifecycle, Controller = Find(instance, "BossPatternController") };
            Set(boss.Controller, "patternOrder", order);
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Controller, "chargeTelegraphSeconds", 0.2f);
            Set(boss.Controller, "chargeSeconds", 0.3f);
            Set(boss.Controller, "shockwaveTelegraphSeconds", 0.3f);
            var module = Find(instance, "BossChainChargePattern");
            Set(module, "chargeCount", 2);
            Set(module, "firstTelegraphSeconds", 0.2f);
            Set(module, "retelegraphSeconds", 0.2f);
            Set(module, "dashSeconds", 0.3f);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            var type = boss.Controller.GetType();
            type.GetEvent("PatternStarted").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(k => boss.Events.Add("S:" + k)));
            type.GetEvent("PatternActivated").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(k => boss.Events.Add("A:" + k)));
            type.GetEvent("PatternFinished").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(k => boss.Events.Add("F:" + k)));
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

        private static GameObject MakeExtra(Boss boss, Vector3 position)
        {
            var method = boss.Controller.GetType().GetMethod("CreateExtraTelegraph", Any);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AreaTelegraph);
            return (GameObject)method.Invoke(boss.Controller, new object[] { prefab, position, Quaternion.identity, Vector3.one });
        }

        private static int ExtraCount(Boss boss) => (int)Get(boss.Controller, "ExtraTelegraphCount");

        private static void StopTicking(Boss boss) => ((Behaviour)boss.Controller).enabled = false;

        // ---- 이벤트 순서 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Events_AreStartedActivatedFinished_OncePerPattern_ForEveryKind()
        {
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[]
            {
                BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave, BossPatternKind.ChainCharge
            });

            yield return WaitUntil(() => boss.Events.Count(e => e.StartsWith("F:")) >= 4, 15f, "패턴 4개 종료");
            StopTicking(boss);

            Assert.That(boss.Events.Take(12).ToArray(), Is.EqualTo(new[]
            {
                "S:Charge", "A:Charge", "F:Charge",
                "S:Radial", "A:Radial", "F:Radial",
                "S:Shockwave", "A:Shockwave", "F:Shockwave",
                "S:ChainCharge", "A:ChainCharge", "F:ChainCharge",
            }), "예고 시작 → 실행(판정) 시작 → 종료를 패턴마다 한 번씩, 모듈 패턴도 같은 시점");
        }

        // ---- 추가 예고(여러 개) ----

        [UnityTest]
        public IEnumerator ExtraTelegraphs_CanCoexist_AndAreIndependentOfTheSlot()
        {
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial }, 100f);
            var a = MakeExtra(boss, new Vector3(0f, 50f, 0f));
            var b = MakeExtra(boss, new Vector3(2f, 50f, 0f));
            var c = MakeExtra(boss, new Vector3(4f, 50f, 0f));
            yield return null;

            Assert.That(ExtraCount(boss), Is.EqualTo(3), "슬롯 1개 제한 없이 여러 개를 만든다");
            Assert.That(ActiveTelegraphCount(), Is.EqualTo(3));

            boss.Controller.GetType().GetMethod("ClearTelegraph", Any).Invoke(boss.Controller, null);
            Assert.That(ExtraCount(boss), Is.EqualTo(3), "슬롯 정리는 추가 예고를 지우지 않는다");

            boss.Controller.GetType().GetMethod("RemoveExtraTelegraph", Any).Invoke(boss.Controller, new object[] { b });
            yield return null;
            Assert.That(ExtraCount(boss), Is.EqualTo(2));
            Assert.That(a != null && c != null, Is.True);
            StopTicking(boss);
        }

        [UnityTest]
        public IEnumerator ExtraTelegraphs_WithEmptyPrefab_ReturnNull()
        {
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial }, 100f);
            var method = boss.Controller.GetType().GetMethod("CreateExtraTelegraph", Any);

            var result = method.Invoke(boss.Controller, new object[] { null, Vector3.zero, Quaternion.identity, Vector3.one });

            Assert.That(result, Is.Null);
            yield return null;
            StopTicking(boss);
        }

        [UnityTest]
        public IEnumerator ExtraTelegraphs_AreClearedOnDeath()
        {
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial }, 100f);
            MakeExtra(boss, new Vector3(0f, 50f, 0f));
            MakeExtra(boss, new Vector3(2f, 50f, 0f));
            yield return null;
            Assert.That(ActiveTelegraphCount(), Is.EqualTo(2));

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(ActiveTelegraphCount(), Is.Zero, "사망 시 추가 예고도 모두 지운다");
        }

        [UnityTest]
        public IEnumerator ExtraTelegraphs_AreClearedOnDisable()
        {
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial }, 100f);
            MakeExtra(boss, new Vector3(0f, 50f, 0f));
            MakeExtra(boss, new Vector3(2f, 50f, 0f));
            yield return null;

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            Assert.That(ActiveTelegraphCount(), Is.Zero, "컴포넌트가 꺼지면 추가 예고도 지운다");
        }

        [UnityTest]
        public IEnumerator ExtraTelegraphs_AreClearedOnRunReset_AndOnGameOver()
        {
            yield return CreateFlow();
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial }, 100f);
            MakeExtra(boss, new Vector3(0f, 50f, 0f));
            MakeExtra(boss, new Vector3(2f, 50f, 0f));
            yield return null;

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(ActiveTelegraphCount(), Is.Zero, "게임 오버에서 추가 예고를 지운다");

            MakeExtra(boss, new Vector3(0f, 50f, 0f));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(ActiveTelegraphCount(), Is.Zero, "새 런에서 추가 예고를 지운다");
            StopTicking(boss);
        }

        // ---- 게임 상태 정리 (기존 3패턴 포함) ----

        [UnityTest, Timeout(30000)]
        public IEnumerator GameOver_ClearsTelegraph_AndNewRunRestartsCooldown()
        {
            yield return CreateFlow();
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Shockwave, BossPatternKind.ChainCharge });
            yield return WaitUntil(() => ActiveTelegraphCount() > 0, 3f, "충격파 예고");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(ActiveTelegraphCount(), Is.Zero, "게임 오버에서 패턴 예고가 지워진다");

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"), "스케줄러 초기화는 새 런에서");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator GameOver_ClearsRadialProjectiles()
        {
            yield return CreateFlow();
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial });
            yield return WaitUntil(() => EnemyProjectile2D.LiveCount == 8, 10f, "투사체 8발");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(EnemyProjectile2D.LiveCount, Is.Zero, "게임 오버에서 남은 투사체가 지워진다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Clear_ClearsTelegraph()
        {
            yield return CreateFlow();
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Shockwave });
            yield return WaitUntil(() => ActiveTelegraphCount() > 0, 3f, "충격파 예고");

            Assert.That(flowType.GetMethod("Clear").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(ActiveTelegraphCount(), Is.Zero, "클리어에서 패턴 예고가 지워진다");
            StopTicking(boss);
        }
    }
}
#endif
