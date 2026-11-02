#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// 기절·밀쳐내기 중에는 남은 공격 쿨다운이 줄어들지 않는지(PR #148 리뷰 재현) 실제 프리팹의 공격 요청 횟수로 확인한다.
    /// 첫 공격 직후 효과를 걸고, 해제 뒤 남은 쿨다운을 다 기다린 다음에야 두 번째 공격이 나와야 한다.
    /// 쿨다운 보존은 FixedUpdate 한 칸(0.02초) 단위라 시각 판정에는 그만큼의 여유를 둔다.
    /// </summary>
    public sealed class EnemyStatusCooldownPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";

        private int attacks;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            attacks = 0;
        }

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

        // 공격 범위 안에 대상을 두고 첫 공격 요청이 나올 때까지 기다린 뒤 돌려준다. 이 시점이 첫 공격 직후다.
        private IEnumerator SpawnAndWaitFirstAttack(string prefabName, Action<EnemyLifecycle2D> onFirstAttack)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + prefabName + ".prefab");
            var enemy = Object.Instantiate(prefab, Vector2.zero, Quaternion.identity).GetComponent<EnemyLifecycle2D>();
            enemy.SetTarget(new GameObject("DummyTarget") { transform = { position = new Vector2(0.3f, 0f) } }.transform);
            enemy.Brain.AttackRequested += _ => attacks++;

            float end = Time.realtimeSinceStartup + 3f;
            while (attacks < 1)
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("첫 공격 요청이 없다");
                yield return null;
            }

            onFirstAttack(enemy);
        }

        private static float IntervalOf(string prefabName)
        {
            var enemy = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + prefabName + ".prefab").GetComponent<EnemyLifecycle2D>();
            return enemy.Definition.AttackInterval;
        }

        // 효과가 풀린 뒤 남은 쿨다운(interval) 동안은 추가 공격이 없고, 그 뒤에는 정확히 1회만 더 나온다.
        private IEnumerator AssertSecondAttackOnlyAfterRemainingCooldown(float interval, float effectSeconds)
        {
            yield return new WaitForSeconds(effectSeconds + interval * 0.5f);
            Assert.That(attacks, Is.EqualTo(1), "효과가 풀리고 남은 쿨다운 절반이 지났을 뿐이라 아직 공격하면 안 된다");

            yield return new WaitForSeconds(interval * 0.5f + 0.25f);
            Assert.That(attacks, Is.EqualTo(2), "남은 쿨다운이 끝나면 정확히 1회 공격한다");
        }

        [UnityTest]
        public IEnumerator Stun_AfterFirstAttack_PreservesRemainingCooldown_Warrior()
        {
            float interval = IntervalOf("Enemy_Warrior");
            float stun = interval + 0.3f;
            yield return SpawnAndWaitFirstAttack("Enemy_Warrior", e => e.GetComponent<EnemyStatusEffects>().ApplyStun(stun));

            yield return AssertSecondAttackOnlyAfterRemainingCooldown(interval, stun);
        }

        [UnityTest]
        public IEnumerator Stun_AfterFirstAttack_PreservesRemainingCooldown_RangedMage()
        {
            float interval = IntervalOf("Enemy_Mage");
            float stun = interval + 0.3f;
            yield return SpawnAndWaitFirstAttack("Enemy_Mage", e => e.GetComponent<EnemyStatusEffects>().ApplyStun(stun));

            yield return AssertSecondAttackOnlyAfterRemainingCooldown(interval, stun);
        }

        [UnityTest]
        public IEnumerator Knockback_AfterFirstAttack_PreservesRemainingCooldown()
        {
            float interval = IntervalOf("Enemy_Warrior");
            float knockback = interval + 0.3f;
            // 거리를 작게 줘서 밀려나도 공격 범위 안에 남는다.
            yield return SpawnAndWaitFirstAttack("Enemy_Warrior",
                e => e.GetComponent<EnemyStatusEffects>().ApplyKnockback(Vector2.down, 0.1f, knockback));

            yield return AssertSecondAttackOnlyAfterRemainingCooldown(interval, knockback);
        }

        [UnityTest]
        public IEnumerator OverlappingStuns_DoNotPushCooldownTwice()
        {
            float interval = IntervalOf("Enemy_Warrior");
            float first = interval * 0.6f;
            yield return SpawnAndWaitFirstAttack("Enemy_Warrior", e => e.GetComponent<EnemyStatusEffects>().ApplyStun(first));

            // 기절이 끝나기 전에 다시 걸어 갱신한다(총 기절 = 0.5 × 간격 + 0.6 × 간격).
            yield return new WaitForSeconds(interval * 0.5f);
            var effects = Object.FindFirstObjectByType<EnemyStatusEffects>();
            Assert.That(effects.ApplyStun(first), Is.True);
            float total = interval * 0.5f + first;

            yield return new WaitForSeconds(total - interval * 0.5f + interval * 0.5f);
            Assert.That(attacks, Is.EqualTo(1), "겹쳐 갱신해도 기절이 풀린 뒤 남은 쿨다운 절반 안에서는 공격하지 않는다");

            yield return new WaitForSeconds(interval * 0.5f + 0.25f);
            Assert.That(attacks, Is.EqualTo(2), "겹침이 쿨다운을 두 번 밀지 않아 남은 쿨다운 뒤 정확히 1회 공격한다");
        }

        [UnityTest]
        public IEnumerator Stun_WithBrainToggledOffAndOn_DoesNotAttackEarlyOrTwice()
        {
            float interval = IntervalOf("Enemy_Warrior");
            float stun = interval + 0.3f;
            EnemyLifecycle2D enemy = null;
            yield return SpawnAndWaitFirstAttack("Enemy_Warrior", e =>
            {
                enemy = e;
                e.GetComponent<EnemyStatusEffects>().ApplyStun(stun);
            });

            // 보스 패턴이 EnemyBrain2D를 껐다 켜는 상황을 흉내 낸다.
            yield return new WaitForSeconds(0.2f);
            enemy.Brain.enabled = false;
            yield return new WaitForSeconds(0.1f);
            enemy.Brain.enabled = true;

            yield return new WaitForSeconds(stun - 0.3f + interval * 0.4f);
            Assert.That(attacks, Is.EqualTo(1), "껐다 켜도 기절 중이거나 기절 직후에 바로 공격하지 않는다");

            yield return new WaitForSeconds(interval * 0.6f + 0.3f);
            Assert.That(attacks, Is.EqualTo(2), "그 뒤 정확히 1회만 공격한다");
        }

        [UnityTest]
        public IEnumerator Slow_DoesNotChangeAttackInterval_OnRealPrefab()
        {
            float interval = IntervalOf("Enemy_Warrior");
            yield return SpawnAndWaitFirstAttack("Enemy_Warrior", e => e.GetComponent<EnemyStatusEffects>().ApplySlow(0.5f, 10f));

            yield return new WaitForSeconds(interval + 0.2f);
            Assert.That(attacks, Is.EqualTo(2), "둔화는 공격 주기에 영향이 없다");
        }
    }
}
#endif
