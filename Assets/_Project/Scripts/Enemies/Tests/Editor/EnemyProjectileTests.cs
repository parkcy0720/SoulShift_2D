using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Enemies.Tests
{
    public sealed class EnemyProjectileTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Enemies/EnemyProjectile.prefab";

        private GameObject projectileObject;
        private EnemyProjectile2D projectile;

        [SetUp]
        public void SetUp()
        {
            projectileObject = new GameObject("Projectile");
            projectile = projectileObject.AddComponent<EnemyProjectile2D>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(projectileObject);

        [Test]
        public void Launch_WithValidSettings_NormalizesDirection()
        {
            Assert.That(projectile.Launch(new Vector2(0f, 5f), 8f, 2f, 0.15f, _ => true), Is.True);

            Assert.That(projectile.Direction, Is.EqualTo(Vector2.up));
            Assert.That(projectile.RemainingLifetime, Is.EqualTo(2f));
        }

        [Test]
        public void Launch_WithInvalidSettings_ReturnsFalse(
            [Values(0f, -1f)] float speed)
        {
            Assert.That(projectile.Launch(Vector2.right, speed, 2f, 0.15f, _ => true), Is.False);
            Assert.That(projectile.Launch(Vector2.right, 8f, speed, 0.15f, _ => true), Is.False);
            Assert.That(projectile.Launch(Vector2.zero, 8f, 2f, 0.15f, _ => true), Is.False);
            Assert.That(projectile.Launch(Vector2.right, 8f, 2f, 0.15f, null), Is.False);
        }

        [Test]
        public void Step_MovesStraightBySpeedTimesDelta()
        {
            projectile.Launch(new Vector2(1f, 1f), 8f, 2f, 0.15f, _ => false);

            projectile.Step(0.25f);

            var expected = new Vector2(1f, 1f).normalized * 2f;
            Assert.That((Vector2)projectileObject.transform.position, Is.EqualTo(expected).Using(Vector2EqualityComparer.Instance));
            Assert.That(projectile.RemainingLifetime, Is.EqualTo(1.75f).Within(0.0001f));
        }

        [Test]
        public void Step_NonPositiveDelta_DoesNotMove()
        {
            projectile.Launch(Vector2.right, 8f, 2f, 0.15f, _ => false);

            projectile.Step(0f);
            projectile.Step(-1f);

            Assert.That(projectileObject.transform.position, Is.EqualTo(Vector3.zero));
            Assert.That(projectile.RemainingLifetime, Is.EqualTo(2f));
        }

        [Test]
        public void Prefab_HasProjectileAndPlaceholderSprite()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);

            Assert.That(prefab, Is.Not.Null);
            Assert.That(prefab.GetComponent<EnemyProjectile2D>(), Is.Not.Null);
            var renderer = prefab.GetComponent<SpriteRenderer>();
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.sprite, Is.Not.Null);
            // 적끼리·플레이어와 물리 충돌하지 않도록 collider·Rigidbody가 없어야 한다.
            Assert.That(prefab.GetComponent<Collider2D>(), Is.Null);
            Assert.That(prefab.GetComponent<Rigidbody2D>(), Is.Null);
        }

        private sealed class Vector2EqualityComparer : System.Collections.Generic.IEqualityComparer<Vector2>
        {
            public static readonly Vector2EqualityComparer Instance = new Vector2EqualityComparer();
            public bool Equals(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 1e-6f;
            public int GetHashCode(Vector2 v) => v.GetHashCode();
        }
    }
}
