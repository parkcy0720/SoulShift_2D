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

        // 소멸 직전 깜빡임(#562): 남은 수명을 직접 맞추고 한 프레임 뒤의 시각 결과를 본다.
        [UnityTest]
        public IEnumerator Corpse_BlinksOnlyInLastWindowAndKeepsInteractionAvailable()
        {
            var definition = CreateDefinition(10f);
            var actor = CreateActor(definition, true);
            var sprite = actor.GetComponent<SpriteRenderer>();
            actor.ApplyDamage(100f);
            var baseAlpha = sprite.color.a;
            var corpse = actor.Corpse;

            SetRemaining(corpse, 5f);
            yield return null;
            Assert.That(sprite.color.a, Is.EqualTo(baseAlpha).Within(0.0001f), "수명이 충분하면 깜빡이지 않는다.");
            Assert.That(corpse.ExpiryBlinkOpacity, Is.EqualTo(1f));

            SetRemaining(corpse, 1.85f); // 창 안쪽. 프레임 시간에 따라 위상이 조금 달라지므로 규칙과 비교한다.
            yield return null;
            var expected = CorpseExpiryBlink.Opacity(corpse.RemainingLifetime, CorpseExpiryBlink.DefaultWindowSeconds,
                CorpseExpiryBlink.DefaultFastSeconds, CorpseExpiryBlink.DefaultSlowBlinksPerSecond,
                CorpseExpiryBlink.DefaultFastBlinksPerSecond, CorpseExpiryBlink.DefaultMinOpacity);
            Assert.That(corpse.ExpiryBlinkOpacity, Is.LessThan(1f));
            Assert.That(corpse.ExpiryBlinkOpacity, Is.EqualTo(expected).Within(0.001f));
            Assert.That(sprite.color.a, Is.EqualTo(baseAlpha * corpse.ExpiryBlinkOpacity).Within(0.0001f));
            Assert.That(corpse.WithoutBlink(sprite.color).a, Is.EqualTo(baseAlpha).Within(0.0001f),
                "빙의 안내·연출은 원래 불투명도를 되찾아 쓴다.");
            Assert.That(corpse.IsAvailable, Is.True, "깜빡임은 빙의 가능 여부를 바꾸지 않는다.");
            Assert.That(actor.GetComponent<Collider2D>().enabled, Is.True);
            Object.Destroy(definition);
        }

        [UnityTest]
        public IEnumerator CorpseBlink_FreezesWhileTimeScaleIsZero()
        {
            var definition = CreateDefinition(10f);
            var actor = CreateActor(definition, true);
            var sprite = actor.GetComponent<SpriteRenderer>();
            actor.ApplyDamage(100f);
            var corpse = actor.Corpse;
            SetRemaining(corpse, 1.6f);
            yield return null;
            var alpha = sprite.color.a;
            var remaining = corpse.RemainingLifetime;

            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(corpse.RemainingLifetime, Is.EqualTo(remaining).Within(0.0001f));
            Assert.That(sprite.color.a, Is.EqualTo(alpha).Within(0.0001f), "일시정지 중에는 깜빡임도 멈춘다.");
            Object.Destroy(definition);
        }

        [UnityTest]
        public IEnumerator CorpseBlink_ConsumeRestoresOriginalColorAndLeavesNoBlink()
        {
            var definition = CreateDefinition(10f);
            var actor = CreateActor(definition, true);
            var sprite = actor.GetComponent<SpriteRenderer>();
            actor.ApplyDamage(100f);
            var baseColor = sprite.color;
            var corpse = actor.Corpse;
            SetRemaining(corpse, 1.75f);
            yield return null;
            Assert.That(sprite.color.a, Is.LessThan(baseColor.a));

            Assert.That(corpse.TryConsume(), Is.True);
            Assert.That(sprite.color, Is.EqualTo(baseColor), "빙의로 소비되면 원래 색으로 돌아간다.");
            Assert.That(corpse.ExpiryBlinkOpacity, Is.EqualTo(1f));
            Object.Destroy(definition);
        }

        private static void SetRemaining(EnemyCorpse corpse, float seconds)
        {
            typeof(EnemyCorpse).GetField("remainingLifetime", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(corpse, seconds);
        }

        private static EnemyLifecycle2D CreateActor(EnemyDefinition definition, bool withSprite = false)
        {
            var enemyObject = new GameObject("Enemy");
            enemyObject.SetActive(false);
            if (withSprite) enemyObject.AddComponent<SpriteRenderer>();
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
