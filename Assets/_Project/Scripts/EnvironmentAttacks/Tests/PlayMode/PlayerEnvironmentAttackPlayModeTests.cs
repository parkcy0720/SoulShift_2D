#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Bosses;
using SoulShift.Combat;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.EnvironmentAttacks.Tests
{
    /// <summary>
    /// 플레이어 환경 공격(#423) 실행기 시험(TC-48). 화면은 (-10..10, -5..5), 난수는 고정(0.5)으로 주입한다.
    /// 시간은 Advance로 결정적으로 진행하고, 정지는 실제 프레임(Update)에서 timeScale 0으로 확인한다.
    /// </summary>
    public sealed class PlayerEnvironmentAttackPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";
        private const float Hp = 10000f;

        private readonly List<Object> created = new List<Object>();
        private PlayerEnvironmentAttack attack;
        private EnemyDefinition definition;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var cameraObject = new GameObject("EnvAttackTestCamera") { tag = "MainCamera" };
            created.Add(cameraObject);
            var view = cameraObject.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 5f;
            view.aspect = 2f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            var attackObject = new GameObject("PlayerEnvAttack");
            created.Add(attackObject);
            attack = attackObject.AddComponent<PlayerEnvironmentAttack>();
            attack.SetRandomSource(() => 0.5f);
            definition = CreateDefinition(Hp);
            created.Add(definition);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            attack.CancelAll();
            foreach (var instance in created)
            {
                if (instance != null) Object.DestroyImmediate(instance);
            }

            created.Clear();
            foreach (var leftover in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (leftover != null && leftover.name == PlayerEnvironmentAttack.TelegraphName) Object.DestroyImmediate(leftover.gameObject);
            }
        }

        private static EnemyDefinition CreateDefinition(float maxHealth)
        {
            var value = ScriptableObject.CreateInstance<EnemyDefinition>();
            var serialized = new SerializedObject(value);
            serialized.FindProperty("id").stringValue = "enemy.envattack.test";
            serialized.FindProperty("displayName").stringValue = "Env Attack Test";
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
            go.AddComponent<CircleCollider2D>().radius = 0.25f;
            var health = go.AddComponent<EnemyHealth>();
            go.AddComponent<EnemyStatusEffects>();
            Assert.That(health.Initialize(definition), Is.True);
            return health;
        }

        private void RunSeconds(float seconds)
        {
            for (var t = 0f; t < seconds; t += 0.01f) attack.Advance(0.01f);
        }

        private static int TelegraphCount()
        {
            var count = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t != null && t.gameObject.activeInHierarchy && t.name == PlayerEnvironmentAttack.TelegraphName) count++;
            }

            return count;
        }

        // ── 화로 불꽃 ───────────────────────────────────────────────

        [Test]
        public void Brazier_TelegraphsFourCircles_ThenExplodesAfterOneSecond_DamagingEnemy()
        {
            Assert.That(attack.SpecOf(EnvironmentAttackKind.BrazierFlame).Configure(4, 1f, 20f, 0.5f, 1.5f, 0f, 1.5f, 24f, 25f), Is.Not.Null);
            var enemy = SpawnTarget(new Vector2(3f, 1f));
            var kinds = new List<BossHazardKind>();
            attack.Detonated += (_, shape, __) => kinds.Add(shape.Kind);

            Assert.That(attack.Use(EnvironmentAttackKind.BrazierFlame), Is.True);
            Assert.That(attack.PendingShapeCount, Is.EqualTo(4), "같은 개수(4)를 함께 예고");
            Assert.That(TelegraphCount(), Is.EqualTo(4));

            RunSeconds(0.9f);
            Assert.That(enemy.CurrentHealth, Is.EqualTo(Hp), "예고 중에는 피해가 없다");
            Assert.That(kinds, Is.Empty);

            RunSeconds(0.2f);
            Assert.That(kinds.Count, Is.EqualTo(4));
            Assert.That(kinds, Has.All.EqualTo(BossHazardKind.Circle));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(Hp - 4 * 10f).Within(0.01f), "겹친 범위는 각각 피해(4×10)");
            Assert.That(attack.ActiveCastCount, Is.EqualTo(0));
            Assert.That(TelegraphCount(), Is.EqualTo(0), "폭발 뒤 예고 제거");
        }

        [Test]
        public void Brazier_DamagesOnlyInsideRadius()
        {
            attack.SpecOf(EnvironmentAttackKind.BrazierFlame).Configure(1, 1f, 20f, 0.5f, 1.5f, 0f, 1.5f, 24f, 25f);
            var inside = SpawnTarget(new Vector2(0f, 0f), "Inside");
            var outside = SpawnTarget(new Vector2(0f, 0f) + Vector2.right * 3.5f, "Outside");

            // 원 1개는 두 적 중 하나의 위치에 놓인다(탐색 순서는 보장되지 않음). 두 적은 3.5 떨어져 반경 1.5 밖이므로 정확히 한 마리만 맞는다.
            attack.Use(EnvironmentAttackKind.BrazierFlame);
            RunSeconds(1.1f);

            var damaged = (inside.CurrentHealth < Hp ? 1 : 0) + (outside.CurrentHealth < Hp ? 1 : 0);
            Assert.That(damaged, Is.EqualTo(1), "반경 1.5 밖(3.5 떨어짐)은 무피해");
            Assert.That(inside.CurrentHealth + outside.CurrentHealth, Is.EqualTo(2 * Hp - 10f).Within(0.01f));
        }

        // ── 감시 광선 ───────────────────────────────────────────────

        [Test]
        public void WatcherBeam_FiveBands_HitEnemiesOnTheirRows_NotOthers()
        {
            attack.SpecOf(EnvironmentAttackKind.WatcherBeam).Configure(5, 1.2f, 35f, 0.5f, 1.5f, 0f, 1.5f, 24f, 25f);
            var onRow = SpawnTarget(new Vector2(-6f, 2f), "OnRow");
            var offRow = SpawnTarget(new Vector2(6f, -3.5f), "OffRow");

            Assert.That(attack.Use(EnvironmentAttackKind.WatcherBeam), Is.True);
            Assert.That(attack.PendingShapeCount, Is.EqualTo(5));

            RunSeconds(1.1f);
            Assert.That(onRow.CurrentHealth, Is.EqualTo(Hp), "감시 광선 예고는 1.2초");
            RunSeconds(0.2f);

            // 5줄이 두 적 높이를 번갈아 덮는다(시작 순서는 탐색 순서에 따라 2:3 또는 3:2). 두 행은 5.5 떨어져 서로의 줄에 맞지 않는다.
            var onDamage = Hp - onRow.CurrentHealth;
            var offDamage = Hp - offRow.CurrentHealth;
            Assert.That(onDamage + offDamage, Is.EqualTo(5 * 17.5f).Within(0.01f), "5줄 모두 적중, 줄당 17.5");
            Assert.That(onDamage, Is.GreaterThanOrEqualTo(2 * 17.5f - 0.01f));
            Assert.That(offDamage, Is.GreaterThanOrEqualTo(2 * 17.5f - 0.01f));
        }

        // ── 영혼 균열 ───────────────────────────────────────────────

        [Test]
        public void SoulRift_FansTowardNearestEnemy_FarEnemyOutsideIsUntouched()
        {
            var origin = new GameObject("Origin");
            created.Add(origin);
            origin.transform.position = Vector3.zero;
            attack.SetOrigin(origin.transform);

            var near = SpawnTarget(new Vector2(0f, 4f), "Near");
            var far = SpawnTarget(new Vector2(-9f, 0f), "Far");
            var behind = SpawnTarget(new Vector2(0f, -4.6f), "Behind");

            Assert.That(attack.Use(EnvironmentAttackKind.SoulRift), Is.True);
            Assert.That(attack.PendingShapeCount, Is.EqualTo(3), "3갈래");
            RunSeconds(1.1f);

            Assert.That(near.CurrentHealth, Is.EqualTo(Hp - 30f).Within(0.01f), "가장 가까운 적(위쪽)은 가운데 갈래에 맞는다");
            Assert.That(far.CurrentHealth, Is.EqualTo(Hp));
            Assert.That(behind.CurrentHealth, Is.EqualTo(Hp), "반대 방향은 맞지 않는다");
        }

        [Test]
        public void SoulRift_ProngDirections_FollowTheNearestEnemy_NotAFixedDirection()
        {
            var origin = new GameObject("Origin");
            created.Add(origin);
            attack.SetOrigin(origin.transform);
            SpawnTarget(new Vector2(5f, 0f), "Right");
            var directions = new List<Vector2>();
            attack.Detonated += (_, shape, __) => directions.Add(shape.Direction);

            attack.Use(EnvironmentAttackKind.SoulRift);
            RunSeconds(1.1f);

            Assert.That(directions.Count, Is.EqualTo(3));
            Assert.That((directions[1] - Vector2.right).magnitude, Is.LessThan(1e-3f), "가운데 갈래가 오른쪽 적을 향함");
        }

        // ── 공통 규칙 ───────────────────────────────────────────────

        [Test]
        public void AllyMob_IsExcluded_NonAllyInSameRangeIsHit_AndAllyIsNotAimedAt()
        {
            attack.SpecOf(EnvironmentAttackKind.BrazierFlame).Configure(1, 1f, 20f, 0.5f, 1.5f, 0f, 1.5f, 24f, 25f);
            var ally = SpawnTarget(new Vector2(0.5f, 0f), "Ally");
            var enemy = SpawnTarget(new Vector2(-0.5f, 0f), "Enemy");
            Assert.That(ally.GetComponent<EnemyStatusEffects>().ConvertToAlly(1, 30f), Is.True);

            attack.Use(EnvironmentAttackKind.BrazierFlame);
            RunSeconds(1.1f);

            Assert.That(ally.CurrentHealth, Is.EqualTo(Hp), "정신 지배로 아군이 된 잡몹은 맞지 않는다");
            Assert.That(enemy.CurrentHealth, Is.EqualTo(Hp - 10f).Within(0.01f));
        }

        [Test]
        public void OnlyAllyOnScreen_UseReturnsFalse_NothingCreated()
        {
            var ally = SpawnTarget(Vector2.zero, "Ally");
            Assert.That(ally.GetComponent<EnemyStatusEffects>().ConvertToAlly(1, 30f), Is.True);

            Assert.That(attack.Use(EnvironmentAttackKind.BrazierFlame), Is.False);
            Assert.That(attack.ActiveCastCount, Is.EqualTo(0));
            Assert.That(TelegraphCount(), Is.EqualTo(0));
        }

        [Test]
        public void OffScreenEnemy_IsNotATarget_UseReturnsFalse()
        {
            SpawnTarget(new Vector2(30f, 0f), "OffScreen");
            Assert.That(attack.Use(EnvironmentAttackKind.WatcherBeam), Is.False);
        }

        [Test]
        public void Player_TakesNoDamage()
        {
            attack.SpecOf(EnvironmentAttackKind.BrazierFlame).Configure(1, 1f, 20f, 0.5f, 1.5f, 0f, 1.5f, 24f, 25f);
            var playerObject = new GameObject("Player");
            created.Add(playerObject);
            playerObject.transform.position = new Vector2(0.2f, 0f);
            playerObject.AddComponent<CircleCollider2D>().radius = 0.4f;
            var player = playerObject.AddComponent<FakePlayerHealth>();
            SpawnTarget(Vector2.zero);

            foreach (var kind in new[] { EnvironmentAttackKind.BrazierFlame, EnvironmentAttackKind.WatcherBeam, EnvironmentAttackKind.SoulRift })
            {
                Assert.That(attack.Use(kind), Is.True, kind.ToString());
            }

            RunSeconds(1.5f);

            Assert.That(player.DamageCalls, Is.EqualTo(0), "플레이어는 어떤 환경 공격에도 피해가 없다");
        }

        [Test]
        public void UseWorks_RegardlessOfPlayerState_NoPlayerObjectNeeded()
        {
            SpawnTarget(Vector2.zero);
            Assert.That(attack.Use(EnvironmentAttackKind.BrazierFlame), Is.True, "플레이어(육체/영혼) 없이도 사용 가능");
        }

        [Test]
        public void TryUseHeld_ConsumesOnSuccess_NotOnFailure()
        {
            var holdings = attack.Holdings;
            holdings.TryAdd(EnvironmentAttackKind.BrazierFlame);

            Assert.That(attack.TryUseHeld(holdings, EnvironmentAttackKind.BrazierFlame), Is.False, "화면 안 적이 없으면 소비하지 않는다");
            Assert.That(holdings.Count(EnvironmentAttackKind.BrazierFlame), Is.EqualTo(1));

            SpawnTarget(Vector2.zero);
            Assert.That(attack.TryUseHeld(holdings, EnvironmentAttackKind.BrazierFlame), Is.True);
            Assert.That(holdings.Count(EnvironmentAttackKind.BrazierFlame), Is.EqualTo(0), "1회 사용 후 슬롯이 비워진다");
            Assert.That(attack.TryUseHeld(holdings, EnvironmentAttackKind.BrazierFlame), Is.False, "수량 0이면 사용 불가");
        }

        [UnityTest]
        public IEnumerator Pause_TimeScaleZero_FreezesTelegraphAndBlast_ResumeContinues()
        {
            attack.SpecOf(EnvironmentAttackKind.BrazierFlame).Configure(1, 0.5f, 20f, 0.5f, 1.5f, 0f, 1.5f, 24f, 25f);
            var enemy = SpawnTarget(Vector2.zero);
            attack.Use(EnvironmentAttackKind.BrazierFlame);

            Time.timeScale = 0f;
            for (var i = 0; i < 40; i++) yield return null;
            Assert.That(enemy.CurrentHealth, Is.EqualTo(Hp), "정지 중에는 폭발하지 않는다");
            Assert.That(attack.ActiveCastCount, Is.EqualTo(1));
            Assert.That(TelegraphCount(), Is.EqualTo(1), "예고는 그대로 남는다");

            Time.timeScale = 1f;
            var deadline = Time.realtimeSinceStartup + 10f;
            while (attack.ActiveCastCount > 0 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(enemy.CurrentHealth, Is.EqualTo(Hp - 10f).Within(0.01f), "정지를 풀면 이어서 폭발한다");
        }

        [Test]
        public void CancelAll_RemovesTelegraphs_WithoutDamage()
        {
            var enemy = SpawnTarget(Vector2.zero);
            attack.Use(EnvironmentAttackKind.BrazierFlame);
            attack.Use(EnvironmentAttackKind.WatcherBeam);
            RunSeconds(0.3f);

            attack.CancelAll();
            RunSeconds(2f);

            Assert.That(attack.ActiveCastCount, Is.EqualTo(0));
            Assert.That(attack.PendingShapeCount, Is.EqualTo(0));
            Assert.That(enemy.CurrentHealth, Is.EqualTo(Hp));
            Assert.That(TelegraphCount(), Is.EqualTo(0));
        }

        [Test]
        public void Disable_CancelsPendingCasts()
        {
            SpawnTarget(Vector2.zero);
            attack.Use(EnvironmentAttackKind.BrazierFlame);

            attack.enabled = false;

            Assert.That(attack.ActiveCastCount, Is.EqualTo(0));
            Assert.That(attack.Use(EnvironmentAttackKind.BrazierFlame), Is.False, "꺼진 동안은 사용 불가");
        }

        [Test]
        public void Use_WithoutOrthographicCamera_ReturnsFalse()
        {
            SpawnTarget(Vector2.zero);
            Camera.main.orthographic = false;
            Assert.That(attack.Use(EnvironmentAttackKind.BrazierFlame), Is.False);
        }

        [Test]
        public void RealPrefabs_FiveEnemiesAndThreeBosses_AllTakeDamage_FromEachKind()
        {
            attack.SpecOf(EnvironmentAttackKind.BrazierFlame).Configure(1, 1f, 20f, 0.5f, 1.5f, 0f, 1.5f, 24f, 25f);
            var origin = new GameObject("Origin");
            created.Add(origin);
            origin.transform.position = new Vector3(0f, -4f, 0f);
            attack.SetOrigin(origin.transform);
            var paths = new[]
            {
                EnemyRoot + "Enemy_Warrior", EnemyRoot + "Enemy_Mage", EnemyRoot + "Enemy_Assassin", EnemyRoot + "Enemy_Golem",
                EnemyRoot + "Mob_ShadowA", BossRoot + "Boss_Mid1", BossRoot + "Boss_Mid2", BossRoot + "Boss_Final",
            };

            foreach (var path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
                Assert.That(prefab, Is.Not.Null, path);

                foreach (var kind in new[] { EnvironmentAttackKind.BrazierFlame, EnvironmentAttackKind.WatcherBeam, EnvironmentAttackKind.SoulRift })
                {
                    // 약한 잡몹이 앞선 종류에서 죽지 않게 종류마다 새로 만든다.
                    var instance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                    created.Add(instance);
                    var health = instance.GetComponent<EnemyHealth>();
                    var before = health.CurrentHealth;

                    Assert.That(attack.Use(kind), Is.True, path + " " + kind);
                    RunSeconds(1.5f);

                    Assert.That(health.CurrentHealth, Is.LessThan(before), path + " " + kind);
                    Object.DestroyImmediate(instance);
                }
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
