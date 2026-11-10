using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    /// <summary>
    /// 적 추적 차단(AD-S07 B 연결 지점, 제안·팀 합의 대기)의 켜기/끄기·겹침·만료·면역과 EnemyBrain2D 반영을 확인한다.
    /// 시간은 Tick/FixedUpdate를 직접 호출해 진행한다.
    /// </summary>
    public sealed class EnemyChaseBlockTests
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
        public void Apply_BlocksUntilExpiry()
        {
            Assert.That(effects.IsChaseBlocked, Is.False);
            Assert.That(effects.ApplyChaseBlock(1, 1f), Is.True);
            Assert.That(effects.IsChaseBlocked, Is.True);

            Tick(0.9f);
            Assert.That(effects.IsChaseBlocked, Is.True);

            Tick(0.2f);
            Assert.That(effects.IsChaseBlocked, Is.False);
        }

        [Test]
        public void SameSource_KeepsLongerRemaining_AndDoesNotStack()
        {
            effects.ApplyChaseBlock(1, 2f);
            Tick(1f);
            effects.ApplyChaseBlock(1, 0.5f); // 더 짧은 재요청은 남은 시간(1)을 줄이지 않는다
            Tick(0.9f);
            Assert.That(effects.IsChaseBlocked, Is.True);

            effects.ApplyChaseBlock(1, 3f); // 더 긴 재요청은 늘린다
            Tick(2.5f);
            Assert.That(effects.IsChaseBlocked, Is.True);
            Tick(0.6f);
            Assert.That(effects.IsChaseBlocked, Is.False);
        }

        [Test]
        public void DifferentSources_ExpireIndependently_AndAllMustEnd()
        {
            effects.ApplyChaseBlock(1, 1f);
            effects.ApplyChaseBlock(2, 3f);

            Tick(1.5f);
            Assert.That(effects.IsChaseBlocked, Is.True, "출처 1이 끝나도 출처 2가 남아 있다");

            Tick(1.6f);
            Assert.That(effects.IsChaseBlocked, Is.False);
        }

        [Test]
        public void Release_RemovesOnlyThatSource()
        {
            effects.ApplyChaseBlock(1, 5f);
            effects.ApplyChaseBlock(2, 5f);

            Assert.That(effects.ReleaseChaseBlock(1), Is.True);
            Assert.That(effects.IsChaseBlocked, Is.True);
            Assert.That(effects.ReleaseChaseBlock(1), Is.False, "이미 해제된 출처");
            Assert.That(effects.ReleaseChaseBlock(99), Is.False, "없던 출처");

            Assert.That(effects.ReleaseChaseBlock(2), Is.True);
            Assert.That(effects.IsChaseBlocked, Is.False);
        }

        [Test]
        public void Duration_IsCapped_SoItCannotBeInfinite()
        {
            Assert.That(effects.ApplyChaseBlock(1, 1000f), Is.True);
            Tick(EnemyStatusEffects.MaxChaseBlockSeconds - 0.1f);
            Assert.That(effects.IsChaseBlocked, Is.True);
            Tick(0.2f);
            Assert.That(effects.IsChaseBlocked, Is.False);
        }

        [Test]
        public void InvalidSeconds_AreRejected()
        {
            Assert.That(effects.ApplyChaseBlock(1, 0f), Is.False);
            Assert.That(effects.ApplyChaseBlock(1, -1f), Is.False);
            Assert.That(effects.ApplyChaseBlock(1, float.NaN), Is.False);
            Assert.That(effects.ApplyChaseBlock(1, float.PositiveInfinity), Is.False);
            Assert.That(effects.IsChaseBlocked, Is.False);
        }

        [Test]
        public void SourceCount_IsBounded()
        {
            for (var i = 0; i < EnemyStatusEffects.MaxChaseBlockSources; i++)
            {
                Assert.That(effects.ApplyChaseBlock(i, 1f), Is.True);
            }

            Assert.That(effects.ApplyChaseBlock(1000, 1f), Is.False, "상한을 넘는 새 출처는 받지 않는다");
            Assert.That(effects.ApplyChaseBlock(0, 2f), Is.True, "이미 있는 출처의 갱신은 된다");
        }

        [Test]
        public void ChaseBlockImmunity_RejectsAndClearsExisting()
        {
            effects.ApplyChaseBlock(1, 5f);
            effects.SetChaseBlockImmunity(true);

            Assert.That(effects.IsChaseBlocked, Is.False, "새로 면역이 되면 걸려 있던 차단도 풀린다");
            Assert.That(effects.ImmuneToChaseBlock, Is.True);
            Assert.That(effects.ApplyChaseBlock(1, 1f), Is.False);

            effects.SetChaseBlockImmunity(false);
            Assert.That(effects.ApplyChaseBlock(1, 1f), Is.True);
        }

        [Test]
        public void ImmuneEnemy_StillChases()
        {
            effects.SetChaseBlockImmunity(true);
            effects.ApplyChaseBlock(1, 5f);
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed).Within(0.001f));
        }

        [Test]
        public void Interface_IsImplementedByComponent()
        {
            var block = enemy.GetComponent<IEnemyChaseBlock>();
            Assert.That(block, Is.Not.Null);
            Assert.That(block.ApplyChaseBlock(7, 1f), Is.True);
            Assert.That(block.IsChaseBlocked, Is.True);
            Assert.That(block.ReleaseChaseBlock(7), Is.True);
        }

        [Test]
        public void Death_ClearsBlock_AndRejectsNewOnes()
        {
            effects.ApplyChaseBlock(1, 5f);
            health.TryTakeDamage(new DamageInfo(1000f));

            Assert.That(effects.IsChaseBlocked, Is.False);
            Assert.That(effects.ApplyChaseBlock(1, 1f), Is.False, "시체는 차단을 받지 않는다");
        }

        [Test]
        public void ClearAll_RemovesBlock()
        {
            effects.ApplyChaseBlock(1, 5f);
            effects.ApplyChaseBlock(2, 5f);
            effects.ClearAll();
            Assert.That(effects.IsChaseBlocked, Is.False);
        }

        [Test]
        public void Brain_BlockedStopsChasing_ThenResumesAfterExpiry()
        {
            effects.ApplyChaseBlock(1, 1f);

            Step();
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Idle));

            Tick(1.1f);
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed).Within(0.001f), "풀리면 바로 추적한다");
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Chasing));
        }

        [Test]
        public void Brain_BlockedInsideAttackRange_StillAttacks()
        {
            targetObject.transform.position = new Vector3(0.5f, 0f, 0f);
            effects.ApplyChaseBlock(1, 5f);

            Step();
            Assert.That(attackCount, Is.EqualTo(1), "사거리 안이면 차단 중에도 기존 공격을 한다");
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Attacking));
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Brain_BlockedDoesNotSlowOrDelayAfterRelease()
        {
            effects.ApplySlow(0.5f, 10f);
            effects.ApplyChaseBlock(1, 1f);
            Step();
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));

            effects.ReleaseChaseBlock(1);
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed * 0.5f).Within(0.001f), "둔화는 그대로 반영된다");
        }

        [Test]
        public void Brain_StunAndBlockTogether_RecoversAfterBoth()
        {
            effects.ApplyStun(1f);
            effects.ApplyChaseBlock(1, 2f);

            Tick(1.1f);
            Step();
            Assert.That(effects.IsStunned, Is.False);
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero), "기절은 끝났지만 차단이 남아 있다");

            Tick(1f);
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed).Within(0.001f));
        }

        [Test]
        public void Brain_KnockbackAndBlockTogether_KnockbackStillMoves_ThenRecovers()
        {
            effects.ApplyChaseBlock(1, 1f);
            effects.ApplyKnockback(Vector2.up, 1f, 0.5f);

            Step();
            Assert.That(body.linearVelocity.y, Is.EqualTo(2f).Within(0.001f), "밀쳐내기는 차단과 무관하게 기존대로 움직인다");

            Tick(1.1f);
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed).Within(0.001f));
        }

        [Test]
        public void Brain_ActionLockedAndPause_KeepExistingBehavior()
        {
            effects.ApplyChaseBlock(1, 5f);
            brain.ActionLocked = true;
            Step();
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
            brain.ActionLocked = false;

            Time.timeScale = 0f;
            Step();
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
            Assert.That(effects.IsChaseBlocked, Is.True, "정지 중에는 차단 시간도 줄지 않고 상태도 유지된다");
        }

        [Test]
        public void Brain_NoBlock_ChasesAsBefore()
        {
            Step();
            Assert.That(body.linearVelocity.x, Is.EqualTo(definition.MoveSpeed).Within(0.001f));
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Chasing));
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
            serialized.FindProperty("id").stringValue = "enemy.chaseblock.test";
            serialized.FindProperty("displayName").stringValue = "Chase Block Test Enemy";
            serialized.FindProperty("maxHealth").floatValue = 100f;
            serialized.FindProperty("moveSpeed").floatValue = 2f;
            serialized.FindProperty("detectionRange").floatValue = 6f;
            serialized.FindProperty("alwaysChase").boolValue = true;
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
