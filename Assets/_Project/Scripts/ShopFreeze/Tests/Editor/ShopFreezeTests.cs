using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;

namespace SoulShift.ShopFreeze.Tests
{
    /// <summary>상점 얼리기(#418) 규칙과 EnemyStatusEffects의 얼림 상태 규칙. 5초는 TC-43 시험값이다.</summary>
    public sealed class ShopFreezeTests
    {
        private GameObject go;
        private EnemyStatusEffects effects;
        private EnemyHealth health;
        private EnemyDefinition definition;

        [SetUp]
        public void SetUp()
        {
            go = new GameObject("FreezeTarget");
            health = go.AddComponent<EnemyHealth>();
            effects = go.AddComponent<EnemyStatusEffects>();
            definition = CreateDefinition();
            Assert.That(health.Initialize(definition), Is.True);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(definition);
        }

        private void Tick(float seconds)
        {
            typeof(EnemyStatusEffects).GetMethod("Tick", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(effects, new object[] { seconds });
        }

        [Test]
        public void DefaultFreezeSeconds_IsFive()
        {
            Assert.That(ShopFreezeRules.DefaultFreezeSeconds, Is.EqualTo(5f));
            Assert.That(ShopFreezeRules.IsValidSeconds(5f), Is.True);
            Assert.That(ShopFreezeRules.IsValidSeconds(0f), Is.False);
            Assert.That(ShopFreezeRules.IsValidSeconds(float.NaN), Is.False);
            Assert.That(ShopFreezeRules.IsValidSeconds(float.PositiveInfinity), Is.False);
        }

        [Test]
        public void IsInView_OverlapCountsEvenWhenOnlyPartlyOnScreen()
        {
            var area = new Rect(-10f, -5f, 20f, 10f);
            Assert.That(ShopFreezeRules.IsInView(area, new Rect(0f, 0f, 1f, 1f)), Is.True);
            Assert.That(ShopFreezeRules.IsInView(area, new Rect(9.5f, 0f, 4f, 4f)), Is.True, "걸쳐 있는 큰 보스");
            Assert.That(ShopFreezeRules.IsInView(area, new Rect(10.5f, 0f, 1f, 1f)), Is.False);
            Assert.That(ShopFreezeRules.IsInView(area, new Rect(0f, -7f, 1f, 1f)), Is.False);
            Assert.That(ShopFreezeRules.IsInView(area, new Vector2(3f, 3f)), Is.True);
            Assert.That(ShopFreezeRules.IsInView(area, new Vector2(30f, 3f)), Is.False);
            Assert.That(ShopFreezeRules.IsInView(default, new Vector2(0f, 0f)), Is.False);
        }

        [Test]
        public void EligibleTarget_ExcludesDeadAndAllies()
        {
            Assert.That(ShopFreezeRules.IsEligibleTarget(true, false), Is.True);
            Assert.That(ShopFreezeRules.IsEligibleTarget(true, true), Is.False);
            Assert.That(ShopFreezeRules.IsEligibleTarget(false, false), Is.False);
        }

        [Test]
        public void ApplyFreeze_BlocksActions_AndExpiresAfterDuration()
        {
            Assert.That(effects.ApplyFreeze(5f), Is.True);
            Assert.That(effects.IsFrozen, Is.True);
            Assert.That(effects.IsActionBlocked, Is.True);
            Tick(4.9f);
            Assert.That(effects.IsFrozen, Is.True);
            Tick(0.2f);
            Assert.That(effects.IsFrozen, Is.False);
            Assert.That(effects.IsActionBlocked, Is.False);
        }

        [Test]
        public void ApplyFreeze_KeepsLongerRemaining_AndRejectsBadInput()
        {
            Assert.That(effects.ApplyFreeze(5f), Is.True);
            Tick(1f);
            Assert.That(effects.ApplyFreeze(2f), Is.True);
            Assert.That(effects.FreezeRemaining, Is.EqualTo(4f).Within(1e-4f));
            Assert.That(effects.ApplyFreeze(0f), Is.False);
            Assert.That(effects.ApplyFreeze(float.NaN), Is.False);
            Assert.That(effects.ApplyFreeze(float.PositiveInfinity), Is.False);
            Assert.That(effects.ApplyFreeze(999f), Is.True);
            Assert.That(effects.FreezeRemaining, Is.EqualTo(EnemyStatusEffects.MaxFreezeSeconds).Within(1e-4f));
        }

        [Test]
        public void Freeze_CoexistsWithSlow_AndStun_WithoutOverwriting()
        {
            Assert.That(effects.ApplySlow(0.5f, 8f), Is.True);
            Assert.That(effects.ApplyStun(2f), Is.True);
            Assert.That(effects.ApplyFreeze(5f), Is.True);
            Assert.That(effects.IsSlowed && effects.IsStunned && effects.IsFrozen, Is.True);
            Assert.That(effects.SlowMultiplier, Is.EqualTo(0.5f));

            Tick(3f);
            Assert.That(effects.IsStunned, Is.False, "기절은 따로 끝난다");
            Assert.That(effects.IsFrozen, Is.True);
            Assert.That(effects.IsSlowed, Is.True);
            Tick(3f);
            Assert.That(effects.IsFrozen, Is.False);
            Assert.That(effects.IsSlowed, Is.True, "얼림이 끝나도 둔화는 남는다");
            Assert.That(effects.SlowMultiplier, Is.EqualTo(0.5f));
        }

        [Test]
        public void Freeze_StunImmuneBoss_StillFreezes()
        {
            effects.SetImmunity(true, true);
            Assert.That(effects.ApplyStun(1f), Is.False);
            Assert.That(effects.ApplyFreeze(1f), Is.True);
        }

        [Test]
        public void Freeze_IgnoredForAllies_AndConversionClearsFreeze()
        {
            Assert.That(effects.ConvertToAlly(1, 5f), Is.True);
            Assert.That(effects.ApplyFreeze(5f), Is.False, "정신 지배 중인 적은 얼지 않는다");
            Assert.That(effects.ReleaseAlly(1), Is.True);

            Assert.That(effects.ApplyFreeze(5f), Is.True);
            Assert.That(effects.ConvertToAlly(2, 5f), Is.True);
            Assert.That(effects.IsFrozen, Is.False, "아군이 되면 얼림이 풀린다");
        }

        [Test]
        public void Freeze_ClearedByClearAll_Death_AndImmunity()
        {
            effects.ApplyFreeze(5f);
            effects.ClearAll();
            Assert.That(effects.IsFrozen, Is.False, "런 리셋(ClearAll)");

            effects.ApplyFreeze(5f);
            health.TryTakeDamage(new SoulShift.Combat.DamageInfo(1000000f));
            Assert.That(effects.IsFrozen, Is.False, "사망");
            Assert.That(effects.ApplyFreeze(5f), Is.False, "죽은 대상은 받지 않는다");
        }

        [Test]
        public void KnockbackVelocity_IsZeroWhileFrozen()
        {
            effects.ApplyKnockback(Vector2.right, 2f, 1f);
            Assert.That(effects.KnockbackVelocity, Is.Not.EqualTo(Vector2.zero));
            effects.ApplyFreeze(2f);
            Assert.That(effects.KnockbackVelocity, Is.EqualTo(Vector2.zero));
        }

        private static EnemyDefinition CreateDefinition()
        {
            var value = ScriptableObject.CreateInstance<EnemyDefinition>();
            var serialized = new SerializedObject(value);
            serialized.FindProperty("id").stringValue = "enemy.shopfreeze.test";
            serialized.FindProperty("displayName").stringValue = "Shop Freeze Test";
            serialized.FindProperty("maxHealth").floatValue = 100f;
            serialized.FindProperty("moveSpeed").floatValue = 2f;
            serialized.FindProperty("detectionRange").floatValue = 6f;
            serialized.FindProperty("attackRange").floatValue = 1f;
            serialized.FindProperty("attackDamage").floatValue = 10f;
            serialized.FindProperty("attackInterval").floatValue = 1f;
            serialized.FindProperty("corpseLifetime").floatValue = 10f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return value;
        }
    }
}
