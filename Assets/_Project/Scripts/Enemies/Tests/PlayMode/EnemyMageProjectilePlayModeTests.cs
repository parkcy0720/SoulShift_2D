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
    /// 마법사 원거리 투사체를 실제 프리팹으로 확인한다. 플레이어 쪽 타입(Assembly-CSharp)은 이 어셈블리가
    /// 직접 참조할 수 없으므로 Player 프리팹을 Instantiate하고 리플렉션으로 읽는다.
    /// </summary>
    public sealed class EnemyMageProjectilePlayModeTests
    {
        private const string PrefabRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string DataRoot = "Assets/_Project/Data/Enemies/";

        private GameObject player;
        private GameObject gameFlowObject;
        private GameObject mapBoundsObject;
        private GameObject obstacle;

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

            EnemyProjectile2D.DestroyAll();
            if (player != null) Object.Destroy(player);
            if (gameFlowObject != null) Object.Destroy(gameFlowObject);
            if (mapBoundsObject != null) Object.Destroy(mapBoundsObject);
            if (obstacle != null) Object.Destroy(obstacle);
        }

        private static EnemyLifecycle2D SpawnEnemy(string prefabName, Vector2 position, Transform target)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + prefabName + ".prefab");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            lifecycle.SetTarget(target);
            return lifecycle;
        }

        /// <summary>충돌체가 없는 대상. 투사체는 아무것도 맞히지 않고 지나간다.</summary>
        private static Transform CreateDummyTarget(Vector2 position)
        {
            return new GameObject("DummyTarget") { transform = { position = position } }.transform;
        }

        private GameObject CreatePlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>(DataRoot + "Body_Warrior.asset");
            var state = PlayerState();
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            return player;
        }

        private Component PlayerState()
        {
            return player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");
        }

        private float PlayerHp()
        {
            var state = PlayerState();
            return (float)state.GetType().GetProperty("CurrentHp").GetValue(state);
        }

        private static float DamageOf(string definitionName)
        {
            return AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DataRoot + definitionName + ".asset").AttackDamage;
        }

        private static float IntervalOf(string definitionName)
        {
            return AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DataRoot + definitionName + ".asset").AttackInterval;
        }

        [UnityTest]
        public IEnumerator Fires_OneProjectilePerAttackInterval()
        {
            float interval = IntervalOf("Enemy_Mage");
            var mage = SpawnEnemy("Enemy_Mage", Vector2.zero, CreateDummyTarget(new Vector2(4f, 0f)));

            yield return new WaitForSeconds(interval * 0.4f);
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(1), "첫 발");

            yield return new WaitForSeconds(interval);
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(2), "간격마다 1발");
            Assert.That(mage.Brain.State, Is.EqualTo(EnemyAiState.Attacking));
        }

        [UnityTest]
        public IEnumerator Hit_DamagesPlayerOnce_AndProjectileDisappears()
        {
            float interval = IntervalOf("Enemy_Mage");
            CreatePlayer(new Vector2(3f, 0f));
            float maxHp = PlayerHp();
            SpawnEnemy("Enemy_Mage", Vector2.zero, player.transform);

            // 3유닛 / 속도 8 = 약 0.4초에 명중한다. 두 번째 발사(interval)는 아직 날아오는 중이다.
            yield return new WaitForSeconds(0.65f);

            Assert.That(0.65f, Is.LessThan(interval));
            Assert.That(PlayerHp(), Is.EqualTo(maxHp - DamageOf("Enemy_Mage")), "피해 1회");
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0), "명중 시 소멸");
        }

        [UnityTest]
        public IEnumerator Projectile_PassesThroughOtherEnemies_WithoutDamage()
        {
            var bystander = SpawnEnemy("Enemy_Warrior", new Vector2(2f, 0f), null);
            bystander.Brain.enabled = false;
            var mage = SpawnEnemy("Enemy_Mage", Vector2.zero, CreateDummyTarget(new Vector2(4f, 0f)));
            float bystanderHp = bystander.Health.CurrentHealth;
            float mageHp = mage.Health.CurrentHealth;

            yield return new WaitForSeconds(0.6f);

            Assert.That(bystander.Health.CurrentHealth, Is.EqualTo(bystanderHp));
            Assert.That(mage.Health.CurrentHealth, Is.EqualTo(mageHp));
            Assert.That(EnemyProjectile2D.LiveCount, Is.GreaterThanOrEqualTo(1), "적을 맞히고 사라지지 않는다");
        }

        [UnityTest]
        public IEnumerator Projectile_ExpiresAfterLifetime_AndMageDeathStopsFiring()
        {
            float interval = IntervalOf("Enemy_Mage");
            var mage = SpawnEnemy("Enemy_Mage", Vector2.zero, CreateDummyTarget(new Vector2(4f, 0f)));
            yield return new WaitForSeconds(interval * 0.4f);
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(1));

            mage.ApplyDamage(10000f);
            yield return new WaitForSeconds(interval * 2f);
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(1), "사망 후 새 투사체가 없다(이미 날아간 발은 유지)");

            // 수명 2초가 지나면 명중하지 않아도 사라진다.
            yield return new WaitForSeconds(1.2f);
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Pause_FreezesProjectile()
        {
            SpawnEnemy("Enemy_Mage", Vector2.zero, CreateDummyTarget(new Vector2(4f, 0f)));
            yield return new WaitForSeconds(0.15f);
            var projectile = Object.FindFirstObjectByType<EnemyProjectile2D>();
            Assert.That(projectile, Is.Not.Null);

            Time.timeScale = 0f;
            yield return null;
            var frozenAt = projectile.transform.position;
            float frozenLifetime = projectile.RemainingLifetime;
            yield return new WaitForSecondsRealtime(0.3f);

            Assert.That(projectile.transform.position, Is.EqualTo(frozenAt));
            Assert.That(projectile.RemainingLifetime, Is.EqualTo(frozenLifetime));

            Time.timeScale = 1f;
            yield return new WaitForSeconds(0.1f);
            Assert.That(projectile.transform.position.x, Is.GreaterThan(frozenAt.x));
        }

        [UnityTest]
        public IEnumerator RunReset_ClearsRemainingProjectiles()
        {
            var flowType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("SoulShift.Core.GameFlow")).First(t => t != null);
            gameFlowObject = new GameObject("GameFlow");
            var flow = gameFlowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));

            var mage = SpawnEnemy("Enemy_Mage", Vector2.zero, CreateDummyTarget(new Vector2(4f, 0f)));
            yield return new WaitForSeconds(0.4f);
            Assert.That(EnemyProjectile2D.LiveCount, Is.GreaterThan(0));
            mage.ApplyDamage(10000f); // 재시작 직후 새 발이 생기지 않게 한다.

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0));
            Assert.That(Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator RunReset_ClearsProjectiles_EvenAfterShooterIsDestroyed()
        {
            var flowType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("SoulShift.Core.GameFlow")).First(t => t != null);
            gameFlowObject = new GameObject("GameFlow");
            var flow = gameFlowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));

            var mage = SpawnEnemy("Enemy_Mage", Vector2.zero, CreateDummyTarget(new Vector2(4f, 0f)));
            yield return new WaitForSeconds(0.4f);
            Assert.That(EnemyProjectile2D.LiveCount, Is.GreaterThan(0));

            // 발사자를 완전히 파괴한 뒤(구독자가 사라진 상태)에 재시작한다.
            Object.Destroy(mage.gameObject);
            yield return null;
            Assert.That(mage == null, Is.True);
            Assert.That(EnemyProjectile2D.LiveCount, Is.GreaterThan(0), "발사자가 사라져도 투사체는 남아 있다");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0));
            Assert.That(Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None), Is.Empty);
        }

        /// <summary>플레이 가능 범위를 [-5,5]x[-5,5]로 둔 MapBounds를 만든다. Core 타입은 직접 참조할 수 없어 리플렉션을 쓴다.</summary>
        private void CreateMapBounds()
        {
            var boundsType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("SoulShift.Core.MapBounds")).First(t => t != null);
            mapBoundsObject = new GameObject("MapBounds");
            var bounds = mapBoundsObject.AddComponent(boundsType);
            var area = new Rect(-5f, -5f, 10f, 10f);
            boundsType.GetMethod("Configure").Invoke(bounds, new object[] { area, area });
        }

        private IEnumerator WaitForFirstProjectile()
        {
            float deadline = Time.time + 1f;
            while (EnemyProjectile2D.LiveCount == 0 && Time.time < deadline)
            {
                yield return null;
            }

            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator MapBounds_RemovesProjectileAtBoundary_BeforeLifetime()
        {
            CreateMapBounds();
            var mage = SpawnEnemy("Enemy_Mage", Vector2.zero, CreateDummyTarget(new Vector2(4f, 0f)));
            yield return WaitForFirstProjectile();
            mage.ApplyDamage(10000f); // 더 쏘지 않게 한다.

            // 경계(x=5)까지 5유닛 / 속도 8 = 약 0.63초. 수명(2초)보다 훨씬 먼저 사라져야 한다.
            yield return new WaitForSeconds(0.9f);

            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator MapBounds_PlayerBeyondBoundary_TakesNoDamage()
        {
            CreateMapBounds();
            CreatePlayer(new Vector2(7f, 0f));
            float maxHp = PlayerHp();
            var mage = SpawnEnemy("Enemy_Mage", Vector2.zero, player.transform);
            yield return WaitForFirstProjectile();
            mage.ApplyDamage(10000f);

            yield return new WaitForSeconds(1.2f);

            Assert.That(PlayerHp(), Is.EqualTo(maxHp), "경계 너머 플레이어는 맞지 않는다");
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator MapBounds_PlayerInsideBoundary_StillTakesDamage()
        {
            CreateMapBounds();
            CreatePlayer(new Vector2(3f, 0f));
            float maxHp = PlayerHp();
            SpawnEnemy("Enemy_Mage", Vector2.zero, player.transform);

            yield return new WaitForSeconds(0.65f);

            Assert.That(PlayerHp(), Is.EqualTo(maxHp - DamageOf("Enemy_Mage")));
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator MapBounds_ObstacleIsPassedThrough()
        {
            CreateMapBounds();
            obstacle = new GameObject("Obstacle") { transform = { position = new Vector3(2f, 0f, 0f) } };
            obstacle.AddComponent<BoxCollider2D>().size = new Vector2(1f, 4f);
            var mage = SpawnEnemy("Enemy_Mage", Vector2.zero, CreateDummyTarget(new Vector2(4f, 0f)));
            yield return WaitForFirstProjectile();
            mage.ApplyDamage(10000f);

            yield return new WaitForSeconds(0.4f); // 약 3.2유닛: 장애물(x=1.5~2.5)을 지났다.

            var projectile = Object.FindFirstObjectByType<EnemyProjectile2D>();
            Assert.That(projectile, Is.Not.Null, "장애물에서 사라지지 않는다");
            Assert.That(projectile.transform.position.x, Is.GreaterThan(2.5f));
        }

        [UnityTest]
        public IEnumerator OtherEnemies_StayMelee_NoProjectile([Values("Enemy_Warrior", "Enemy_Golem", "Enemy_Assassin")] string prefabName)
        {
            var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DataRoot + prefabName + ".asset");
            CreatePlayer(new Vector2(definition.AttackRange * 0.5f, 0f));
            float maxHp = PlayerHp();
            SpawnEnemy(prefabName, Vector2.zero, player.transform);

            yield return new WaitForSeconds(0.3f);

            Assert.That(PlayerHp(), Is.EqualTo(maxHp - definition.AttackDamage), "근접 즉시 피해");
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0));
        }
    }
}
#endif
