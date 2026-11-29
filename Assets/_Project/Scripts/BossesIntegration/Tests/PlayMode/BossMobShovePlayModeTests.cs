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
    /// 보스가 일반 몹 무리를 옆으로 밀며 지나가는지 확인한다(#626, 제안, 팀 합의 대기). 실제 Boss_Mid1·Enemy_Warrior 프리팹을 쓴다.
    /// 몹은 제자리에서 길을 막는 상태(ActionLocked)로 둬 무리가 보스를 막아 세우는 최악의 경우를 만든다. BossMobShove는 Assembly-CSharp에 있어 리플렉션으로 읽는다.
    /// 보스 공격 패턴·접촉 공격은 꺼서 이동만 격리한다.
    /// </summary>
    public sealed class BossMobShovePlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab";
        private const string OtherBossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Mid1.asset";
        private const string OtherBossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Mid2.asset";
        private const string MobPrefab = "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab";
        private const string MobDefinitionPath = "Assets/_Project/Data/Enemies/Enemy_Warrior.asset";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> spawned = new List<GameObject>();

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
        }

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        private GameObject SpawnBoss(string prefabPath, string definitionPath, Vector2 position, Transform target, bool walk)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(definitionPath);
            var boss = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(boss);
            Assert.That(boss.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target), Is.True);
            foreach (var behaviour in boss.GetComponents<MonoBehaviour>())
            {
                // 패턴·접촉 공격·등장 연출은 끄고 이동(EnemyBrain2D)과 BossMobShove·BossObstacleSteering만 남긴다.
                if (behaviour.GetType().Name is "BossPatternController" or "BossAttackSequence" or "BossMeleeDamageAdapter" or "EnemyMeleeDamageAdapter" or "BossEntrance")
                    behaviour.enabled = false;
            }

            if (!walk) boss.GetComponent<EnemyBrain2D>().ActionLocked = true;
            return boss;
        }

        private GameObject SpawnMob(Vector2 position, bool locked)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(MobDefinitionPath);
            var mob = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(mob);
            Assert.That(mob.GetComponent<EnemyLifecycle2D>().Configure(definition, null), Is.True);
            mob.GetComponent<EnemyBrain2D>().ActionLocked = locked;
            return mob;
        }

        private Transform Goal(Vector2 position)
        {
            var go = new GameObject("ShoveGoal");
            go.transform.position = position;
            spawned.Add(go);
            return go.transform;
        }

        private static Component Shove(GameObject boss) =>
            boss.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossMobShove");

        private static int ShovesApplied(GameObject boss) => (int)Shove(boss).GetType().GetProperty("ShovesApplied", Any).GetValue(Shove(boss));

        private List<GameObject> SpawnCrowd(int columns, int rows, float spacing, Vector2 center, bool locked)
        {
            var crowd = new List<GameObject>();
            for (int c = 0; c < columns; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    var offset = new Vector2((c - (columns - 1) * 0.5f) * spacing, (r - (rows - 1) * 0.5f) * spacing);
                    crowd.Add(SpawnMob(center + offset, locked));
                }
            }

            return crowd;
        }

        // ---- 구조 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Bosses_GetMobShove_FromControllerAwake_AndMobsDoNot()
        {
            var goal = Goal(new Vector2(30f, 0f));
            var boss = SpawnBoss(BossPrefab, BossDefinitionPath, new Vector2(-12f, 0f), goal, false);
            // 컨트롤러를 끄기 전에 Awake가 이미 돌았다. 모든 보스 프리팹에 붙어야 한다.
            Assert.That(Shove(boss), Is.Not.Null, "Boss_Mid1에 BossMobShove가 붙는다");
            var mob = SpawnMob(Vector2.zero, true);
            Assert.That(Shove(mob), Is.Null, "일반 몹에는 붙지 않는다");
            foreach (var path in new[] { OtherBossPrefab, "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab" })
            {
                var other = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), new Vector2(0f, 20f), Quaternion.identity);
                spawned.Add(other);
                Assert.That(Shove(other), Is.Not.Null, path);
            }

            yield return null;
        }

        // ---- (a) 몹 무리를 지나 제한 시간 안에 목표에 도달 / (b) 겹침·튕김 없음 ----

        [UnityTest, Timeout(60000)]
        public IEnumerator Boss_PassesThroughMobCrowd_ReachesGoalInTime_MobsStayPutAndNotStacked()
        {
            var goal = Goal(new Vector2(14f, 0f));
            var boss = SpawnBoss(BossPrefab, BossDefinitionPath, new Vector2(-12f, 0f), goal, true);
            var crowd = SpawnCrowd(3, 7, 0.9f, Vector2.zero, true);
            var start = crowd.Select(m => (Vector2)m.transform.position).ToArray();
            var bossBody = boss.GetComponent<Rigidbody2D>();
            var bossCollider = boss.GetComponent<Collider2D>();
            float maxMobSpeed = 0f;

            float end = Time.realtimeSinceStartup + 40f;
            // 무리 중심(x=0)을 완전히 지나 오른쪽(x>6)에 닿을 때까지.
            while (bossBody.position.x < 6f)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"보스가 몹 무리를 지나지 못했다: x={bossBody.position.x:0.00}");
                foreach (var mob in crowd) maxMobSpeed = Mathf.Max(maxMobSpeed, mob.GetComponent<Rigidbody2D>().linearVelocity.magnitude);
                yield return new WaitForFixedUpdate();
            }

            Assert.That(ShovesApplied(boss), Is.GreaterThan(0), "몹을 실제로 밀었다");
            Assert.That(maxMobSpeed, Is.LessThanOrEqualTo(9f), "밀린 몹이 튕겨 나가지 않는다");

            // 잠시 정리한 뒤 (b): 몹은 보스 몸 위에 겹쳐 쌓이지 않고, 맵 밖 먼 곳으로 튕기지 않는다.
            yield return new WaitForSeconds(0.5f);
            for (int i = 0; i < crowd.Count; i++)
            {
                var position = (Vector2)crowd[i].transform.position;
                Assert.That(bossCollider.OverlapPoint(position), Is.False, $"몹 {i}이 보스 몸 안에 겹쳐 있다");
                Assert.That(Vector2.Distance(position, start[i]), Is.LessThan(8f), $"몹 {i}이 너무 멀리 밀렸다");
                Assert.That(crowd[i].GetComponent<EnemyHealth>().IsAlive, Is.True, "밀기는 피해를 주지 않는다");
            }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Boss_PassesThroughChasingMobs_ReachesGoalInTime()
        {
            // 몹도 같은 목표를 쫓는다(실제 전투와 가깝다). 몹 속도가 보스보다 빠르거나 비슷해도 보스가 막혀 서지 않는다.
            var goal = Goal(new Vector2(14f, 0f));
            var boss = SpawnBoss(BossPrefab, BossDefinitionPath, new Vector2(-12f, 0f), goal, true);
            var crowd = SpawnCrowd(2, 6, 0.9f, new Vector2(-6f, 0f), false);
            foreach (var mob in crowd) mob.GetComponent<EnemyBrain2D>().SetTarget(goal);
            var bossBody = boss.GetComponent<Rigidbody2D>();

            float end = Time.realtimeSinceStartup + 40f;
            while (Vector2.Distance(bossBody.position, goal.position) > 3f)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"보스가 제한 시간 안에 목표에 닿지 못했다: x={bossBody.position.x:0.00}");
                yield return new WaitForFixedUpdate();
            }
        }

        // ---- (c) 보스끼리·플레이어는 밀치지 않는다 ----

        [UnityTest, Timeout(40000)]
        public IEnumerator Boss_DoesNotShoveOtherBossOrPlayer()
        {
            var goal = Goal(new Vector2(14f, 0f));
            var boss = SpawnBoss(BossPrefab, BossDefinitionPath, new Vector2(-12f, 0f), goal, true);
            // 길 옆에 겹칠 만큼 가까이 다른 보스와 플레이어를 둔다. 둘 다 밀기 대상이 아니다.
            var other = SpawnBoss(OtherBossPrefab, OtherBossDefinitionPath, new Vector2(-4f, 3.2f), goal, false);
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            var player = Object.Instantiate(playerPrefab, new Vector2(-4f, -3.2f), Quaternion.identity);
            spawned.Add(player);
            foreach (var movement in player.GetComponents<MonoBehaviour>())
                if (movement.GetType().Name == "PlayerMovement") movement.enabled = false;

            var bossBody = boss.GetComponent<Rigidbody2D>();
            float end = Time.realtimeSinceStartup + 30f;
            while (bossBody.position.x < 2f)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), $"보스가 지나가지 못했다: x={bossBody.position.x:0.00}");
                yield return new WaitForFixedUpdate();
            }

            Assert.That(ShovesApplied(boss), Is.Zero, "다른 보스·플레이어는 밀기 대상이 아니다");
            Assert.That(ShovesApplied(other), Is.Zero);
        }

        // ---- 일시정지·정지 중에는 밀지 않는다 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Boss_StandingStill_DoesNotShove()
        {
            var goal = Goal(new Vector2(30f, 0f));
            var boss = SpawnBoss(BossPrefab, BossDefinitionPath, Vector2.zero, goal, false); // 행동 잠금: 제자리
            var crowd = SpawnCrowd(2, 2, 0.9f, new Vector2(1.5f, 0f), true);
            yield return new WaitForSeconds(0.6f);
            Assert.That(ShovesApplied(boss), Is.Zero, "멈춰 있는 보스는 몹을 밀지 않는다");
            Assert.That(crowd.All(m => m != null), Is.True);
        }

        // ---- 얼린 몹은 밀지 않는다(PR #656 리뷰) ----

        // 보스 몸에 닿지 않는 옆(1.9)에 둔 몹이 보스가 지나가는 동안 움직인 거리와 최대 속력, 보스의 밀기 횟수를 잰다.
        private IEnumerator PassBySideMob(bool freezeWhilePassing, bool shoveEnabled, Action<float, float, int> report)
        {
            var goal = Goal(new Vector2(14f, 0f));
            var boss = SpawnBoss(BossPrefab, BossDefinitionPath, new Vector2(-12f, 0f), goal, true);
            Shove(boss).GetType().GetField("shoveEnabled", Any).SetValue(Shove(boss), shoveEnabled);
            var mob = SpawnMob(new Vector2(-4f, 1.9f), false);
            var status = mob.GetComponent<EnemyStatusEffects>();
            var body = mob.GetComponent<Rigidbody2D>();
            var start = body.position;
            float maxSpeed = 0f;
            float end = Time.realtimeSinceStartup + 30f;
            while (boss.GetComponent<Rigidbody2D>().position.x < 2f)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "보스가 지나가지 못했다");
                if (freezeWhilePassing) status.ApplyFreeze(1f);
                else status.ReleaseFreeze();
                maxSpeed = Mathf.Max(maxSpeed, body.linearVelocity.magnitude);
                yield return new WaitForFixedUpdate();
            }

            report(Vector2.Distance(body.position, start), maxSpeed, ShovesApplied(boss));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Boss_DoesNotShoveFrozenMob()
        {
            float moved = -1f, speed = -1f; int shoves = -1;
            yield return PassBySideMob(true, true, (m, s, n) => { moved = m; speed = s; shoves = n; });
            Assert.That(shoves, Is.Zero, "얼린 몹은 밀기 대상이 아니다");
            Assert.That(moved, Is.LessThan(0.05f), "얼린 몹은 밀려 움직이지 않는다");
            Assert.That(speed, Is.LessThan(0.05f), "얼린 몹에 옆 속도가 더해지지 않는다");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Boss_ShovesMobAgain_AfterItThaws()
        {
            float moved = -1f; int shoves = -1;
            yield return PassBySideMob(false, true, (m, s, n) => { moved = m; shoves = n; });
            Assert.That(shoves, Is.GreaterThan(0), "얼지 않은(해동된) 몹은 같은 자리에서 밀린다");
            Assert.That(moved, Is.GreaterThan(0.05f));
        }
    }
}
#endif
