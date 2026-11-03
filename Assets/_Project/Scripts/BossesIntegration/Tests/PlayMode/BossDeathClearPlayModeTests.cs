using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 실제 프레임 루프의 BossDirector가 사망·등장 연출과 맞물리는지 확인한다(#237).
    /// 최종 보스 사망 → 연출이 끝난 뒤에만 GameFlow.Clear(), 그 사이 시간은 멈추지 않는다. 새 런이면 연출을 건너뛰고 즉시 정리하며 클리어도 오지 않는다.
    /// 보스는 사망 연출·등장 컴포넌트를 단 테스트용 템플릿을 쓴다(실제 프리팹의 연결은 BossLifeCyclePlayModeTests가 확인).
    /// GameFlow·RunClock·BossDirector·BossEntrance는 Assembly-CSharp에 있어 리플렉션으로 다룬다.
    /// </summary>
    public sealed class BossDeathClearPlayModeTests
    {
        private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const float DeathClip = 0.3f;
        private const float DeathHold = 0.2f;

        private readonly List<Object> created = new List<Object>();
        private Component gameFlow;
        private Component runClock;
        private IBossDirector director;
        private GameObject prefabTemplate;
        private readonly List<int> spawned = new List<int>();
        private readonly List<int> defeated = new List<int>();

        [SetUp]
        public void SetUp()
        {
            spawned.Clear();
            defeated.Clear();
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in created) if (obj != null) Object.DestroyImmediate(obj);
            created.Clear();
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.DestroyImmediate(actor.gameObject);
            foreach (var fx in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "BossSpriteFx")) Object.DestroyImmediate(fx.gameObject);
            Time.timeScale = 1f;
        }

        private static string State(Component flow) => flow.GetType().GetProperty("State", AnyInstance).GetValue(flow).ToString();

        private GameObject FinalBoss() => Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)
            .Where(l => l.Definition != null && l.Definition.Id == "test.boss.final").Select(l => l.gameObject).FirstOrDefault();

        private IEnumerator SpawnFinalBoss(bool withEntrance)
        {
            Build(withEntrance);
            Assert.IsTrue((bool)Call(gameFlow, "StartGame"));
            yield return WaitUntil(() => spawned.Count >= 1, 5f);
            if (withEntrance) yield break;
            yield return null;
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator FinalBossDeath_ClearsOnlyAfterPresentationEnds_WhileTimeKeepsRunning()
        {
            yield return SpawnFinalBoss(false);
            var boss = FinalBoss();
            var lifecycle = boss.GetComponent<EnemyLifecycle2D>();
            lifecycle.ApplyDamage(10000f);
            var diedAt = Time.time;

            Assert.AreEqual("Play", State(gameFlow), "HP 0 순간에는 아직 클리어하지 않는다(연출이 가려진다)");
            Assert.AreEqual(1f, Time.timeScale, "연출 중 시간이 멈추지 않는다");
            Assert.AreEqual(new[] { 0 }, defeated.ToArray(), "보상은 처치 순간 그대로 알린다");
            Assert.IsTrue(boss != null, "본체가 연출 동안 남아 있다");

            yield return new WaitForSecondsRealtime(DeathClip * 0.5f);
            Assert.AreEqual("Play", State(gameFlow));
            Assert.IsTrue(boss != null);

            yield return WaitUntil(() => State(gameFlow) == "Clear", 3f);
            Debug.Log($"[BossLife] 최종 보스 사망 → 클리어까지 {Time.time - diedAt:F2}s (기대 {DeathClip + DeathHold:F2})");
            Assert.AreEqual(DeathClip + DeathHold, Time.time - diedAt, 0.15f);
            yield return null;
            Assert.IsTrue(boss == null, "클리어 전에 본체가 정리됐다");
            Assert.AreEqual(1, defeated.Count);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator NewRunDuringDeath_DestroysBodyImmediately_AndNeverClears()
        {
            yield return SpawnFinalBoss(false);
            var boss = FinalBoss();
            boss.GetComponent<EnemyLifecycle2D>().ApplyDamage(10000f);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.IsTrue(boss != null);

            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.IsTrue(boss == null, "새 런이면 사망 연출을 건너뛰고 즉시 정리한다");
            Assert.IsNull(FinalBoss());

            yield return new WaitForSecondsRealtime(DeathClip + DeathHold + 0.3f);
            Assert.AreEqual("Play", State(gameFlow), "대기 중이던 클리어 알림은 취소된다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PauseDuringDeath_DelaysClear_ThenResumes()
        {
            yield return SpawnFinalBoss(false);
            var boss = FinalBoss();
            boss.GetComponent<EnemyLifecycle2D>().ApplyDamage(10000f);
            yield return new WaitForSecondsRealtime(0.1f);
            Call(gameFlow, "Pause");
            Assert.AreEqual(0f, Time.timeScale);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.AreEqual("Pause", State(gameFlow));
            Assert.IsTrue(boss != null, "일시정지 중에는 정리되지 않는다");

            Call(gameFlow, "Resume");
            yield return WaitUntil(() => State(gameFlow) == "Clear", 3f);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PlayerGameOverDuringDeath_DoesNotClear()
        {
            yield return SpawnFinalBoss(false);
            var boss = FinalBoss();
            boss.GetComponent<EnemyLifecycle2D>().ApplyDamage(10000f);
            yield return new WaitForSecondsRealtime(0.05f);
            Call(gameFlow, "GameOver");
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.AreEqual("GameOver", State(gameFlow), "게임 오버 뒤에는 연출이 끝나도 클리어로 바뀌지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Entrance_StartsOnSpawn_InvulnerableUntilDone_ThenRestored()
        {
            yield return SpawnFinalBoss(true);
            var boss = FinalBoss();
            var lifecycle = boss.GetComponent<EnemyLifecycle2D>();
            var entrance = boss.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossEntrance");
            Assert.IsTrue((bool)entrance.GetType().GetProperty("IsPlaying").GetValue(entrance), "생성 직후 등장 연출이 시작된다");
            Assert.IsFalse(lifecycle.ApplyDamage(10000f), "등장 중에는 피해를 무시한다");
            Assert.IsTrue(lifecycle.Health.IsAlive);

            yield return WaitUntil(() => !(bool)entrance.GetType().GetProperty("IsPlaying").GetValue(entrance), 3f);
            Assert.IsTrue(boss.GetComponent<Collider2D>().enabled, "끝나면 충돌체 복구");
            Assert.IsTrue(lifecycle.ApplyDamage(10000f), "끝나면 피해를 받는다");
            Assert.AreEqual(1, spawned.Count);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator NewRunDuringEntrance_DestroysBossAndLeavesNoFx()
        {
            yield return SpawnFinalBoss(true);
            var boss = FinalBoss();
            Call(gameFlow, "GameOver");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.IsTrue(boss == null);
            Assert.AreEqual(0, Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name == "BossSpriteFx"), "등장 FX가 남지 않는다");
        }

        // ── 구성 ───────────────────────────────────────────────────────

        private void Build(bool withEntrance)
        {
            prefabTemplate = new GameObject("BossTemplate (test)");
            created.Add(prefabTemplate);
            prefabTemplate.transform.position = new Vector3(9000f, 9000f, 0f);
            prefabTemplate.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
            prefabTemplate.AddComponent<CircleCollider2D>();
            prefabTemplate.AddComponent<EnemyHealth>();
            prefabTemplate.AddComponent<EnemyBrain2D>();
            prefabTemplate.AddComponent<EnemyCorpse>();
            prefabTemplate.AddComponent<EnemyLifecycle2D>().Configure(CreateEnemyDefinition("test.warrior", 100f, true));
            prefabTemplate.AddComponent<BossDeathSequence>().Configure(DeathClip, DeathHold);
            if (withEntrance) prefabTemplate.AddComponent(CoreType("SoulShift.Integration.BossEntrance"));

            var final = CreateBoss(0, true, 1000f);

            var flowObject = Inactive("GameFlow");
            var flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            Set(flow, "logTransitions", false);
            flowObject.SetActive(true);
            gameFlow = flow;

            var clockObject = Inactive("RunClock");
            var clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            Set(clock, "gameFlow", gameFlow);
            Set(clock, "debugTimeScale", 600f);
            clockObject.SetActive(true);
            runClock = clock;

            var directorObject = Inactive("BossDirector");
            var component = directorObject.AddComponent(CoreType("SoulShift.Bosses.BossDirector"));
            Set(component, "gameFlow", gameFlow);
            Set(component, "runClock", runClock);
            Set(component, "bosses", new[] { final });
            directorObject.SetActive(true);
            director = (IBossDirector)component;
            director.BossSpawned += (index, _) => spawned.Add(index);
            director.BossDefeated += (index, coin, hp) => defeated.Add(index);
        }

        private GameObject Inactive(string name)
        {
            var go = new GameObject(name + " (test)");
            go.SetActive(false);
            created.Add(go);
            return go;
        }

        private BossDefinition CreateBoss(int index, bool isFinal, float hp)
        {
            var boss = ScriptableObject.CreateInstance<BossDefinition>();
            created.Add(boss);
            Set(boss, "enemy", CreateEnemyDefinition("test.boss.final", hp, false));
            Set(boss, "spawnIndex", index);
            Set(boss, "isFinal", isFinal);
            Set(boss, "prefab", prefabTemplate);
            return boss;
        }

        private EnemyDefinition CreateEnemyDefinition(string id, float hp, bool leavesCorpse)
        {
            var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            created.Add(definition);
            Set(definition, "id", id);
            Set(definition, "maxHealth", hp);
            Set(definition, "moveSpeed", 0f);
            Set(definition, "alwaysChase", true);
            Set(definition, "leavesPossessableCorpse", leavesCorpse);
            return definition;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds)
        {
            var start = Time.realtimeSinceStartup;
            while (!condition() && Time.realtimeSinceStartup - start < timeoutSeconds) yield return null;
            Assert.IsTrue(condition(), "시간 안에 조건이 충족되지 않았다.");
        }

        private static Type CoreType(string name)
        {
            var type = Type.GetType($"{name}, Assembly-CSharp");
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

        private static object Call(object target, string method, params object[] args)
        {
            var info = target.GetType().GetMethod(method, AnyInstance, null, Array.ConvertAll(args, a => a.GetType()), null);
            Assert.IsNotNull(info, method);
            return info.Invoke(target, args);
        }
    }
}
