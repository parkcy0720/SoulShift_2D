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
    /// 맵 장애물 규칙(#524, #259를 대체)을 실제 소품·Player·적·보스 프리팹으로 확인한다.
    /// 지나가는 소품(바위·울타리·그루터기·돌계단·횃불 아치 등)은 플레이어·일반 적·보스가 통과하고(돌진 포함),
    /// 막는 소품(숲 나무·쓰러진 통나무·이끼 기둥)은 플레이어(육체)·일반 적·보스 모두 못 지나간다.
    /// 실제 ForestMap 프리팹의 맵 가장자리(MapBoundary)도 셋 모두 여전히 막는다.
    /// 측정값은 [MapPass] 접두어로 남긴다. 각 테스트에 시간 상한이 있다.
    /// </summary>
    public sealed class MapObstaclePassablePlayModeTests
    {
        private const string PropFolder = "Assets/_Project/Prefabs/Map/Props/";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] PassableProps = { "mossy_rock", "wooden_fence", "tree_stump", "stone_steps", "ruined_arch_torch" };
        private static readonly string[] BlockingProps = { "forest_tree", "fallen_log", "mossy_pillar" };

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

        private GameObject SpawnProp(string id, Vector2 position)
        {
            var prop = Spawn(PropFolder + id + ".prefab", position);
            var blocks = BlockingProps.Contains(id);
            Assert.That(prop.GetComponentsInChildren<Collider2D>(true).Length > 0, Is.EqualTo(blocks),
                id + (blocks ? "는 막는 충돌이 있다" : "는 충돌이 없다(지나감)"));
            return prop;
        }

        // 막는 소품은 발밑에만 충돌이 있으므로 충돌 상자 높이에 맞춰 민다.
        private static Vector2 FootLine(GameObject prop) =>
            prop.GetComponents<BoxCollider2D>().Select(b => (Vector2)prop.transform.position + b.offset).DefaultIfEmpty(prop.transform.position).First();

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
        public IEnumerator Player_WalksThroughEveryPassableProp([ValueSource(nameof(PassableProps))] string id)
        {
            var origin = new Vector2(500f, 500f);
            var player = SpawnPlayer(origin);
            SpawnProp(id, origin + new Vector2(3f, 0f));
            var body = player.GetComponent<Rigidbody2D>();
            yield return null;
            yield return Push(body, new Vector2(4f, 0f), 2f);
            Debug.Log($"[MapPass] 플레이어 {id}: x={player.transform.position.x - origin.x:F2} (소품 3.0 통과 시 > 5)");
            Assert.That(player.transform.position.x - origin.x, Is.GreaterThan(5f), id + "에 걸리지 않고 통과해야 한다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Player_IsBlockedByEveryBlockingProp([ValueSource(nameof(BlockingProps))] string id)
        {
            var origin = new Vector2(500f, 500f);
            var prop = SpawnProp(id, origin + new Vector2(3f, 0f));
            var foot = FootLine(prop);
            var player = SpawnPlayer(new Vector2(origin.x, foot.y));
            var body = player.GetComponent<Rigidbody2D>();
            yield return null;
            yield return Push(body, new Vector2(4f, 0f), 2f);
            Debug.Log($"[MapPass] 플레이어 {id}: x={player.transform.position.x - origin.x:F2} (소품 3.0에서 막히면 < 3)");
            Assert.That(player.transform.position.x - origin.x, Is.LessThan(3f), id + "에 막혀 지나가지 못한다");
            Assert.That(player.transform.position.x - origin.x, Is.GreaterThan(0.5f), "막히기 전까지는 실제로 움직였다(대조: 테스트가 밀고 있다)");
        }

        public static readonly string[] Blockers = { "Enemy_Warrior", "Boss_Mid1", "Boss_Final" };

        [UnityTest, Timeout(40000)]
        public IEnumerator Enemy_AndBosses_AreBlockedByBlockingProps([ValueSource(nameof(Blockers))] string actor)
        {
            // 적·보스는 길찾기가 없으므로 막는 소품을 정면으로 민다(이동 방식과 무관하게 몸체가 막히는지 본다).
            var origin = new Vector2(500f, 500f);
            var pillar = SpawnProp("mossy_pillar", origin + new Vector2(5f, 0f));
            var foot = FootLine(pillar);
            var start = new Vector2(origin.x, foot.y);
            GameObject body;
            if (actor == "Enemy_Warrior")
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
            yield return Push(rb, new Vector2(5f, 0f), 3f);
            var x = body.transform.position.x - origin.x;
            Debug.Log($"[MapPass] {actor} 이끼 기둥(5.0) 쪽으로 민 뒤 x={x:F2}");
            Assert.That(x, Is.LessThan(5f), actor + "는 이끼 기둥을 지나가지 못한다");
            Assert.That(x, Is.GreaterThan(0.5f), actor + "는 기둥까지는 실제로 움직였다(대조)");
        }

        // ── 일반 적·보스 추적 ───────────────────────────────────────────

        public static readonly string[] Chasers = { "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab" };

        [UnityTest, Timeout(40000)]
        public IEnumerator Enemy_AndBoss_ChasePlayerThroughPassableProps([ValueSource(nameof(Chasers))] string prefabPath)
        {
            var origin = new Vector2(500f, 500f);
            var player = SpawnPlayer(origin + new Vector2(9f, 0f));
            player.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic; // 추적 대상이 밀리지 않게
            SpawnProp("mossy_rock", origin + new Vector2(2.5f, 0f));
            SpawnProp("tree_stump", origin + new Vector2(4.5f, 0f));
            SpawnProp("wooden_fence", origin + new Vector2(6.5f, 0f));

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
        public IEnumerator FinalBossCharge_IsNotBlockedByPassableProps()
        {
            var origin = new Vector2(500f, 500f);
            SpawnProp("mossy_rock", origin + new Vector2(2.5f, 0f));
            SpawnProp("stone_steps", origin + new Vector2(4.5f, 0f));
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

        [UnityTest, Timeout(40000)]
        public IEnumerator FinalBossCharge_EndsNormallyAndStopsBeforeBlockingProps([ValueSource(nameof(BlockingProps))] string id)
        {
            // #529: 막는 소품에 돌진이 박혀도 시간 제한으로 끝나고, 보스는 소품을 통과하지 못하며, 다음 패턴이 이어진다.
            var origin = new Vector2(500f, 500f);
            var prop = SpawnProp(id, origin + new Vector2(5f, 0f));
            var foot = FootLine(prop);
            var start = new Vector2(origin.x, foot.y);
            var boss = SpawnBoss("Boss_Final", start, Dummy(start + new Vector2(60f, 0f)), brainOn: true);
            var started = 0;
            var finished = 0;
            var firstFinishTime = -1f;
            var activeTime = -1f;
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.Charge });
            Set(boss.Controller, "cooldownSeconds", 0.2f);
            Set(boss.Controller, "chargeTelegraphSeconds", 0.2f);
            Set(boss.Controller, "chargeSeconds", 1.5f); // 막히지 않으면 약 9 이동(소품 5.0을 넘는다)
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            var type = boss.Controller.GetType();
            type.GetEvent("PatternActivated").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(k => { started++; if (activeTime < 0f) activeTime = Time.realtimeSinceStartup; }));
            type.GetEvent("PatternFinished").AddEventHandler(boss.Controller, (Action<BossPatternKind>)(k => { finished++; if (firstFinishTime < 0f) firstFinishTime = Time.realtimeSinceStartup; }));

            var maxX = start.x;
            var end = Time.realtimeSinceStartup + 12f;
            while (finished < 2 && Time.realtimeSinceStartup < end)
            {
                maxX = Mathf.Max(maxX, boss.Object.transform.position.x);
                yield return null;
            }

            var rb = boss.Object.GetComponent<Rigidbody2D>();
            var speedAtEnd = rb.linearVelocity.magnitude;
            ((Behaviour)boss.Controller).enabled = false;
            Debug.Log($"[MapPass] 최종 보스 돌진 → {id}(5.0): 최대 x={maxX - origin.x:F2}, 활성 시작→첫 종료 {firstFinishTime - activeTime:F2}초(상한 1.5), 시작 {started}회·종료 {finished}회");
            Assert.That(finished, Is.GreaterThanOrEqualTo(1), id + "에 막혀도 돌진이 제한 시간 안에 끝난다");
            Assert.That(firstFinishTime - activeTime, Is.LessThan(1.1f), "#582: 막히면 1.5초 제한을 기다리지 않고 조기 종료한다");
            Assert.That(Read<int>(FindSteering(boss.Object), "ChargesEndedByBlock"), Is.GreaterThanOrEqualTo(1), "막힘 감지로 끝낸 돌진이 있다");
            Assert.That(maxX - origin.x, Is.LessThan(5f), "보스는 " + id + "를 통과하지 못한다(소품 앞에서 멈춘다)");
            Assert.That(maxX - origin.x, Is.GreaterThan(0.1f), "대조: 돌진이 실제로 시작되어 움직였다");
            Assert.That(finished, Is.GreaterThanOrEqualTo(2), "소품에 낀 채로도 다음 돌진 패턴이 다시 시작되어 끝난다");
            Assert.That(speedAtEnd, Is.GreaterThanOrEqualTo(0f));
        }

        // ── 막는 소품 정면의 추적: 일반 적은 불변, 보스는 막힘 조향으로 돌아간다(#582) ─────
        // #529의 관찰 시험(Observe_ChasersBehindBlockingProp_RecoverWhenPlayerMoves)을 규칙 시험으로 승격했다.
        // 근거(#529 관찰): Boss_Mid1은 기둥(4.0) 정면에서 x=2.09에 멈춰 5초 동안 이동량 0, Enemy_Warrior는 충돌 상자가 작아 미끄러져 돌아갔다.

        private const float StopLimitSeconds = 1f; // 시험값: 정면 대치에서 이보다 오래 정지하면 실패

        private GameObject SpawnChaser(string prefabPath, Vector2 start, Transform target)
        {
            var enemy = Spawn(prefabPath, start);
            var isBoss = prefabPath.Contains("Boss_");
            var definition = isBoss
                ? AssetDatabase.LoadAssetAtPath<BossDefinition>("Assets/_Project/Data/Bosses/" + System.IO.Path.GetFileNameWithoutExtension(prefabPath) + ".asset").Enemy
                : enemy.GetComponent<EnemyLifecycle2D>().Definition;
            Assert.That(enemy.GetComponent<EnemyLifecycle2D>().Configure(definition, target), Is.True);
            foreach (var behaviour in enemy.GetComponents<MonoBehaviour>())
            {
                var n = behaviour.GetType().Name;
                // 패턴·공격이 끼어들지 않게 한다(추적 이동만 본다).
                if (n == "BossAttackSequence" || n == "EnemyMeleeDamageAdapter" || n == "BossMeleeDamageAdapter" || n == "BossPatternController") behaviour.enabled = false;
            }

            return enemy;
        }

        private static Component FindSteering(GameObject go) =>
            go.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossObstacleSteering");

        private static T Read<T>(Component component, string property) => (T)component.GetType().GetProperty(property, Any).GetValue(component);

        /// <summary>seconds초 동안 추적시키며 가장 오래 이어진 정지 시간, 마지막 위치를 잰다(정지 = 한 물리 프레임 이동 0.003 미만).</summary>
        private IEnumerator MeasureStop(GameObject enemy, float seconds, Action<float> longestStop)
        {
            var end = Time.time + seconds;
            var last = (Vector2)enemy.transform.position;
            var stopped = 0f;
            var longest = 0f;
            while (Time.time < end)
            {
                yield return new WaitForFixedUpdate();
                var now = (Vector2)enemy.transform.position;
                if ((now - last).magnitude < 0.003f) stopped += Time.fixedDeltaTime; else stopped = 0f;
                longest = Mathf.Max(longest, stopped);
                last = now;
            }

            longestStop(longest);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Boss_Mid1_DoesNotStayStoppedInFrontOfBlockingProp_AndGetsAround([ValueSource(nameof(BlockingProps))] string id)
        {
            var origin = new Vector2(500f, 500f);
            var prop = SpawnProp(id, origin + new Vector2(4f, 0f));
            var foot = FootLine(prop);
            var start = new Vector2(origin.x, foot.y);
            var target = Dummy(start + new Vector2(9f, 0f));
            var boss = SpawnChaser("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", start, target);
            var steering = FindSteering(boss);
            Assert.That(steering, Is.Not.Null, "보스에는 막힘 조향이 붙는다");

            var longest = 0f;
            yield return MeasureStop(boss, 6f, v => longest = v);
            var pos = boss.transform.position;
            Debug.Log($"[MapPass] 조향 Boss_Mid1 → {id}(4.0): 최장 정지 {longest:F2}초(상한 {StopLimitSeconds}), 6초 뒤 ({pos.x - origin.x:F2},{pos.y - foot.y:F2}), 조향 중={Read<bool>(steering, "IsSliding")}");
            Assert.That(longest, Is.LessThan(StopLimitSeconds), id + " 정면에서 보스가 " + StopLimitSeconds + "초보다 오래 멈추지 않는다");
            Assert.That(pos.x - origin.x, Is.GreaterThan(4.5f), id + "를 돌아 지나가 목표 쪽으로 접근한다");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Boss_Mid1_StillFollowsWhenPlayerMovesAside_AfterSteering()
        {
            // 막힘 해소 후 목표에 접근한다: 돌아간 뒤 목표가 위로 옮겨 가도 계속 따라간다.
            var origin = new Vector2(500f, 500f);
            var pillar = SpawnProp("mossy_pillar", origin + new Vector2(4f, 0f));
            var foot = FootLine(pillar);
            var start = new Vector2(origin.x, foot.y);
            var target = Dummy(start + new Vector2(9f, 0f));
            var boss = SpawnChaser("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", start, target);
            yield return new WaitForSeconds(5f);
            target.position = start + new Vector2(9f, 6f);
            var before = Vector2.Distance(boss.transform.position, target.position);
            yield return new WaitForSeconds(4f);
            var after = Vector2.Distance(boss.transform.position, target.position);
            Debug.Log($"[MapPass] 조향 Boss_Mid1: 목표가 위로 6 이동한 뒤 거리 {before:F2} → {after:F2}");
            Assert.That(after, Is.LessThan(before - 1f), "막힘 해소 후에도 목표에 접근한다");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Enemy_Warrior_IsUnchanged_NoSteeringAndStillGoesAroundPillar()
        {
            var origin = new Vector2(500f, 500f);
            var pillar = SpawnProp("mossy_pillar", origin + new Vector2(4f, 0f));
            var foot = FootLine(pillar);
            var start = new Vector2(origin.x, foot.y);
            var target = Dummy(start + new Vector2(9f, 0f));
            var warrior = SpawnChaser("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab", start, target);
            Assert.That(FindSteering(warrior), Is.Null, "일반 적에는 막힘 조향이 붙지 않는다");
            yield return new WaitForSeconds(6f);
            Debug.Log($"[MapPass] 조향 불변 Enemy_Warrior: 6초 뒤 x={warrior.transform.position.x - origin.x:F2}");
            Assert.That(warrior.transform.position.x - origin.x, Is.GreaterThan(5f), "기존처럼 기둥을 미끄러져 돌아 지나간다(#529 관찰)");
        }

        [UnityTest, Timeout(40000)]
        public IEnumerator Boss_Mid1_WithoutProps_NeverSteers()
        {
            var origin = new Vector2(500f, 500f);
            var target = Dummy(origin + new Vector2(8f, 0f));
            var boss = SpawnChaser("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", origin, target);
            var steering = FindSteering(boss);
            var everSlid = false;
            var end = Time.time + 4f;
            while (Time.time < end)
            {
                yield return new WaitForFixedUpdate();
                everSlid |= Read<bool>(steering, "IsSliding");
            }

            Assert.That(everSlid, Is.False, "소품이 없으면 조향이 개입하지 않는다");
            Assert.That(boss.transform.position.x - origin.x, Is.GreaterThan(3f), "기존대로 목표로 직진한다");
            Assert.That(Mathf.Abs(boss.transform.position.y - origin.y), Is.LessThan(0.05f), "옆으로 벗어나지 않는다");
        }

        [UnityTest, Timeout(40000)]
        public IEnumerator Boss_Mid1_ActionLocked_DoesNotAccumulateBlockedTime()
        {
            var origin = new Vector2(500f, 500f);
            var pillar = SpawnProp("mossy_pillar", origin + new Vector2(4f, 0f));
            var foot = FootLine(pillar);
            var start = new Vector2(origin.x, foot.y);
            var boss = SpawnChaser("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", new Vector2(start.x + 1f, start.y), Dummy(start + new Vector2(9f, 0f)));
            var brain = boss.GetComponent<EnemyBrain2D>();
            brain.ActionLocked = true;
            yield return new WaitForSeconds(2f);
            Assert.That(Read<float>(FindSteering(boss), "BlockedTime"), Is.EqualTo(0f), "행동 잠금(연출) 중에는 막힘 시간을 쌓지 않는다");
            Assert.That(Read<bool>(FindSteering(boss), "IsSliding"), Is.False);
            brain.ActionLocked = false;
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
