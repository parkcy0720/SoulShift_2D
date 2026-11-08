#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>AD-Q10 임시안(제안, 팀 합의 대기): 일반 적 4종 우회 접근, 잡몹·보스 직선.</summary>
    public sealed class EnemyChasePlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private Transform target;

        public static string[] DetourNames => new[] { "Enemy_Warrior", "Enemy_Mage", "Enemy_Assassin", "Enemy_Golem" };

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            target = new GameObject("DummyTarget").transform;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(actor.gameObject);
            }

            Object.Destroy(target.gameObject);
            EnemyProjectile2D.DestroyAll();
        }

        private EnemyLifecycle2D Spawn(string name, Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + name + ".prefab");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            lifecycle.SetTarget(target);
            return lifecycle;
        }

        private float TurnAngle(EnemyLifecycle2D e)
        {
            var velocity = e.GetComponent<Rigidbody2D>().linearVelocity;
            return Vector2.Angle(velocity, (Vector2)target.position - (Vector2)e.transform.position);
        }

        [UnityTest]
        public IEnumerator DetourEnemies_StillReachAttackRange([ValueSource(nameof(DetourNames))] string name)
        {
            var enemy = Spawn(name, new Vector2(9f, 0f));
            var range = enemy.Definition.AttackRange;
            var deadline = Time.time + 20f;
            while (enemy.Brain.State != EnemyAiState.Attacking && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(enemy.Brain.State, Is.EqualTo(EnemyAiState.Attacking), name);
            Assert.That(Vector2.Distance(enemy.transform.position, target.position), Is.LessThanOrEqualTo(range + 0.2f), name);
        }

        [UnityTest]
        public IEnumerator SeveralEnemies_ApproachFromDifferentDirections()
        {
            var list = Enumerable.Range(0, 6).Select(_ => Spawn("Enemy_Warrior", new Vector2(10f, 0f))).ToList();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            var distinct = list.Select(e => Mathf.Round(TurnAngle(e) * 10f)).Distinct().Count();
            Assert.That(distinct, Is.GreaterThanOrEqualTo(3));
            Assert.That(list.All(e => TurnAngle(e) > 1f), Is.True);
        }

        [UnityTest]
        public IEnumerator Mob_MovesStraight()
        {
            var mob = Spawn("Mob_ShadowA", new Vector2(10f, 0f));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(TurnAngle(mob), Is.LessThan(1f));
        }

        [UnityTest]
        public IEnumerator Stunned_DoesNotChase_ThenResumes()
        {
            var enemy = Spawn("Enemy_Warrior", new Vector2(10f, 0f));
            var body = enemy.GetComponent<Rigidbody2D>();
            Assert.That(enemy.GetComponent<EnemyStatusEffects>().ApplyStun(0.5f), Is.True);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
            yield return new WaitForSeconds(0.8f);
            Assert.That(body.linearVelocity.sqrMagnitude, Is.GreaterThan(0.1f));
        }

        [UnityTest]
        public IEnumerator KnockedBack_FollowsKnockbackVelocityOnly()
        {
            var enemy = Spawn("Enemy_Warrior", new Vector2(10f, 0f));
            var body = enemy.GetComponent<Rigidbody2D>();
            Assert.That(enemy.GetComponent<EnemyStatusEffects>().ApplyKnockback(Vector2.right, 1f, 0.4f), Is.True);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(body.linearVelocity.x, Is.GreaterThan(0f));
            Assert.That(Mathf.Abs(body.linearVelocity.y), Is.LessThan(0.001f));
        }

        [UnityTest]
        public IEnumerator Reconfigure_KeepsAngleStable_NoStaleState()
        {
            var enemy = Spawn("Enemy_Warrior", new Vector2(10f, 0f));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            var first = TurnAngle(enemy);
            enemy.Configure(enemy.Definition, target);
            enemy.transform.position = new Vector2(10f, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(TurnAngle(enemy), Is.EqualTo(first).Within(1f));
        }
    }
}
#endif
