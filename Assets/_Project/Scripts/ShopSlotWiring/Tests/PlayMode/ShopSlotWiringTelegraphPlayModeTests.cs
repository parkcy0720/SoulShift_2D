#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SoulShift.Enemies;
using SoulShift.EnvironmentAttacks;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.ShopSlotWiring.Tests
{
    /// <summary>
    /// #696: ShopSlotWiring이 런타임에 만든 플레이어 환경 공격 실행기는 예고에 자리 표시 도형 대신 아트 프리팹(Telegraph_Area, Telegraph_Charge)을 쓴다.
    /// 씬에 이미 있던(직접 만든) 실행기는 건드리지 않는다.
    /// </summary>
    public sealed class ShopSlotWiringTelegraphPlayModeTests
    {
        private const string PrefabRoot = "Assets/_Project/Art/CombatFeedback/v1/Prefabs/";
        private readonly List<Object> created = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            DestroyLeftovers();
            var cameraObject = new GameObject("TelegraphTestCamera") { tag = "MainCamera" };
            created.Add(cameraObject);
            var view = cameraObject.AddComponent<Camera>();
            view.orthographic = true;
            view.orthographicSize = 5f;
            view.aspect = 2f;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var attack in Object.FindObjectsByType<PlayerEnvironmentAttack>(FindObjectsSortMode.None)) attack.CancelAll();
            foreach (var instance in created) if (instance != null) Object.DestroyImmediate(instance);
            created.Clear();
            DestroyLeftovers();
        }

        private static void DestroyLeftovers()
        {
            foreach (var wiring in Object.FindObjectsByType<ShopSlotWiring>(FindObjectsSortMode.None)) Object.DestroyImmediate(wiring.gameObject);
            foreach (var attack in Object.FindObjectsByType<PlayerEnvironmentAttack>(FindObjectsSortMode.None)) Object.DestroyImmediate(attack);
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t != null && t.name == PlayerEnvironmentAttack.TelegraphName) Object.DestroyImmediate(t.gameObject);
        }

        private EnemyHealth SpawnTarget(Vector2 position)
        {
            var definition = ScriptableObject.CreateInstance<EnemyDefinition>();
            created.Add(definition);
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("id").stringValue = "enemy.telegraph696.test";
            serialized.FindProperty("displayName").stringValue = "Telegraph 696 Test";
            serialized.FindProperty("maxHealth").floatValue = 10000f;
            serialized.FindProperty("moveSpeed").floatValue = 2f;
            serialized.FindProperty("detectionRange").floatValue = 6f;
            serialized.FindProperty("attackRange").floatValue = 1f;
            serialized.FindProperty("attackDamage").floatValue = 10f;
            serialized.FindProperty("attackInterval").floatValue = 1f;
            serialized.FindProperty("corpseLifetime").floatValue = 10f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var go = new GameObject("Telegraph696Target");
            created.Add(go);
            go.transform.position = position;
            go.AddComponent<CircleCollider2D>().radius = 0.25f;
            var health = go.AddComponent<EnemyHealth>();
            go.AddComponent<EnemyStatusEffects>();
            Assert.That(health.Initialize(definition), Is.True);
            return health;
        }

        private static List<Transform> Telegraphs() =>
            Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t != null && t.gameObject.activeInHierarchy && t.name == PlayerEnvironmentAttack.TelegraphName).ToList();

        // 프리팹 예고는 "Visual" 자식을 가진다. 자리 표시 도형은 자식이 없고 루트에 SpriteRenderer가 있다.
        private static bool IsPrefabTelegraph(Transform telegraph) => telegraph.Find("Visual") != null;

        [Test]
        public void TelegraphPrefabList_PointsAtTheExistingPrefabs_WithoutCopies()
        {
            var list = Resources.Load<EnvironmentAttackTelegraphPrefabs>(EnvironmentAttackTelegraphPrefabs.ResourcePath);
            Assert.That(list, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(list.AreaPrefab), Is.EqualTo(PrefabRoot + "Telegraph_Area.prefab"));
            Assert.That(AssetDatabase.GetAssetPath(list.LinePrefab), Is.EqualTo(PrefabRoot + "Telegraph_Charge.prefab"));
        }

        [Test]
        public void ExecutorCreatedByTheWiring_UsesPrefabTelegraphs_ForCircleAndLine()
        {
            SpawnTarget(new Vector2(3f, 1f));
            var wiring = new GameObject("Wiring696").AddComponent<ShopSlotWiring>();
            created.Add(wiring.gameObject);
            Assert.That(Object.FindFirstObjectByType<PlayerEnvironmentAttack>(), Is.Null, "시작 전에는 실행기가 없다");

            Assert.That(wiring.UseEnvironment(EnvironmentAttackKind.BrazierFlame), Is.True);
            var attack = wiring.GetComponent<PlayerEnvironmentAttack>();
            Assert.That(attack, Is.Not.Null, "실행기는 연결 오브젝트에 만들어진다");
            var circles = Telegraphs();
            Assert.That(circles, Is.Not.Empty);
            Assert.That(circles.All(IsPrefabTelegraph), Is.True, "화로 예고는 Telegraph_Area 프리팹");
            attack.CancelAll();

            Assert.That(wiring.UseEnvironment(EnvironmentAttackKind.WatcherBeam), Is.True);
            var lines = Telegraphs();
            Assert.That(lines, Is.Not.Empty);
            Assert.That(lines.All(IsPrefabTelegraph), Is.True, "광선 예고는 Telegraph_Charge 프리팹");
            attack.CancelAll();

            Assert.That(wiring.UseEnvironment(EnvironmentAttackKind.SoulRift), Is.True);
            Assert.That(Telegraphs().All(IsPrefabTelegraph), Is.True, "균열 예고도 Telegraph_Charge 프리팹");
        }

        [Test]
        public void ExecutorAlreadyInTheScene_IsLeftAlone_AndKeepsPlaceholders()
        {
            SpawnTarget(new Vector2(3f, 1f));
            var attackObject = new GameObject("OwnAttack696");
            created.Add(attackObject);
            var attack = attackObject.AddComponent<PlayerEnvironmentAttack>();
            attack.SetRandomSource(() => 0.5f);
            var wiring = new GameObject("Wiring696").AddComponent<ShopSlotWiring>();
            created.Add(wiring.gameObject);

            Assert.That(wiring.UseEnvironment(EnvironmentAttackKind.BrazierFlame), Is.True);
            Assert.That(wiring.GetComponent<PlayerEnvironmentAttack>(), Is.Null, "있던 실행기를 쓰고 새로 만들지 않는다");
            var telegraphs = Telegraphs();
            Assert.That(telegraphs, Is.Not.Empty);
            Assert.That(telegraphs.Any(IsPrefabTelegraph), Is.False, "직접 만든 실행기는 기존처럼 자리 표시 도형");
        }
    }
}
#endif
