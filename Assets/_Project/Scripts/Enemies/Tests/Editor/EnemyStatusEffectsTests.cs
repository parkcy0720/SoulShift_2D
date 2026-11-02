using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    /// <summary>적 상태이상(기절·둔화·밀쳐내기)의 상태·겹침·면역과 EnemyBrain2D 반영을 확인한다. 시간은 Tick/FixedUpdate를 직접 호출해 진행한다.</summary>
    public sealed class EnemyStatusEffectsTests
    {
        private GameObject enemy;
        private GameObject targetObject;
        private EnemyDefinition definition;
        private Rigidbody2D body;
        private EnemyBrain2D brain;
        private EnemyHealth health;
        private EnemyStatusEffects effects;
        private int attackCount;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            attackCount = 0;
            definition = CreateDefinition();
            enemy = new GameObject("Enemy");
            targetObject = new GameObject("Target");
            enemy.SetActive(false);
            body = enemy.AddComponent<Rigidbody2D>();
            health = enemy.AddComponent<EnemyHealth>();
            brain = enemy.AddComponent<EnemyBrain2D>();
            effects = enemy.AddComponent<EnemyStatusEffects>();
            health.Initialize(definition);
            brain.Configure(definition, targetObject.transform);
            brain.AttackRequested += _ => attackCount++;
            enemy.SetActive(true);
            targetObject.transform.position = new Vector3(5f, 0f, 0f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            Object.DestroyImmediate(enemy);
            Object.DestroyImmediate(targetObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Stun_StopsMovementAndAttack_ThenRecovers()
        {
            Assert.That(effects.ApplyStun(1f), Is.True);

            Step();
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));

            targetObject.transform.position = new Vector3(0.5f, 0f, 0f);
            Step();
            Assert.That(attackCount, Is.EqualTo(0), "기절 중에는 공격 요청이 없다");

            Tick(1.01f);
            Assert.That(effects.IsStunned, Is.False);
            Step();
            Assert.That(attackCount, Is.EqualTo(1), "해제 후 바로 공격한다(쿨다운은 기절 중 소모되지 않는다)");

            targetObject.transform.position = new Vector3(5f, 0f, 0f);
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed).Within(0.001f));
        }

        [Test]
        public void Slow_ScalesMoveSpeedOnly_ThenRestores()
        {
            Assert.That(effects.ApplySlow(0.5f, 2f), Is.True);
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed * 0.5f).Within(0.001f));

            Tick(1.5f);
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed * 0.5f).Within(0.001f), "지속시간 안에서는 유지");

            Tick(0.6f);
            Assert.That(effects.IsSlowed, Is.False);
            Assert.That(effects.SlowMultiplier, Is.EqualTo(1f));
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed).Within(0.001f));
        }

        [Test]
        public void Slow_DoesNotChangeAttackInterval()
        {
            targetObject.transform.position = new Vector3(0.5f, 0f, 0f);
            effects.ApplySlow(0.5f, 5f);
            Step();
            Assert.That(attackCount, Is.EqualTo(1));
            Step();
            Assert.That(attackCount, Is.EqualTo(1), "공격 주기 안에서는 다시 공격하지 않는다");
        }

        [Test]
        public void Knockback_MovesDistanceOverTime_AndBlocksAttack()
        {
            targetObject.transform.position = new Vector3(0.5f, 0f, 0f);
            Assert.That(effects.ApplyKnockback(new Vector2(0f, 3f), 1f, 0.5f), Is.True);

            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(0f).Within(0.001f));
            Assert.That(body.linearVelocity.y, Is.EqualTo(2f).Within(0.001f), "속도 = 거리 ÷ 시간, 방향은 정규화");
            Assert.That(attackCount, Is.EqualTo(0), "밀려나는 동안 공격하지 않는다");

            Tick(0.51f);
            Assert.That(effects.IsKnockedBack, Is.False);
            Step();
            Assert.That(body.linearVelocity.y, Is.EqualTo(0f).Within(0.001f));
            Assert.That(attackCount, Is.EqualTo(1));
        }

        [Test]
        public void Knockback_WorksWhileIdleOutOfDetectionRange()
        {
            targetObject.transform.position = new Vector3(50f, 0f, 0f);
            effects.ApplyKnockback(Vector2.left, 1f, 0.5f);
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(-2f).Within(0.001f));
        }

        [Test]
        public void Overlap_StunKeepsLongerRemaining()
        {
            effects.ApplyStun(2f);
            effects.ApplyStun(0.5f);
            Tick(1f);
            Assert.That(effects.IsStunned, Is.True, "짧은 기절이 긴 기절을 줄이지 않는다");

            effects.ApplyStun(3f);
            Tick(2.5f);
            Assert.That(effects.IsStunned, Is.True, "더 긴 기절로 갱신");
            Tick(0.6f);
            Assert.That(effects.IsStunned, Is.False);
        }

        [Test]
        public void Overlap_SlowUsesStrongestMultiplier_NotMultiplied()
        {
            effects.ApplySlow(0.7f, 2f);
            effects.ApplySlow(0.5f, 1f);
            Assert.That(effects.SlowMultiplier, Is.EqualTo(0.5f));
            effects.ApplySlow(0.9f, 1f);
            Assert.That(effects.SlowMultiplier, Is.EqualTo(0.5f), "약한 둔화가 강한 둔화를 풀지 않고 곱해지지도 않는다");
            Tick(1.5f);
            Assert.That(effects.IsSlowed, Is.True, "남은 시간은 더 긴 쪽");
            Tick(0.6f);
            Assert.That(effects.IsSlowed, Is.False);
        }

        [Test]
        public void Overlap_KnockbackIsReplacedByNewOne()
        {
            effects.ApplyKnockback(Vector2.right, 1f, 0.5f);
            effects.ApplyKnockback(Vector2.up, 3f, 0.5f);
            Assert.That(effects.KnockbackVelocity.x, Is.EqualTo(0f).Within(0.001f));
            Assert.That(effects.KnockbackVelocity.y, Is.EqualTo(6f).Within(0.001f));
        }

        [Test]
        public void InvalidArguments_AreRejected()
        {
            Assert.That(effects.ApplyStun(0f), Is.False);
            Assert.That(effects.ApplyStun(-1f), Is.False);
            Assert.That(effects.ApplyStun(float.NaN), Is.False);
            Assert.That(effects.ApplySlow(0f, 1f), Is.False);
            Assert.That(effects.ApplySlow(1.5f, 1f), Is.False);
            Assert.That(effects.ApplySlow(0.5f, 0f), Is.False);
            Assert.That(effects.ApplyKnockback(Vector2.zero, 1f, 0.5f), Is.False);
            Assert.That(effects.ApplyKnockback(Vector2.right, 0f, 0.5f), Is.False);
            Assert.That(effects.ApplyKnockback(Vector2.right, 1f, 0f), Is.False);
            Assert.That(effects.IsStunned || effects.IsSlowed || effects.IsKnockedBack, Is.False);
        }

        [Test]
        public void BossImmunity_BlocksStunAndKnockback_ButAllowsSlow()
        {
            effects.SetImmunity(true, true);

            Assert.That(effects.ApplyStun(1f), Is.False);
            Assert.That(effects.ApplyKnockback(Vector2.right, 1f, 0.5f), Is.False);
            Assert.That(effects.ApplySlow(0.5f, 1f), Is.True);
            Step();
            Assert.That(effects.IsStunned, Is.False);
            Assert.That(effects.IsKnockedBack, Is.False);
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed * 0.5f).Within(0.001f));
        }

        [Test]
        public void Death_ClearsEffects_AndRejectsNewOnes()
        {
            effects.ApplyStun(5f);
            effects.ApplySlow(0.5f, 5f);
            effects.ApplyKnockback(Vector2.right, 1f, 1f);

            health.TryTakeDamage(new DamageInfo(1000f));

            Assert.That(effects.IsStunned || effects.IsSlowed || effects.IsKnockedBack, Is.False);
            Assert.That(effects.ApplyStun(1f), Is.False);
            Assert.That(effects.ApplySlow(0.5f, 1f), Is.False);
            Assert.That(effects.ApplyKnockback(Vector2.right, 1f, 1f), Is.False);
        }

        [Test]
        public void ClearAll_RemovesEveryEffect()
        {
            effects.ApplyStun(5f);
            effects.ApplySlow(0.5f, 5f);
            effects.ApplyKnockback(Vector2.right, 1f, 1f);

            effects.ClearAll();

            Assert.That(effects.IsStunned || effects.IsSlowed || effects.IsKnockedBack, Is.False);
            Assert.That(effects.SlowMultiplier, Is.EqualTo(1f));
            Assert.That(effects.KnockbackVelocity, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void ComponentIsReachableThroughInterface()
        {
            Assert.That(enemy.GetComponentInParent<IEnemyStatusEffects>(), Is.SameAs(effects));
        }

        [Test]
        public void DisableAndEnable_DoNotLeakDeathSubscription()
        {
            effects.enabled = false;
            effects.enabled = true;
            effects.ApplyStun(5f);
            health.TryTakeDamage(new DamageInfo(1000f));
            Assert.That(effects.IsStunned, Is.False, "재활성화 뒤에도 사망 구독은 한 번만 걸려 있다");
        }

        private void Step()
        {
            typeof(EnemyBrain2D).GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(brain, null);
        }

        private void Tick(float seconds)
        {
            typeof(EnemyStatusEffects).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(effects, new object[] { seconds });
        }

        private static EnemyDefinition CreateDefinition()
        {
            var value = ScriptableObject.CreateInstance<EnemyDefinition>();
            var serialized = new SerializedObject(value);
            serialized.FindProperty("id").stringValue = "enemy.status.test";
            serialized.FindProperty("displayName").stringValue = "Status Test Enemy";
            serialized.FindProperty("maxHealth").floatValue = 100f;
            serialized.FindProperty("moveSpeed").floatValue = 2f;
            serialized.FindProperty("detectionRange").floatValue = 6f;
            serialized.FindProperty("alwaysChase").boolValue = false;
            serialized.FindProperty("attackRange").floatValue = 1f;
            serialized.FindProperty("attackDamage").floatValue = 10f;
            serialized.FindProperty("attackInterval").floatValue = 1f;
            serialized.FindProperty("leavesPossessableCorpse").boolValue = true;
            serialized.FindProperty("corpseLifetime").floatValue = 10f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return value;
        }
    }
}
