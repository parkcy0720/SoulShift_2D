#if UNITY_EDITOR
using System;
using System.Collections;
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
    /// 보스 패턴이 기절·둔화에 반응하는지 Boss_Final 프리팹으로 확인한다. 보스는 기본이 기절 면역이라
    /// 테스트에서는 면역을 풀어 BossPatternController의 정지 로직(패턴 시간 정지, 끝나면 이어서 진행, EnemyBrain2D on/off와 충돌 없음)을 검증한다.
    /// </summary>
    public sealed class BossStatusEffectsPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private GameObject boss;
        private GameObject target;
        private Component controller;
        private int started;
        private int finished;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            started = 0;
            finished = 0;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (boss != null) Object.Destroy(boss);
            if (target != null) Object.Destroy(target);
            foreach (var projectile in Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(projectile.gameObject);
            }

            foreach (var telegraph in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)
                         .Where(r => r.name == "BossPatternTelegraph"))
            {
                Object.Destroy(telegraph.gameObject);
            }
        }

        private void SpawnBoss(string pattern, bool removeImmunity)
        {
            target = new GameObject("DummyTarget") { transform = { position = new Vector2(30f, 0f) } };
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            boss = Object.Instantiate(prefab, Vector2.zero, Quaternion.identity);
            Assert.That(boss.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target.transform), Is.True);
            foreach (var behaviour in boss.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
            }

            if (removeImmunity) boss.GetComponent<EnemyStatusEffects>().SetImmunity(false, false);

            controller = boss.GetComponents<Component>().First(c => c != null && c.GetType().Name == "BossPatternController");
            var kindType = controller.GetType().GetField("patternOrder", Any).FieldType.GetElementType();
            var order = Array.CreateInstance(kindType, 1);
            order.SetValue(Enum.Parse(kindType, pattern), 0);
            Set("patternOrder", order);
            Set("cooldownSeconds", 0.2f);
            Set("chargeTelegraphSeconds", 0.2f);
            Set("chargeSeconds", 1f);
            Set("shockwaveTelegraphSeconds", 0.2f);
            // 시간 값은 Awake에서 스케줄러로 옮겨지므로 값을 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            controller.GetType().GetMethod("Awake", Any).Invoke(controller, null);

            Subscribe("PatternStarted", () => started++);
            Subscribe("PatternFinished", () => finished++);
        }

        private void Set(string field, object value) => controller.GetType().GetField(field, Any).SetValue(controller, value);

        private void Subscribe(string eventName, Action handler)
        {
            var info = controller.GetType().GetEvent(eventName);
            var parameter = System.Linq.Expressions.Expression.Parameter(info.EventHandlerType.GetMethod("Invoke").GetParameters()[0].ParameterType);
            var lambda = System.Linq.Expressions.Expression.Lambda(
                info.EventHandlerType,
                System.Linq.Expressions.Expression.Invoke(System.Linq.Expressions.Expression.Constant(handler)),
                parameter).Compile();
            info.AddEventHandler(controller, lambda);
        }

        [UnityTest]
        public IEnumerator Pattern_FreezesWhileStunned_ThenResumes()
        {
            SpawnBoss("Shockwave", true);
            var effects = boss.GetComponent<EnemyStatusEffects>();
            Assert.That(effects.ApplyStun(1.2f), Is.True);

            yield return new WaitForSeconds(0.9f);
            Assert.That(started, Is.EqualTo(0), "기절 중에는 패턴이 시작하지 않는다");

            yield return new WaitForSeconds(1.5f);
            Assert.That(started, Is.GreaterThanOrEqualTo(1), "기절이 끝나면 패턴이 이어진다");
        }

        [UnityTest]
        public IEnumerator Charge_FreezesWhileStunned_AndBrainToggleDoesNotFightIt()
        {
            SpawnBoss("Charge", true);
            var effects = boss.GetComponent<EnemyStatusEffects>();
            var body = boss.GetComponent<Rigidbody2D>();

            // 돌진이 시작(예고 0.2초 뒤 실행)한 뒤 도중에 기절시킨다.
            float end = Time.realtimeSinceStartup + 3f;
            while (started == 0 && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSeconds(0.45f);
            Assert.That(body.linearVelocity.x, Is.GreaterThan(1f), "돌진 중");

            effects.ApplyStun(0.6f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            float frozenX = boss.transform.position.x;
            yield return new WaitForSeconds(0.4f);
            Assert.That(boss.transform.position.x, Is.EqualTo(frozenX).Within(0.05f), "기절 중에는 돌진이 멈춘다");

            yield return new WaitForSeconds(2.5f);
            Assert.That(finished, Is.GreaterThanOrEqualTo(1), "기절이 끝나면 패턴이 끝까지 진행된다");
            Assert.That(boss.GetComponent<EnemyBrain2D>().enabled, Is.True, "패턴이 끝나면 EnemyBrain2D가 다시 켜진다");
        }

        [UnityTest]
        public IEnumerator Charge_IsSlowedByHalf()
        {
            SpawnBoss("Charge", false);
            var effects = boss.GetComponent<EnemyStatusEffects>();
            Assert.That(effects.ApplySlow(0.5f, 10f), Is.True, "보스는 둔화를 받는다");
            var speed = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.MoveSpeed;
            float full = speed * 3f * 1f;

            float end = Time.realtimeSinceStartup + 5f;
            while (finished == 0 && Time.realtimeSinceStartup < end) yield return null;

            Assert.That(finished, Is.GreaterThanOrEqualTo(1));
            Assert.That(boss.transform.position.x, Is.InRange(full * 0.3f, full * 0.7f), "돌진 거리가 절반 안팎");
        }
    }
}
#endif
