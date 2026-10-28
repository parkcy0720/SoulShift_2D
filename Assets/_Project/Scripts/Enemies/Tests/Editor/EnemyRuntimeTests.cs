using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    public sealed class EnemyRuntimeTests
    {
        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [Test]
        public void Definition_WithExpectedValues_IsValid()
        {
            var definition = CreateDefinition();

            Assert.That(definition.IsValid, Is.True);
            Assert.That(definition.Id, Is.EqualTo("enemy.test"));
            Assert.That(definition.CorpseLifetime, Is.EqualTo(10f));
            Assert.That(definition.AttackDamage, Is.EqualTo(10f));

            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Health_LethalDamage_RaisesDeathOnce()
        {
            var definition = CreateDefinition();
            var enemyObject = new GameObject("Enemy");
            var health = enemyObject.AddComponent<EnemyHealth>();
            health.Initialize(definition);
            var deathCount = 0;
            health.Died += _ => deathCount++;

            Assert.That(health.TryTakeDamage(new DamageInfo(40f)), Is.True);
            Assert.That(health.CurrentHealth, Is.EqualTo(60f));
            Assert.That(health.TryTakeDamage(new DamageInfo(60f)), Is.True);
            Assert.That(health.IsAlive, Is.False);
            Assert.That(deathCount, Is.EqualTo(1));
            Assert.That(health.TryTakeDamage(new DamageInfo(1f)), Is.False);
            Assert.That(deathCount, Is.EqualTo(1));

            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Health_InvalidDamage_IsIgnored(float amount)
        {
            var definition = CreateDefinition();
            var enemyObject = new GameObject("Enemy");
            var health = enemyObject.AddComponent<EnemyHealth>();
            health.Initialize(definition);

            Assert.That(health.TryTakeDamage(new DamageInfo(amount)), Is.False);
            Assert.That(health.CurrentHealth, Is.EqualTo(100f));

            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Brain_TargetInDetectionRange_ChasesThenRequestsAttack()
        {
            var definition = CreateDefinition();
            var enemyObject = new GameObject("Enemy");
            var targetObject = new GameObject("Target");
            enemyObject.SetActive(false);
            var body = enemyObject.AddComponent<Rigidbody2D>();
            var health = enemyObject.AddComponent<EnemyHealth>();
            var brain = enemyObject.AddComponent<EnemyBrain2D>();
            health.Initialize(definition);
            brain.Configure(definition, targetObject.transform);
            enemyObject.SetActive(true);

            targetObject.transform.position = new Vector3(3f, 0f, 0f);
            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Chasing));
            Assert.That(body.linearVelocity.x, Is.EqualTo(2f).Within(0.001f));

            var attackCount = 0;
            brain.AttackRequested += _ => attackCount++;
            targetObject.transform.position = new Vector3(0.5f, 0f, 0f);
            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Attacking));
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
            Assert.That(attackCount, Is.EqualTo(1));

            Object.DestroyImmediate(targetObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Brain_AlwaysChaseOff_TargetBeyondDetectionRange_StaysIdle()
        {
            var definition = CreateDefinition();
            var enemyObject = CreateBrain(definition, 100f, out var brain, out var body, out var targetObject);

            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Idle));
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));

            targetObject.transform.position = new Vector3(6.5f, 0f, 0f);
            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Idle));
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));

            targetObject.transform.position = new Vector3(5.5f, 0f, 0f);
            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Chasing));

            targetObject.transform.position = new Vector3(100f, 0f, 0f);
            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Idle));
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));

            Object.DestroyImmediate(targetObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Brain_AlwaysChaseOn_FarTarget_KeepsChasingAtAnyDistance()
        {
            var definition = CreateDefinition(alwaysChase: true);
            var enemyObject = CreateBrain(definition, 100f, out var brain, out var body, out var targetObject);

            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Chasing));
            Assert.That(body.linearVelocity.x, Is.EqualTo(2f).Within(0.001f));

            targetObject.transform.position = new Vector3(-5000f, 3000f, 0f);
            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Chasing));
            Assert.That(body.linearVelocity.magnitude, Is.EqualTo(2f).Within(0.001f));
            Assert.That(body.linearVelocity.x, Is.LessThan(0f));
            Assert.That(body.linearVelocity.y, Is.GreaterThan(0f));

            Object.DestroyImmediate(targetObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Brain_AlwaysChaseOn_KeepsAttackRangeAndInterval()
        {
            var definition = CreateDefinition(alwaysChase: true);
            var enemyObject = CreateBrain(definition, 1.5f, out var brain, out var body, out var targetObject);
            var attackCount = 0;
            brain.AttackRequested += _ => attackCount++;

            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Chasing));
            Assert.That(attackCount, Is.EqualTo(0));

            targetObject.transform.position = new Vector3(0.5f, 0f, 0f);
            InvokeFixedUpdate(brain);
            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Attacking));
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));
            Assert.That(attackCount, Is.EqualTo(1));

            Object.DestroyImmediate(targetObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Brain_AlwaysChaseOn_PauseStopsAndResumeChasesAgain()
        {
            var definition = CreateDefinition(alwaysChase: true);
            var enemyObject = CreateBrain(definition, 100f, out var brain, out var body, out var targetObject);

            InvokeFixedUpdate(brain);
            Assert.That(body.linearVelocity.x, Is.EqualTo(2f).Within(0.001f));

            Time.timeScale = 0f;
            InvokeFixedUpdate(brain);
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));

            Time.timeScale = 1f;
            InvokeFixedUpdate(brain);
            Assert.That(brain.State, Is.EqualTo(EnemyAiState.Chasing));
            Assert.That(body.linearVelocity.x, Is.EqualTo(2f).Within(0.001f));

            Object.DestroyImmediate(targetObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Brain_AlwaysChaseOn_DeathStopsChasing()
        {
            var definition = CreateDefinition(alwaysChase: true);
            var enemyObject = CreateActor(definition, out var lifecycle, out _);
            var targetObject = new GameObject("Target");
            targetObject.transform.position = new Vector3(100f, 0f, 0f);
            lifecycle.SetTarget(targetObject.transform);
            var body = enemyObject.GetComponent<Rigidbody2D>();

            InvokeFixedUpdate(lifecycle.Brain);
            Assert.That(lifecycle.Brain.State, Is.EqualTo(EnemyAiState.Chasing));

            Assert.That(lifecycle.ApplyDamage(100f), Is.True);
            InvokeFixedUpdate(lifecycle.Brain);

            Assert.That(lifecycle.Brain.State, Is.EqualTo(EnemyAiState.Dead));
            Assert.That(body.linearVelocity, Is.EqualTo(Vector2.zero));

            Object.DestroyImmediate(targetObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Brain_AttackCooldown_PreventsDuplicateRequestInSameInterval()
        {
            var definition = CreateDefinition();
            var enemyObject = new GameObject("Enemy");
            var targetObject = new GameObject("Target");
            enemyObject.SetActive(false);
            enemyObject.AddComponent<Rigidbody2D>();
            var health = enemyObject.AddComponent<EnemyHealth>();
            var brain = enemyObject.AddComponent<EnemyBrain2D>();
            health.Initialize(definition);
            brain.Configure(definition, targetObject.transform);
            enemyObject.SetActive(true);
            targetObject.transform.position = new Vector3(0.5f, 0f, 0f);

            var attackCount = 0;
            brain.AttackRequested += _ => attackCount++;
            InvokeFixedUpdate(brain);
            InvokeFixedUpdate(brain);

            Assert.That(attackCount, Is.EqualTo(1));

            Object.DestroyImmediate(targetObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Lifecycle_LethalDamage_ConvertsEnemyToTriggerCorpse()
        {
            var definition = CreateDefinition();
            var enemyObject = CreateActor(definition, out var lifecycle, out var collider);

            Assert.That(lifecycle.ApplyDamage(100f), Is.True);

            Assert.That(lifecycle.Health.IsAlive, Is.False);
            Assert.That(lifecycle.Brain.State, Is.EqualTo(EnemyAiState.Dead));
            Assert.That(lifecycle.Brain.enabled, Is.False);
            Assert.That(lifecycle.Corpse.IsAvailable, Is.True);
            Assert.That(lifecycle.Corpse.RemainingLifetime, Is.EqualTo(10f));
            Assert.That(collider.isTrigger, Is.True);
            Assert.That(enemyObject.GetComponent<Rigidbody2D>().bodyType, Is.EqualTo(RigidbodyType2D.Kinematic));

            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Difficulty_HealthMultiplier_ScalesRuntimeHealthOnly()
        {
            var definition = CreateDefinition();
            var enemyObject = CreateActor(definition, out var lifecycle, out _);
            var otherObject = CreateActor(definition, out var other, out _);

            Assert.That(lifecycle.ApplyDifficulty(1.5f, 1f), Is.True);

            Assert.That(lifecycle.HealthMultiplier, Is.EqualTo(1.5f));
            Assert.That(lifecycle.Health.MaxHealth, Is.EqualTo(150f));
            Assert.That(lifecycle.Health.CurrentHealth, Is.EqualTo(150f));
            Assert.That(definition.MaxHealth, Is.EqualTo(100f));
            Assert.That(other.Health.MaxHealth, Is.EqualTo(100f));

            Assert.That(lifecycle.ApplyDamage(100f), Is.True);
            Assert.That(lifecycle.Health.IsAlive, Is.True);
            Assert.That(lifecycle.Health.CurrentHealth, Is.EqualTo(50f));

            Object.DestroyImmediate(otherObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Difficulty_DamageMultiplier_ScalesRuntimeDamageOnly()
        {
            var definition = CreateDefinition();
            var enemyObject = CreateActor(definition, out var lifecycle, out _);
            var otherObject = CreateActor(definition, out var other, out _);

            Assert.That(lifecycle.ApplyDifficulty(1f, 2f), Is.True);

            Assert.That(lifecycle.DamageMultiplier, Is.EqualTo(2f));
            Assert.That(definition.AttackDamage * lifecycle.DamageMultiplier, Is.EqualTo(20f));
            Assert.That(definition.AttackDamage, Is.EqualTo(10f));
            Assert.That(other.DamageMultiplier, Is.EqualTo(1f));
            Assert.That(lifecycle.Health.MaxHealth, Is.EqualTo(100f));

            Object.DestroyImmediate(otherObject);
            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [TestCase(0f, 1f)]
        [TestCase(-1f, 1f)]
        [TestCase(float.NaN, 1f)]
        [TestCase(float.PositiveInfinity, 1f)]
        [TestCase(1f, 0f)]
        [TestCase(1f, -1f)]
        [TestCase(1f, float.NaN)]
        [TestCase(1f, float.PositiveInfinity)]
        public void Difficulty_InvalidMultiplier_IsRejectedWithoutChanges(float healthMultiplier, float damageMultiplier)
        {
            var definition = CreateDefinition();
            var enemyObject = CreateActor(definition, out var lifecycle, out _);

            Assert.That(lifecycle.ApplyDifficulty(healthMultiplier, damageMultiplier), Is.False);

            Assert.That(lifecycle.HealthMultiplier, Is.EqualTo(1f));
            Assert.That(lifecycle.DamageMultiplier, Is.EqualTo(1f));
            Assert.That(lifecycle.Health.MaxHealth, Is.EqualTo(100f));
            Assert.That(lifecycle.Health.CurrentHealth, Is.EqualTo(100f));

            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Difficulty_AfterDeath_IsIgnored()
        {
            var definition = CreateDefinition();
            var enemyObject = CreateActor(definition, out var lifecycle, out _);
            Assert.That(lifecycle.ApplyDamage(100f), Is.True);

            Assert.That(lifecycle.ApplyDifficulty(2f, 2f), Is.False);

            Assert.That(lifecycle.Health.IsAlive, Is.False);
            Assert.That(lifecycle.Health.CurrentHealth, Is.EqualTo(0f));
            Assert.That(lifecycle.HealthMultiplier, Is.EqualTo(1f));
            Assert.That(lifecycle.DamageMultiplier, Is.EqualTo(1f));
            Assert.That(lifecycle.Corpse.IsAvailable, Is.True);

            Object.DestroyImmediate(enemyObject);
            Object.DestroyImmediate(definition);
        }

        [Test]
        public void Difficulty_MultiplierOne_KeepsWarriorBehavior()
        {
            var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(
                "Assets/_Project/Data/Enemies/Enemy_Warrior.asset");
            Assert.That(definition, Is.Not.Null);
            var maxHealth = definition.MaxHealth;
            var attackDamage = definition.AttackDamage;
            var enemyObject = CreateActor(definition, out var lifecycle, out var collider);

            Assert.That(lifecycle.HealthMultiplier, Is.EqualTo(1f));
            Assert.That(lifecycle.DamageMultiplier, Is.EqualTo(1f));
            Assert.That(lifecycle.ApplyDifficulty(1f, 1f), Is.True);

            Assert.That(lifecycle.Health.MaxHealth, Is.EqualTo(maxHealth));
            Assert.That(lifecycle.Health.CurrentHealth, Is.EqualTo(maxHealth));
            Assert.That(definition.AttackDamage * lifecycle.DamageMultiplier, Is.EqualTo(attackDamage));
            Assert.That(definition.MaxHealth, Is.EqualTo(maxHealth));
            Assert.That(definition.AttackDamage, Is.EqualTo(attackDamage));

            Assert.That(lifecycle.ApplyDamage(maxHealth), Is.True);
            Assert.That(lifecycle.Health.IsAlive, Is.False);
            Assert.That(lifecycle.Corpse.IsAvailable, Is.True);
            Assert.That(lifecycle.Corpse.RemainingLifetime, Is.EqualTo(definition.CorpseLifetime));
            Assert.That(collider.isTrigger, Is.True);

            Object.DestroyImmediate(enemyObject);
        }

        [Test]
        public void AuthoredAssets_HaveExpectedReferences()
        {
            var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(
                "Assets/_Project/Data/Enemies/Enemy_Warrior.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                "Assets/Scenes/Test/EnemyCorpseTest.unity");

            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.IsValid, Is.True);
            Assert.That(definition.Id, Is.EqualTo("enemy.warrior"));
            Assert.That(definition.CorpseLifetime, Is.EqualTo(10f));
            Assert.That(definition.AttackDamage, Is.EqualTo(10f));
            Assert.That(definition.DetectionRange, Is.EqualTo(6f));
            Assert.That(definition.AlwaysChase, Is.True);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(scene, Is.Not.Null);

            var lifecycle = prefab.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle, Is.Not.Null);
            Assert.That(lifecycle.Definition, Is.SameAs(definition));
            Assert.That(prefab.GetComponent<EnemyHealth>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<EnemyBrain2D>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<EnemyCorpse>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<Collider2D>().isTrigger, Is.False);

            var adapter = prefab.GetComponent("EnemyPossessableCorpseAdapter");
            Assert.That(adapter, Is.Not.Null);
            var adapterData = new SerializedObject(adapter);
            Assert.That(adapterData.FindProperty("body").objectReferenceValue, Is.Not.Null);
            Assert.That(prefab.GetComponent("EnemyMeleeDamageAdapter"), Is.Not.Null);
        }

        private static GameObject CreateActor(
            EnemyDefinition definition,
            out EnemyLifecycle2D lifecycle,
            out BoxCollider2D collider)
        {
            var enemyObject = new GameObject("Enemy");
            enemyObject.SetActive(false);
            enemyObject.AddComponent<Rigidbody2D>();
            collider = enemyObject.AddComponent<BoxCollider2D>();
            enemyObject.AddComponent<EnemyHealth>();
            enemyObject.AddComponent<EnemyBrain2D>();
            enemyObject.AddComponent<EnemyCorpse>();
            lifecycle = enemyObject.AddComponent<EnemyLifecycle2D>();
            lifecycle.Configure(definition);
            enemyObject.SetActive(true);
            return enemyObject;
        }

        private static GameObject CreateBrain(
            EnemyDefinition definition,
            float targetDistance,
            out EnemyBrain2D brain,
            out Rigidbody2D body,
            out GameObject targetObject)
        {
            var enemyObject = new GameObject("Enemy");
            targetObject = new GameObject("Target");
            enemyObject.SetActive(false);
            body = enemyObject.AddComponent<Rigidbody2D>();
            var health = enemyObject.AddComponent<EnemyHealth>();
            brain = enemyObject.AddComponent<EnemyBrain2D>();
            health.Initialize(definition);
            brain.Configure(definition, targetObject.transform);
            enemyObject.SetActive(true);
            targetObject.transform.position = new Vector3(targetDistance, 0f, 0f);
            return enemyObject;
        }

        private static void InvokeFixedUpdate(EnemyBrain2D brain)
        {
            typeof(EnemyBrain2D)
                .GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(brain, null);
        }

        private static EnemyDefinition CreateDefinition(float corpseLifetime = 10f, bool alwaysChase = false)
        {
            var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("id").stringValue = "enemy.test";
            serialized.FindProperty("displayName").stringValue = "Test Enemy";
            serialized.FindProperty("maxHealth").floatValue = 100f;
            serialized.FindProperty("moveSpeed").floatValue = 2f;
            serialized.FindProperty("detectionRange").floatValue = 6f;
            serialized.FindProperty("alwaysChase").boolValue = alwaysChase;
            serialized.FindProperty("attackRange").floatValue = 1f;
            serialized.FindProperty("attackDamage").floatValue = 10f;
            serialized.FindProperty("attackInterval").floatValue = 1f;
            serialized.FindProperty("leavesPossessableCorpse").boolValue = true;
            serialized.FindProperty("corpseLifetime").floatValue = corpseLifetime;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return definition;
        }
    }
}
