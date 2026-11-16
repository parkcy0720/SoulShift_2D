#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.ShopEffects.Tests
{
    /// <summary>
    /// 상점 메테오(#417) 실행기 시험(TC-43). 화면은 (-10..10, -5..5), 난수는 고정(0.5 = 화면 중앙)으로 주입한다.
    /// 시간은 Advance로 결정적으로 진행하고, 정지는 실제 프레임(Update)에서 timeScale 0으로 확인한다.
    /// </summary>
    public sealed class ShopMeteorEffectPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";

        private readonly List<Object> created = new List<Object>();
        private ShopMeteorEffect effect;
        private Camera view;
        private EnemyDefinition definition;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var cameraObject = new GameObject("MeteorTestCamera") { tag = "MainCamera" };
            created.Add(cameraObject);
            view = cameraObject.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 5f;
            view.aspect = 2f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            var effectObject = new GameObject("MeteorEffect");
            created.Add(effectObject);
            effect = effectObject.AddComponent<ShopMeteorEffect>();
            effect.SetRandomSource(() => 0.5f);
            definition = CreateDefinition(10000f);
            created.Add(definition);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            effect.CancelAll();
            foreach (var instance in created)
            {
                if (instance != null) Object.DestroyImmediate(instance);
            }

            created.Clear();
            foreach (var flash in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            {
                if (flash.name.StartsWith("ShopEffectFlash") || flash.name.StartsWith("ShopMeteorBody")) Object.DestroyImmediate(flash.gameObject);
            }
        }

        private static EnemyDefinition CreateDefinition(float maxHealth)
        {
            var value = ScriptableObject.CreateInstance<EnemyDefinition>();
            var serialized = new SerializedObject(value);
            serialized.FindProperty("id").stringValue = "enemy.shopmeteor.test";
            serialized.FindProperty("displayName").stringValue = "Shop Meteor Test";
            serialized.FindProperty("maxHealth").floatValue = maxHealth;
            serialized.FindProperty("moveSpeed").floatValue = 2f;
            serialized.FindProperty("detectionRange").floatValue = 6f;
            serialized.FindProperty("attackRange").floatValue = 1f;
            serialized.FindProperty("attackDamage").floatValue = 10f;
            serialized.FindProperty("attackInterval").floatValue = 1f;
            serialized.FindProperty("corpseLifetime").floatValue = 10f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return value;
        }

        private EnemyHealth SpawnTarget(Vector2 position, string name = "Target")
        {
            var go = new GameObject(name);
            created.Add(go);
            go.transform.position = position;
            var collider = go.AddComponent<CircleCollider2D>();
            collider.radius = 0.25f;
            var health = go.AddComponent<EnemyHealth>();
            go.AddComponent<EnemyStatusEffects>();
            Assert.That(health.Initialize(definition), Is.True);
            return health;
        }

        // 한 번에 끝까지 진행한다(0.01초 단위). 낙하 0.35초 + 간격 0.12초 x 7이 모두 지나가도록 넉넉히.
        private void RunToEnd(float seconds = 3f)
        {
            for (var t = 0f; t < seconds; t += 0.01f) effect.Advance(0.01f);
        }

        [Test]
        public void Cast_DropsEightMeteors_EachExplodesOnce()
        {
            var hits = 0;
            effect.Exploded += (_, __) => hits++;

            Assert.That(effect.Cast(), Is.True);
            RunToEnd();

            Assert.That(hits, Is.EqualTo(8));
            Assert.That(effect.ActiveRunCount, Is.EqualTo(0));
        }

        [Test]
        public void Explosions_AreSpacedByTheSpawnInterval()
        {
            var times = new List<float>();
            var clock = 0f;
            effect.Exploded += (_, __) => times.Add(clock);

            effect.Cast();
            for (; clock < 3f; clock += 0.01f) effect.Advance(0.01f);

            Assert.That(times.Count, Is.EqualTo(8));
            for (var i = 1; i < times.Count; i++)
            {
                Assert.That(times[i] - times[i - 1], Is.EqualTo(0.12f).Within(0.015f), $"{i - 1}→{i}");
            }
        }

        [Test]
        public void Blast_HitsInsideRadius_NotOutside_AndDealsConfiguredDamage()
        {
            Assert.That(effect.Configure(1, 0.12f, 2f, 40f), Is.True);
            var inside = SpawnTarget(new Vector2(1.5f, 0f), "Inside");
            var outside = SpawnTarget(new Vector2(3f, 0f), "Outside");

            effect.Cast();
            RunToEnd();

            Assert.That(inside.CurrentHealth, Is.EqualTo(10000f - 40f).Within(0.01f));
            Assert.That(outside.CurrentHealth, Is.EqualTo(10000f));
        }

        [Test]
        public void EightBlasts_OnTheSameSpot_StackToEightTimesDamage()
        {
            var target = SpawnTarget(new Vector2(0.5f, 0f));

            effect.Cast();
            RunToEnd();

            Assert.That(target.CurrentHealth, Is.EqualTo(10000f - 8 * 40f).Within(0.01f));
        }

        [Test]
        public void BodyDiameter_IsDisplayOnly_NoDamageFromTheFallingBody()
        {
            // 운석 본체(지름 1)가 대상 위를 지나가도 착탄 전에는 피해가 없다. 착탄 지점은 화면 중앙(0,0), 대상은 중앙 위쪽 3유닛(폭발 밖).
            Assert.That(effect.Configure(1, 0.12f, 2f, 40f, 1f), Is.True);
            var target = SpawnTarget(new Vector2(0f, 3f));

            effect.Cast();
            for (var i = 0; i < 90; i++) effect.Advance(0.01f); // 착탄 전(0.9초)
            Assert.That(target.CurrentHealth, Is.EqualTo(10000f));
            for (var i = 0; i < 20; i++) effect.Advance(0.01f); // 착탄 후
            Assert.That(target.CurrentHealth, Is.EqualTo(10000f), "폭발 반경 밖이므로 본체가 지나간 자리도 무피해");
        }

        [Test]
        public void AllyMob_IsExcluded_NonAllyInSameBlastIsHit()
        {
            Assert.That(effect.Configure(1, 0.12f, 2f, 40f), Is.True);
            var ally = SpawnTarget(new Vector2(0.5f, 0f), "Ally");
            var enemy = SpawnTarget(new Vector2(-0.5f, 0f), "Enemy");
            Assert.That(ally.GetComponent<EnemyStatusEffects>().ConvertToAlly(1, 5f), Is.True);

            effect.Cast();
            RunToEnd();

            Assert.That(ally.CurrentHealth, Is.EqualTo(10000f), "정신 지배로 아군이 된 잡몹은 맞지 않는다");
            Assert.That(enemy.CurrentHealth, Is.EqualTo(10000f - 40f).Within(0.01f));
        }

        [Test]
        public void Player_TakesNoDamage()
        {
            Assert.That(effect.Configure(1, 0.12f, 2f, 40f), Is.True);
            var playerObject = new GameObject("Player");
            created.Add(playerObject);
            playerObject.transform.position = new Vector2(0.5f, 0f);
            playerObject.AddComponent<CircleCollider2D>().radius = 0.4f;
            var player = playerObject.AddComponent<FakePlayerHealth>();

            effect.Cast();
            RunToEnd();

            Assert.That(player.DamageCalls, Is.EqualTo(0));
        }

        [Test]
        public void LandingPoints_AreAlwaysInsideTheScreen()
        {
            var rng = new System.Random(7);
            effect.SetRandomSource(() => (float)rng.NextDouble());
            var points = new List<Vector2>();
            effect.Exploded += (point, _) => points.Add(point);

            for (var run = 0; run < 5; run++) effect.Cast();
            RunToEnd();

            Assert.That(points.Count, Is.EqualTo(40));
            foreach (var point in points)
            {
                Assert.That(point.x, Is.InRange(-10f, 10f));
                Assert.That(point.y, Is.InRange(-5f, 5f));
            }
        }

        [UnityTest]
        public IEnumerator Pause_TimeScaleZero_StopsTheFall_AndResumeContinues()
        {
            var hits = 0;
            effect.Exploded += (_, __) => hits++;
            effect.Cast();

            Time.timeScale = 0f;
            for (var i = 0; i < 30; i++) yield return null;
            Assert.That(hits, Is.EqualTo(0), "정지 중에는 낙하·폭발이 진행되지 않는다");
            Assert.That(effect.ActiveRunCount, Is.EqualTo(1));

            Time.timeScale = 1f;
            var deadline = Time.realtimeSinceStartup + 10f;
            while (hits < 8 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(hits, Is.EqualTo(8), "정지를 풀면 이어서 8번 폭발한다");
        }

        [Test]
        public void CancelAll_RemovesPendingMeteors_WithoutExploding()
        {
            var hits = 0;
            effect.Exploded += (_, __) => hits++;
            effect.Cast();
            RunToEnd(0.2f);
            effect.CancelAll();
            RunToEnd();

            Assert.That(hits, Is.LessThan(8));
            Assert.That(effect.ActiveRunCount, Is.EqualTo(0));
        }

        [Test]
        public void Cast_WithoutOrthographicCamera_ReturnsFalse()
        {
            view.orthographic = false;
            Assert.That(effect.Cast(), Is.False);
        }

        [Test]
        public void RealPrefabs_EnemiesAndBosses_TakeTheSameDamage()
        {
            Assert.That(effect.Configure(1, 0.12f, 2f, 40f), Is.True);
            var paths = new[]
            {
                EnemyRoot + "Enemy_Warrior", EnemyRoot + "Enemy_Mage", EnemyRoot + "Enemy_Assassin", EnemyRoot + "Enemy_Golem",
                EnemyRoot + "Mob_ShadowA", BossRoot + "Boss_Mid1", BossRoot + "Boss_Mid2", BossRoot + "Boss_Final",
            };

            foreach (var path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
                Assert.That(prefab, Is.Not.Null, path);
                var instance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                created.Add(instance);
                var health = instance.GetComponent<EnemyHealth>();
                var before = health.CurrentHealth;

                effect.Cast();
                RunToEnd();

                Assert.That(before - health.CurrentHealth, Is.EqualTo(Mathf.Min(40f, before)).Within(0.01f), path);
                Object.DestroyImmediate(instance);
            }
        }

        private sealed class FakePlayerHealth : MonoBehaviour, IDamageable
        {
            public int DamageCalls;
            public bool IsAlive => true;
            public float CurrentHealth => 100f;
            public float MaxHealth => 100f;

            public bool TryTakeDamage(DamageInfo damage)
            {
                DamageCalls++;
                return true;
            }
        }
    }
}
#endif
