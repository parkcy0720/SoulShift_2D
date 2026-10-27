using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.Enemies.Tests
{
    public sealed class EnemyCorpsePlayModeTests
    {
        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(actor.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Corpse_ExpiresAfterConfiguredScaledTime()
        {
            var definition = CreateDefinition(0.05f);
            var actor = CreateActor(definition);
            actor.ApplyDamage(100f);

            Assert.That(actor.Corpse.IsAvailable, Is.True);
            yield return new WaitForSeconds(0.08f);
            yield return null;

            Assert.That(actor == null, Is.True);
            Object.Destroy(definition);
        }

        [UnityTest]
        public IEnumerator CorpseTimer_PausesWhenTimeScaleIsZero()
        {
            var definition = CreateDefinition(0.05f);
            var actor = CreateActor(definition);
            actor.ApplyDamage(100f);
            Time.timeScale = 0f;

            yield return new WaitForSecondsRealtime(0.08f);
            Assert.That(actor != null && actor.Corpse.IsAvailable, Is.True);

            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.08f);
            yield return null;
            Assert.That(actor == null, Is.True);
            Object.Destroy(definition);
        }

        [UnityTest]
        public IEnumerator Consume_InvalidatesAndRemovesCorpseOnce()
        {
            var definition = CreateDefinition(10f);
            var actor = CreateActor(definition);
            actor.ApplyDamage(100f);

            Assert.That(actor.Corpse.TryConsume(), Is.True);
            Assert.That(actor.Corpse.IsAvailable, Is.False);
            Assert.That(actor.Corpse.TryConsume(), Is.False);
            yield return null;
            Assert.That(actor == null, Is.True);
            Object.Destroy(definition);
        }

        private static EnemyLifecycle2D CreateActor(EnemyDefinition definition)
        {
            var enemyObject = new GameObject("Enemy");
            enemyObject.SetActive(false);
            enemyObject.AddComponent<Rigidbody2D>();
            enemyObject.AddComponent<BoxCollider2D>();
            enemyObject.AddComponent<EnemyHealth>();
            enemyObject.AddComponent<EnemyBrain2D>();
            enemyObject.AddComponent<EnemyCorpse>();
            var lifecycle = enemyObject.AddComponent<EnemyLifecycle2D>();
            lifecycle.Configure(definition);
            enemyObject.SetActive(true);
            return lifecycle;
        }

        private static EnemyDefinition CreateDefinition(float corpseLifetime)
        {
            var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            SetField(definition, "id", "enemy.playmode-test");
            SetField(definition, "maxHealth", 100f);
            SetField(definition, "moveSpeed", 2f);
            SetField(definition, "detectionRange", 6f);
            SetField(definition, "attackRange", 1f);
            SetField(definition, "attackInterval", 1f);
            SetField(definition, "leavesPossessableCorpse", true);
            SetField(definition, "corpseLifetime", corpseLifetime);
            return definition;
        }

        private static void SetField<T>(EnemyDefinition definition, string name, T value)
        {
            typeof(EnemyDefinition)
                .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(definition, value);
        }
    }
}
