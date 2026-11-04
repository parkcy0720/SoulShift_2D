#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
    /// 맵 장애물(돌·나무 등 Obstacle 소품)을 통과 가능하게 바꾼 변경(#259)을 실제 소품·Player·적·보스 프리팹으로 확인한다.
    /// 플레이어·일반 적·보스가 소품을 통과하고(돌진 포함), 실제 ForestMap 프리팹의 맵 가장자리(MapBoundary)는 셋 모두 여전히 막는지,
    /// 그리고 이 테스트가 "막는 충돌체"를 알아보는지(대조군: 소품에 Obstacle 충돌체를 되돌리면 막힘)를 본다.
    /// 측정값은 [MapPass] 접두어로 남긴다. 각 테스트에 시간 상한이 있다.
    /// </summary>
    public sealed class MapObstaclePassablePlayModeTests
    {
        private const string PropFolder = "Assets/_Project/Prefabs/Map/Props/";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Props = { "forest_tree", "mossy_rock", "mossy_pillar", "fallen_log", "wooden_fence" };

        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
        }

        // ── 도우미 ──────────────────────────────────────────────────────

        private GameObject Spawn(string path, Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, path);
            var go = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(go);
            return go;
        }

        private GameObject SpawnProp(string id, Vector2 position, bool withControlCollider)
        {
            var prop = Spawn(PropFolder + id + ".prefab", position);
            Assert.That(prop.GetComponentsInChildren<Collider2D>(true), Is.Empty, id + " 소품 프리팹에는 충돌체가 없다");
            if (withControlCollider)
            {
                // 대조군: 예전처럼 Obstacle 레이어에 막는 상자를 두면 이 테스트가 막힘을 감지해야 한다.
                prop.layer = LayerMask.NameToLayer("Obstacle");
                prop.AddComponent<BoxCollider2D>().size = new Vector2(1.2f, 1.2f);
            }

            return prop;
        }

        private GameObject SpawnPlayer(Vector2 position)
        {
            var player = Spawn("Assets/_Project/Prefabs/Player/Player.prefab", position);
            foreach (var behaviour in player.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name == "PlayerMovement") behaviour.enabled = false; // 속도는 테스트가 직접 준다.
            }

            // 영혼 상태의 플레이어는 원래 Obstacle을 통과한다(PlayerCollisionByForm). 막히던 쪽은 육체 상태이므로 육체로 들어가 확인한다.
            var state = player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            return player;
        }

        private Boss SpawnBoss(string name, Vector2 position, Transform target, bool brainOn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/" + name + ".prefab");
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + name + ".asset");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(instance);
            Assert.That(instance.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target), Is.True);
            var sequence = instance.GetComponent<BossAttackSequence>();
            if (sequence != null) sequence.enabled = false;
            var controller = instance.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossPatternController");
            if (!brainOn) instance.GetComponent<EnemyBrain2D>().enabled = false;
            return new Boss { Object = instance, Controller = controller };
        }

        private sealed class Boss
        {
            public GameObject Object;
            public Component Controller;
        }

        private Transform Dummy(Vector2 position)
        {
            var go = new GameObject("DummyTarget") { transform = { position = position } };
            spawned.Add(go);
            return go.transform;
        }

        /// <summary>몸체를 일정 속도로 seconds초 밀어 본다. 매 물리 프레임 속도를 직접 준다.</summary>
        private static IEnumerator Push(Rigidbody2D body, Vector2 velocity, float seconds)
        {
            var end = Time.time + seconds;
            while (Time.time < end)
            {
                body.linearVelocity = velocity;
                yield return new WaitForFixedUpdate();
            }

            body.linearVelocity = Vector2.zero;
        }

        // ── 플레이어 ────────────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator Player_WalksThroughEveryDecorativeProp([ValueSource(nameof(Props))] string id)
        {
            var origin = new Vector2(500f, 500f);
            var player = SpawnPlayer(origin);
            SpawnProp(id, origin + new Vector2(3f, 0f), false);
            var body = player.GetComponent<Rigidbody2D>();
            yield return null;
            yield return Push(body, new Vector2(4f, 0f), 2f);
            Debug.Log($"[MapPass] 플레이어 {id}: x={player.transform.position.x - origin.x:F2} (소품 3.0 통과 시 > 5)");
            Assert.That(player.transform.position.x - origin.x, Is.GreaterThan(5f), id + "에 걸리지 않고 통과해야 한다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Control_PlayerIsBlockedWhenAnObstacleLayerColliderIsRestored()
        {
            var origin = new Vector2(500f, 500f);
            var player = SpawnPlayer(origin);
            SpawnProp("mossy_rock", origin + new Vector2(3f, 0f), true);
            var body = player.GetComponent<Rigidbody2D>();
            yield return null;
            yield return Push(body, new Vector2(4f, 0f), 2f);
            Assert.That(player.transform.position.x - origin.x, Is.LessThan(3f), "충돌체가 있으면 막힌다 → 이 테스트는 막힘을 감지할 수 있다");
        }

        // ── 일반 적·보스 추적 ───────────────────────────────────────────

        public static readonly string[] Chasers = { "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab" };

        [UnityTest, Timeout(40000)]
        public IEnumerator Enemy_AndBoss_ChasePlayerThroughProps([ValueSource(nameof(Chasers))] string prefabPath)
        {
            var origin = new Vector2(500f, 500f);
            var player = SpawnPlayer(origin + new Vector2(9f, 0f));
            player.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic; // 추적 대상이 밀리지 않게
            foreach (var x in new[] { 2.5f, 4.5f, 6.5f }) SpawnProp(x < 5f ? "mossy_rock" : "forest_tree", origin + new Vector2(x, 0f), false);

            var enemy = Spawn(prefabPath, origin);
            var definitionPath = prefabPath.Contains("Boss_Mid1") ? "Assets/_Project/Data/Bosses/Boss_Mid1.asset" : null;
            var enemyDefinition = definitionPath != null
                ? AssetDatabase.LoadAssetAtPath<BossDefinition>(definitionPath).Enemy
                : enemy.GetComponent<EnemyLifecycle2D>().Definition;
            Assert.That(enemy.GetComponent<EnemyLifecycle2D>().Configure(enemyDefinition, player.transform), Is.True);
            foreach (var behaviour in enemy.GetComponents<MonoBehaviour>())
            {
                var n = behaviour.GetType().Name;
                if (n == "BossAttackSequence" || n == "EnemyMeleeDamageAdapter" || n == "BossMeleeDamageAdapter") behaviour.enabled = false;
            }

            var end = Time.realtimeSinceStartup + 20f;
            var attackRange = enemyDefinition.AttackRange;
            while (Vector2.Distance(enemy.transform.position, player.transform.position) > attackRange + 0.3f && Time.realtimeSinceStartup < end)
            {
                yield return null;
            }

            var traveled = enemy.transform.position.x - origin.x;
            Debug.Log($"[MapPass] {System.IO.Path.GetFileNameWithoutExtension(prefabPath)} 추적 이동 {traveled:F2} (소품 2.5·4.5·6.5, 목표 9에서 사거리 {attackRange})");
            Assert.That(traveled, Is.GreaterThan(6.9f - attackRange + 0.0f), "소품 세 개를 지나 플레이어 사거리까지 도착해야 한다");
            Assert.That(Vector2.Distance(enemy.transform.position, player.transform.position), Is.LessThanOrEqualTo(attackRange + 0.35f));
        }

        // ── 보스 돌진 ───────────────────────────────────────────────────

        [UnityTest, Timeout(30000)]
        public IEnumerator FinalBossCharge_IsNotBlockedByProps()
        {
            var origin = new Vector2(500f, 500f);
            SpawnProp("mossy_pillar", origin + new Vector2(2.5f, 0f), false);
            SpawnProp("forest_tree", origin + new Vector2(4.5f, 0f), false);
            var boss = SpawnBoss("Boss_Final", origin, Dummy(origin + new Vector2(60f, 0f)), brainOn: true);
            var finished = 0;
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.Charge });
            Set(boss.Controller, "cooldownSeconds", 0.2f);
            Set(boss.Controller, "chargeTelegraphSeconds", 0.2f);
            Set(boss.Controller, "chargeSeconds", 1f);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(k => finished++));
            var maxX = origin.x;
            var end = Time.realtimeSinceStartup + 6f;
            while (finished == 0 && Time.realtimeSinceStartup < end)
            {
                maxX = Mathf.Max(maxX, boss.Object.transform.position.x);
                yield return null;
            }

            ((Behaviour)boss.Controller).enabled = false;
            Debug.Log($"[MapPass] 최종 보스 돌진 이동 {maxX - origin.x:F2} (속도 12 × 1초 = 최대 6, 소품 2.5·4.5)");
            Assert.That(finished, Is.GreaterThan(0), "돌진이 취소되지 않고 끝난다");
            Assert.That(maxX - origin.x, Is.GreaterThan(5.5f), "소품에 걸리지 않고 돌진 거리를 모두 간다");
        }

        // ── 맵 가장자리는 그대로 막는다 ─────────────────────────────────

        public static readonly string[] Actors = { "Player", "Enemy_Warrior", "Boss_Mid1", "Boss_Final" };

        [UnityTest, Timeout(40000)]
        public IEnumerator MapBoundary_StillBlocksPlayerEnemyAndBosses([ValueSource(nameof(Actors))] string actor)
        {
            // 실제 ForestMap 프리팹의 맵 벽(MapBoundary)을 쓴다. 왼쪽 벽 안쪽에서 벽 쪽으로 계속 민다.
            var map = Spawn("Assets/_Project/Prefabs/Map/ForestMap.prefab", Vector2.zero);
            Physics2D.SyncTransforms();
            var walls = map.GetComponentsInChildren<Collider2D>(true).Where(c => c.gameObject.layer == LayerMask.NameToLayer("MapBoundary")).ToArray();
            Assert.That(walls.Length, Is.EqualTo(4));
            var left = walls.OrderBy(w => w.bounds.center.x).First();
            var inner = left.bounds.max.x;
            var start = new Vector2(inner + 4.5f, left.bounds.center.y); // 큰 보스 충돌체(반폭 약 2)도 벽까지 1유닛 넘게 움직일 만큼 떨어뜨려 시작한다

            GameObject body;
            if (actor == "Player")
            {
                body = SpawnPlayer(start);
            }
            else if (actor == "Enemy_Warrior")
            {
                body = Spawn("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab", start);
                body.GetComponent<EnemyBrain2D>().enabled = false;
            }
            else
            {
                body = SpawnBoss(actor, start, Dummy(start + new Vector2(50f, 0f)), brainOn: false).Object;
                var controller = body.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossPatternController");
                if (controller != null) ((Behaviour)controller).enabled = false;
            }

            var rb = body.GetComponent<Rigidbody2D>();
            yield return null;
            yield return Push(rb, new Vector2(-5f, 0f), 3f);
            var minX = body.transform.position.x;
            Debug.Log($"[MapPass] {actor} 맵 벽 안쪽 면 x={inner:F2}, 밀어 간 뒤 x={minX:F2}");
            Assert.That(minX, Is.GreaterThan(inner - 0.05f), actor + "는 맵 가장자리를 넘어가지 못한다");
            Assert.That(minX, Is.LessThan(start.x - 1f), actor + "는 벽까지는 실제로 움직였다(대조: 테스트가 밀고 있다)");
        }

        private static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
        }
    }
}
#endif
