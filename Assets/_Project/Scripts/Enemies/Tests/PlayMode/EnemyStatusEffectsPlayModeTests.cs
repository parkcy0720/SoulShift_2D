#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>실제 적·보스 프리팹에서 상태이상이 붙어 있는지, 마법사 발사·일시정지·밀쳐내기 거리·사망이 실제 시간에서 맞는지 확인한다.</summary>
    public sealed class EnemyStatusEffectsPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(actor.gameObject);
            }

            foreach (var dummy in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "DummyTarget"))
            {
                Object.Destroy(dummy.gameObject);
            }

            EnemyProjectile2D.DestroyAll();
        }

        private static EnemyLifecycle2D Spawn(string path, Vector2 position, Vector2 targetPosition)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            var dummy = new GameObject("DummyTarget") { transform = { position = targetPosition } }.transform;
            lifecycle.SetTarget(dummy);
            if (lifecycle.Definition != null && lifecycle.Definition.ChaseStyle != EnemyChaseStyle.Straight)
            {
                EnemyChaseTestUtil.PinStraight(lifecycle, dummy); // 거리·방향 검사는 직선 접근을 가정한다
            }

            return lifecycle;
        }

        [Test]
        public void EnemyPrefabs_HaveStatusEffects_WithoutImmunity()
        {
            foreach (var name in new[] { "Enemy_Warrior", "Enemy_Mage", "Enemy_Assassin", "Enemy_Golem", "Mob_ShadowA" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + name + ".prefab");
                var effects = prefab.GetComponent<EnemyStatusEffects>();
                Assert.That(effects, Is.Not.Null, name);
                Assert.That(effects.ImmuneToStun || effects.ImmuneToKnockback, Is.False, name);
                Assert.That(prefab.GetComponent<IEnemyStatusEffects>(), Is.Not.Null, name);
            }
        }

        [Test]
        public void BossPrefabs_AreImmuneToStunAndKnockback_ButNotSlow()
        {
            foreach (var name in new[] { "Boss_Mid1", "Boss_Mid2", "Boss_Final" })
            {
                var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossRoot + name + ".prefab"));
                try
                {
                    var effects = instance.GetComponent<EnemyStatusEffects>();
                    Assert.That(effects, Is.Not.Null, name);
                    Assert.That(effects.ImmuneToStun, Is.True, name);
                    Assert.That(effects.ImmuneToKnockback, Is.True, name);
                    Assert.That(effects.ApplyStun(1f), Is.False, name);
                    Assert.That(effects.ApplyKnockback(Vector2.right, 1f, 0.5f), Is.False, name);
                    Assert.That(effects.ApplySlow(0.5f, 1f), Is.True, name);
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }

        [UnityTest]
        public IEnumerator Mage_DoesNotFireWhileStunned_ThenResumes()
        {
            var mage = Spawn(EnemyRoot + "Enemy_Mage.prefab", Vector2.zero, new Vector2(4f, 0f));
            Assert.That(mage.GetComponent<EnemyStatusEffects>().ApplyStun(0.6f), Is.True);

            yield return new WaitForSeconds(0.4f);
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0), "기절 중에는 발사하지 않는다");

            yield return new WaitForSeconds(0.6f);
            Assert.That(EnemyProjectile2D.LiveCount, Is.GreaterThanOrEqualTo(1), "기절이 끝나면 다시 발사한다");
        }

        [UnityTest]
        public IEnumerator Stun_DoesNotCountDown_WhilePaused()
        {
            var warrior = Spawn(EnemyRoot + "Enemy_Warrior.prefab", Vector2.zero, new Vector2(50f, 0f));
            var effects = warrior.GetComponent<EnemyStatusEffects>();
            effects.ApplyStun(0.5f);

            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(0.8f);
            Time.timeScale = 1f;

            Assert.That(effects.IsStunned, Is.True, "일시정지 중에는 지속 시간이 줄지 않는다");
            yield return new WaitForSeconds(0.6f);
            Assert.That(effects.IsStunned, Is.False);
        }

        [UnityTest]
        public IEnumerator Knockback_MovesAboutTheRequestedDistance_ThenStops()
        {
            var warrior = Spawn(EnemyRoot + "Enemy_Warrior.prefab", Vector2.zero, new Vector2(50f, 0f));
            warrior.GetComponent<EnemyStatusEffects>().ApplyKnockback(Vector2.up, 1f, 0.5f);

            yield return new WaitForSeconds(0.8f);

            Assert.That(warrior.transform.position.y, Is.InRange(0.8f, 1.15f), "거리 1 유닛");
            Assert.That(warrior.GetComponent<Rigidbody2D>().linearVelocity.y, Is.EqualTo(0f).Within(0.2f), "밀려난 방향 속도(2)는 끝나면 사라진다(항상 추적이라 +x로는 다시 움직인다)");
        }

        [UnityTest]
        public IEnumerator Death_EndsEffects_AndCorpseIsUnaffected()
        {
            var mage = Spawn(EnemyRoot + "Enemy_Mage.prefab", Vector2.zero, new Vector2(4f, 0f));
            var effects = mage.GetComponent<EnemyStatusEffects>();
            effects.ApplyStun(10f);
            effects.ApplySlow(0.5f, 10f);

            mage.ApplyDamage(100000f);
            yield return null;

            Assert.That(effects.IsStunned || effects.IsSlowed, Is.False);
            Assert.That(effects.ApplyKnockback(Vector2.right, 1f, 0.5f), Is.False, "시체는 밀리지 않는다");
            var position = mage.transform.position;
            yield return new WaitForSeconds(0.3f);
            Assert.That(mage.transform.position, Is.EqualTo(position));
        }
    }
}
#endif
