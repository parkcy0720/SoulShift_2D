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
    /// 보스 패턴 피해가 공격자(보스 GameObject)를 PlayerStateController.TakeDamage(amount, source)로 넘기는지 확인한다(#358, #381 반영).
    /// 방어·감소·반사 필터가 공격자를 알아야 하기 때문이다. 어셈블리 경계 때문에 리플렉션로 읽는다.
    /// </summary>
    public sealed class BossPatternAttackerPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private GameObject player;
        private Component state;

        /// <summary>PlayerStateController.Damaged 이벤트를 받는다. 결과 구조체 타입을 컴파일 시점에 몰라 제네릭 메서드로 연결한다.</summary>
        private sealed class Recorder
        {
            public readonly List<GameObject> Sources = new List<GameObject>();

            public void On<T>(T result)
            {
                var property = typeof(T).GetProperty("Source");
                Sources.Add((GameObject)property.GetValue(result));
            }
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            if (player != null) Object.Destroy(player);
            player = null;
        }

        private static Component Find(GameObject target, string typeName) =>
            target.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == typeName);

        private Recorder CreatePlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            state = Find(player, "PlayerStateController");
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);

            var recorder = new Recorder();
            var evt = state.GetType().GetEvent("Damaged");
            var resultType = evt.EventHandlerType.GetGenericArguments()[0];
            var handler = Delegate.CreateDelegate(evt.EventHandlerType, recorder, typeof(Recorder).GetMethod("On").MakeGenericMethod(resultType));
            evt.AddEventHandler(state, handler);
            return recorder;
        }

        private GameObject SpawnBoss(Vector2 position, Transform target, BossPatternKind kind, out Component controller)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(instance);
            Assert.That(instance.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target), Is.True);
            foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
            }

            controller = Find(instance, "BossPatternController");
            Assert.That(controller, Is.Not.Null);
            SetField(controller, "patternOrder", new[] { kind });
            SetField(controller, "cooldownSeconds", 0.2f);
            controller.GetType().GetMethod("Awake", Any).Invoke(controller, null);
            return instance;
        }

        private static void SetField(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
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

        [UnityTest, Timeout(30000)]
        public IEnumerator Charge_Hit_PassesBossAsAttacker()
        {
            var recorder = CreatePlayer(new Vector2(2f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, BossPatternKind.Charge, out _);

            yield return WaitUntil(() => recorder.Sources.Count > 0, 6f, "돌진 피해");

            Assert.That(recorder.Sources[0], Is.EqualTo(boss), "돌진 피해의 공격자는 보스");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Shockwave_Hit_PassesBossAsAttacker()
        {
            var recorder = CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, BossPatternKind.Shockwave, out _);

            yield return WaitUntil(() => recorder.Sources.Count > 0, 6f, "충격파 피해");

            Assert.That(recorder.Sources[0], Is.EqualTo(boss), "충격파 피해의 공격자는 보스");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainCharge_Hit_PassesBossAsAttacker()
        {
            var recorder = CreatePlayer(new Vector2(2f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, BossPatternKind.ChainCharge, out _);

            yield return WaitUntil(() => recorder.Sources.Count > 0, 8f, "연속 돌진 피해");

            Assert.That(recorder.Sources[0], Is.EqualTo(boss), "연속 돌진 피해의 공격자는 보스");
        }

        [UnityTest]
        public IEnumerator Radial_ProjectileHit_AfterBossDestroyed_KeepsAttackerWithoutErrors()
        {
            var recorder = CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, BossPatternKind.Radial, out var controller);
            controller.GetType().GetMethod("FireRadial", Any).Invoke(controller, null);
            var projectiles = Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None);
            Assert.That(projectiles, Is.Not.Empty);

            Object.DestroyImmediate(boss);
            Physics2D.SyncTransforms();
            foreach (var projectile in projectiles) projectile.Step(1f);

            Assert.That(recorder.Sources, Is.Not.Empty, "보스가 사라진 뒤에도 투사체 피해는 들어간다");
            Assert.That(recorder.Sources.All(s => s == null), Is.True, "공격자는 호출 시점에 잡은 보스이며 파괴된 상태로 전달된다");
            LogAssert.NoUnexpectedReceived();
            yield return null;
        }
    }
}
#endif
