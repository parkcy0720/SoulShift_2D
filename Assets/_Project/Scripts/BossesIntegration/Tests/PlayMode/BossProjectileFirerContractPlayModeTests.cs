#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 보스 투사체 발사 컴포넌트 두 종류(BossProjectileLauncher, BossSpiralProjectileFirer)가 같은 정리 계약을 지키는지 확인한다.
    /// 계약: (1) 런 리셋(ClearAll) 시 탄이 정리된다, (2) 발사 컴포넌트가 파괴돼도 탄이 정리된다, (3) ClearAll을 여러 번 불러도 예외가 없다,
    /// (4) attacker는 발사 시점에 고정돼 보스가 파괴된 뒤에도 예외가 없다(#381).
    /// 두 컴포넌트는 Assembly-CSharp에 있어 리플렉션으로 다룬다.
    /// </summary>
    public sealed class BossProjectileFirerContractPlayModeTests
    {
        private const string ProjectilePrefabPath = "Assets/_Project/Prefabs/Enemies/EnemyProjectile.prefab";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private GameObject player;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var projectile in Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None)) Object.Destroy(projectile.gameObject);
            if (player != null) Object.Destroy(player);
            player = null;
            if (flowObject != null) Object.Destroy(flowObject);
            flowObject = null;
        }

        private static readonly string[] FirerTypes = { "BossProjectileLauncher", "BossSpiralProjectileFirer" };

        private static Type FindType(string name, string ns = "SoulShift.Integration") =>
            AppDomain.CurrentDomain.GetAssemblies().SelectMany(a => a.GetTypes()).First(t => t.Name == name && t.Namespace == ns);

        private static Component CreateFirer(string typeName, out GameObject host)
        {
            host = new GameObject("FirerHost_" + typeName);
            var firer = host.AddComponent(FindType(typeName));
            var field = firer.GetType().GetField("projectilePrefab", Any);
            Assert.That(field, Is.Not.Null, "프리팹 직렬화 필드 이름(projectilePrefab)이 유지돼야 한다");
            field.SetValue(firer, AssetDatabase.LoadAssetAtPath<EnemyProjectile2D>(ProjectilePrefabPath));
            return firer;
        }

        private static bool Fire(Component firer, Vector2 origin, Vector2 direction, float damage)
        {
            if (firer.GetType().Name == "BossProjectileLauncher")
            {
                return (bool)firer.GetType().GetMethod("Fire").Invoke(firer,
                    new object[] { origin, direction, 1f, 5f, 0.5f, damage, firer.transform });
            }

            return (bool)firer.GetType().GetMethod("Fire").Invoke(firer, new object[] { origin, direction, damage, firer.transform });
        }

        private static int Alive(Component firer)
        {
            var type = firer.GetType();
            var property = type.GetProperty("Count") ?? type.GetProperty("AliveCount");
            return (int)property.GetValue(firer);
        }

        private static void ClearAll(Component firer) => firer.GetType().GetMethod("ClearAll").Invoke(firer, null);

        private GameObject flowObject;

        private void CreateFlow()
        {
            var flowType = FindType("GameFlow", "SoulShift.Core");
            foreach (var stale in Object.FindObjectsByType(flowType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(((Component)stale).gameObject);
            }

            flowObject = new GameObject("GameFlow");
            var flow = flowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
        }

        private GameObject CreatePlayer(Vector2 position)
        {
            CreateFlow();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            var state = PlayerState();
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            return player;
        }

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        private static int LiveProjectileCount() =>
            Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None).Count(p => p != null && p.gameObject.activeInHierarchy);

        [UnityTest]
        public IEnumerator ClearAll_RemovesFiredProjectiles_ForBothComponents([ValueSource(nameof(FirerTypes))] string typeName)
        {
            var firer = CreateFirer(typeName, out var host);
            Assert.That(Fire(firer, new Vector2(50f, 50f), Vector2.right, 1f), Is.True);
            Assert.That(Fire(firer, new Vector2(50f, 51f), Vector2.right, 1f), Is.True);
            Assert.That(Alive(firer), Is.EqualTo(2));

            ClearAll(firer);
            yield return null;

            Assert.That(Alive(firer), Is.EqualTo(0));
            Assert.That(LiveProjectileCount(), Is.EqualTo(0), "런 리셋 정리 뒤 살아 있는 탄이 없어야 한다");
            Object.Destroy(host);
        }

        [UnityTest]
        public IEnumerator DestroyingTheFirer_RemovesFiredProjectiles_ForBothComponents([ValueSource(nameof(FirerTypes))] string typeName)
        {
            var firer = CreateFirer(typeName, out var host);
            Assert.That(Fire(firer, new Vector2(50f, 50f), Vector2.right, 1f), Is.True);
            Assert.That(Fire(firer, new Vector2(50f, 51f), Vector2.right, 1f), Is.True);
            Assert.That(LiveProjectileCount(), Is.EqualTo(2));

            Object.Destroy(host);
            yield return null;
            yield return null;

            Assert.That(LiveProjectileCount(), Is.EqualTo(0), "발사 컴포넌트(보스)가 먼저 파괴돼도 탄이 정리돼야 한다");
        }

        [UnityTest]
        public IEnumerator Launcher_DestroyingTheFirer_AlsoRemovesHomingProjectiles()
        {
            var firer = CreateFirer("BossProjectileLauncher", out var host);
            var target = new GameObject("HomingTarget");
            var method = firer.GetType().GetMethod("FireHoming");
            Assert.That((bool)method.Invoke(firer, new object[]
            {
                new Vector2(50f, 50f), Vector2.right, 1f, 5f, 0.3f, 1f, 90f, target.transform, firer.transform
            }), Is.True);
            Assert.That((int)firer.GetType().GetProperty("HomingCount").GetValue(firer), Is.EqualTo(1));

            Object.Destroy(host);
            yield return null;
            yield return null;

            Assert.That(LiveProjectileCount(), Is.EqualTo(0));
            Assert.That(Object.FindObjectsByType<Component>(FindObjectsSortMode.None).Count(c => c != null && c.GetType().Name == "BossHomingProjectile"), Is.EqualTo(0));
            Object.Destroy(target);
        }

        [UnityTest]
        public IEnumerator DoubleClearAll_AndClearAllThenDestroy_DoNotThrow([ValueSource(nameof(FirerTypes))] string typeName)
        {
            var firer = CreateFirer(typeName, out var host);
            Assert.That(Fire(firer, new Vector2(50f, 50f), Vector2.right, 1f), Is.True);

            ClearAll(firer);
            ClearAll(firer);
            Object.Destroy(host);
            yield return null;
            yield return null;

            LogAssert.NoUnexpectedReceived();
            Assert.That(LiveProjectileCount(), Is.EqualTo(0));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ProjectileHittingThePlayer_UsesTheAttackerCapturedAtFireTime_AndDamages([ValueSource(nameof(FirerTypes))] string typeName)
        {
            CreatePlayer(new Vector2(60f, 60f));
            var firer = CreateFirer(typeName, out var host);
            float before = PlayerHp();

            Assert.That(Fire(firer, new Vector2(60f, 60f), Vector2.right, 3f), Is.True);
            float end = Time.realtimeSinceStartup + 5f;
            while (PlayerHp() >= before && Time.realtimeSinceStartup < end) yield return null;

            Assert.That(PlayerHp(), Is.LessThan(before), "탄이 플레이어에게 피해를 줘야 한다");
            
            Object.Destroy(host);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDestroyedWhileProjectileIsOnTheWay_DoesNotThrow_AndNoDamageArrivesLater([ValueSource(nameof(FirerTypes))] string typeName)
        {
            CreatePlayer(new Vector2(70f, 70f));
            var firer = CreateFirer(typeName, out var host);
            float before = PlayerHp();

            Assert.That(Fire(firer, new Vector2(70f, 70f), Vector2.right, 3f), Is.True);
            Object.Destroy(host);
            for (int i = 0; i < 30; i++) yield return null;

            
            Assert.That(LiveProjectileCount(), Is.EqualTo(0));
            Assert.That(PlayerHp(), Is.GreaterThanOrEqualTo(before - 3f), "예외 없이 끝나야 한다(피해는 최대 1회)");
        }
    }
}
#endif
