#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.Enemies.Tests
{
    /// <summary>실제 프리팹 4종을 Instantiate해 추적·상태 전환·사망·시체 전환을 확인한다.</summary>
    public sealed class EnemyPrefabPlayModeTests
    {
        private static readonly string[] Prefabs = { "Enemy_Warrior", "Enemy_Golem", "Enemy_Assassin", "Enemy_Mage" };

        private GameObject target;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            target = new GameObject("TestTarget");
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(actor.gameObject);
            }

            Object.Destroy(target);
        }

        private EnemyLifecycle2D Spawn(int i, Vector2 targetPosition)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Enemies/{Prefabs[i]}.prefab");
            var instance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            target.transform.position = targetPosition;
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            lifecycle.SetTarget(target.transform);
            EnemyChaseTestUtil.PinStraight(lifecycle, target.transform); // 이 테스트는 직선 접근의 방향 애니메이션을 본다
            return lifecycle;
        }

        private static string StateName(EnemyLifecycle2D actor, params string[] candidates)
        {
            var animator = actor.GetComponentInChildren<Animator>();
            var info = animator.GetCurrentAnimatorStateInfo(0);
            foreach (var name in candidates)
            {
                if (info.IsName(name)) return name;
            }

            return null;
        }

        [UnityTest]
        public IEnumerator Chase_PlaysWalkTowardTarget([Values(0, 1, 2, 3)] int i)
        {
            var actor = Spawn(i, new Vector2(30f, 0f));
            yield return new WaitForSeconds(0.4f);

            Assert.That(actor.Brain.State, Is.EqualTo(EnemyAiState.Chasing));
            Assert.That(actor.transform.position.x, Is.GreaterThan(0.1f));
            Assert.That(StateName(actor, "Walk_E"), Is.EqualTo("Walk_E"));
        }

        [UnityTest]
        public IEnumerator InAttackRange_PlaysIdleFacingTarget([Values(0, 1, 2, 3)] int i)
        {
            var actor = Spawn(i, new Vector2(-AttackRangeOf(i) * 0.5f, 0f));
            yield return new WaitForSeconds(0.3f);

            Assert.That(actor.Brain.State, Is.EqualTo(EnemyAiState.Attacking));
            Assert.That(StateName(actor, "Idle_W"), Is.EqualTo("Idle_W"));
        }

        private static float AttackRangeOf(int i)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Enemies/{Prefabs[i]}.prefab");
            return prefab.GetComponent<EnemyLifecycle2D>().Definition.AttackRange;
        }

        [UnityTest]
        public IEnumerator Death_PlaysDeathThenCorpse_AndStaysPossessable([Values(0, 1, 2, 3)] int i)
        {
            var actor = Spawn(i, new Vector2(30f, 0f));
            yield return new WaitForSeconds(0.3f);
            actor.ApplyDamage(10000f);
            yield return null;

            Assert.That(actor.Brain.State, Is.EqualTo(EnemyAiState.Dead));
            Assert.That(StateName(actor, "Death_E"), Is.EqualTo("Death_E"));
            Assert.That(actor.Corpse.IsAvailable, Is.True);
            Assert.That(actor.GetComponentInChildren<SpriteRenderer>().color, Is.EqualTo(Color.white));

            yield return new WaitForSeconds(0.9f);

            Assert.That(StateName(actor, "Corpse_E"), Is.EqualTo("Corpse_E"));
            Assert.That(actor.GetComponentInChildren<EnemyAnimator2D>().ShowingCorpse, Is.True);
            Assert.That(actor.Corpse.IsAvailable, Is.True);
            var adapter = actor.GetComponent("EnemyPossessableCorpseAdapter");
            Assert.That(adapter.GetType().GetProperty("IsPossessable").GetValue(adapter), Is.EqualTo(true));
            Assert.That(actor.Corpse.TryConsume(), Is.True);
        }

        [UnityTest]
        public IEnumerator Pause_FreezesDeathAnimation()
        {
            var actor = Spawn(0, new Vector2(30f, 0f));
            yield return new WaitForSeconds(0.2f);
            actor.ApplyDamage(10000f);
            yield return null;
            Time.timeScale = 0f;

            yield return new WaitForSecondsRealtime(0.9f);

            Assert.That(StateName(actor, "Death_E"), Is.EqualTo("Death_E"));
            Assert.That(actor.GetComponentInChildren<EnemyAnimator2D>().ShowingCorpse, Is.False);

            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.9f);
            Assert.That(actor.GetComponentInChildren<EnemyAnimator2D>().ShowingCorpse, Is.True);
        }
    }
}
#endif
