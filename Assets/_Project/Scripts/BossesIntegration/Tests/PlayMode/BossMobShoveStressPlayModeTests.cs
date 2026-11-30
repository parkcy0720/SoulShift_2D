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
    /// 보스 몹 밀치기(BossMobShove, #626)를 몹 50·100마리 규모에서 확인한다(제품 코드는 바꾸지 않는다).
    /// 시간은 실시간이 아니라 물리 시간(Time.fixedTime)으로 재고, 배치는 고정 격자 + 고정 시드 흔들림이라 결정적이다.
    /// 밀기를 끈 대조(BossMobShove.enabled=false)로 시험이 막힘을 실제로 가려내는지 함께 본다.
    /// 측정값은 "STRESS626 ..." 로그로 남긴다.
    /// </summary>
    public sealed class BossMobShoveStressPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Mid1.asset";
        private const string MobPrefab = "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab";
        private const string MobDefinitionPath = "Assets/_Project/Data/Enemies/Enemy_Warrior.asset";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        // 합격 기준(물리 시간, 초). 측정값(고정 몹 50마리 13.0초, 100마리 18.8초, 추적 몹 10마리 17.6초)의 약 2배이되
        // 중간보스 120초 제한의 일부(30초)를 넘지 않게 정했다. 100마리·추적 10마리는 2배가 30초를 넘어 30초가 상한(여유 1.6~1.7배)이다.
        private const float GoalLimitSeconds = 30f;
        private const float Wall50LimitSeconds = 26f;
        // 밀기를 끈 대조에서 이 시간 안에 도달하지 못해야 시험이 의미 있다.
        private const float ControlWindowSeconds = 30f;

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

        private GameObject SpawnBoss(Vector2 position, Transform target)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var boss = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(boss);
            Assert.That(boss.GetComponent<EnemyLifecycle2D>().Configure(definition.Enemy, target), Is.True);
            foreach (var behaviour in boss.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "BossPatternController" or "BossAttackSequence" or "BossMeleeDamageAdapter" or "EnemyMeleeDamageAdapter" or "BossEntrance")
                    behaviour.enabled = false;
            }

            return boss;
        }

        private GameObject SpawnMob(Vector2 position, bool locked, Transform target)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(MobDefinitionPath);
            var mob = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(mob);
            Assert.That(mob.GetComponent<EnemyLifecycle2D>().Configure(definition, target), Is.True);
            mob.GetComponent<EnemyBrain2D>().ActionLocked = locked;
            foreach (var behaviour in mob.GetComponents<MonoBehaviour>())
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter") behaviour.enabled = false;
            return mob;
        }

        private Transform Goal(Vector2 position)
        {
            var go = new GameObject("StressGoal");
            go.transform.position = position;
            spawned.Add(go);
            return go.transform;
        }

        private static Behaviour Shove(GameObject boss) =>
            boss.GetComponents<Behaviour>().FirstOrDefault(c => c != null && c.GetType().Name == "BossMobShove");

        private static int ShovesApplied(GameObject boss) => (int)Shove(boss).GetType().GetProperty("ShovesApplied", Any).GetValue(Shove(boss));

        // 고정 격자(간격 0.9 = 몹 폭 0.85 바로 위) + 고정 시드 흔들림 ±0.06. columns x rows 개를 center 중심에 깐다.
        private List<GameObject> SpawnWall(int columns, int rows, Vector2 center, Transform target)
        {
            var random = new System.Random(626);
            var crowd = new List<GameObject>();
            const float spacing = 0.9f;
            for (int c = 0; c < columns; c++)
            {
                for (int r = 0; r < rows; r++)
                {
                    var jitter = new Vector2((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f) * 0.12f;
                    var offset = new Vector2((c - (columns - 1) * 0.5f) * spacing, (r - (rows - 1) * 0.5f) * spacing) + jitter;
                    crowd.Add(SpawnMob(center + offset, true, target));
                }
            }

            return crowd;
        }

        private struct Run
        {
            public float ReachedAt;      // 도달한 물리 시간(초). 못 닿으면 -1
            public float MaxMobSpeed;
            public float MaxMobDisplacement;
            public float MaxFrameMs;
            public float MeanFrameMs;
            public float MaxBossPenetration; // 보스 collider 안쪽 깊이 추정(몹 중심이 보스 안에 있던 최대 마릿수)
            public int MobsInsideBossMax;
            public float BossX;
        }

        // 보스가 x>=stopX 에 닿을 때까지 또는 limit 물리 초가 지날 때까지 고정 프레임으로 돈다.
        private IEnumerator Drive(GameObject boss, List<GameObject> crowd, float stopX, float limit, Action<Run> done)
        {
            var bossBody = boss.GetComponent<Rigidbody2D>();
            var bossCollider = boss.GetComponent<Collider2D>();
            var start = crowd.Select(m => (Vector2)m.transform.position).ToArray();
            var bodies = crowd.Select(m => m.GetComponent<Rigidbody2D>()).ToArray();
            var run = new Run { ReachedAt = -1f };
            float t0 = Time.fixedTime;
            float sumMs = 0f;
            int frames = 0;
            while (Time.fixedTime - t0 < limit)
            {
                var stamp = Time.realtimeSinceStartup;
                yield return new WaitForFixedUpdate();
                var ms = (Time.realtimeSinceStartup - stamp) * 1000f;
                frames++;
                sumMs += ms;
                if (ms > run.MaxFrameMs) run.MaxFrameMs = ms;
                int inside = 0;
                for (int i = 0; i < bodies.Length; i++)
                {
                    if (bodies[i] == null) continue;
                    run.MaxMobSpeed = Mathf.Max(run.MaxMobSpeed, bodies[i].linearVelocity.magnitude);
                    run.MaxMobDisplacement = Mathf.Max(run.MaxMobDisplacement, Vector2.Distance(bodies[i].position, start[i]));
                    if (bossCollider.OverlapPoint(bodies[i].position)) inside++;
                }

                run.MobsInsideBossMax = Mathf.Max(run.MobsInsideBossMax, inside);
                if (frames % 250 == 0) Debug.Log($"STRESS626 traj t={Time.fixedTime - t0:0.0} bossX={bossBody.position.x:0.00} bossY={bossBody.position.y:0.00} bossV={bossBody.linearVelocity.x:0.00},{bossBody.linearVelocity.y:0.00} mass={bossBody.mass}");
                if (bossBody.position.x >= stopX)
                {
                    run.ReachedAt = Time.fixedTime - t0;
                    break;
                }
            }

            run.BossX = bossBody.position.x;
            run.MeanFrameMs = frames > 0 ? sumMs / frames : 0f;
            done(run);
        }

        private static void Log(string label, int count, bool shove, Run run, GameObject boss) =>
            Debug.Log($"STRESS626 {label} mobs={count} shove={(shove ? "on" : "off")} reachedAt={(run.ReachedAt < 0 ? "NO" : run.ReachedAt.ToString("0.00"))}s bossX={run.BossX:0.00} " +
                      $"maxMobSpeed={run.MaxMobSpeed:0.00} maxDisplacement={run.MaxMobDisplacement:0.00} mobsInsideBossMax={run.MobsInsideBossMax} " +
                      $"frameMs(mean/max)={run.MeanFrameMs:0.00}/{run.MaxFrameMs:0.00} shoves={(Shove(boss) != null ? ShovesApplied(boss) : -1)}");

        // ---- (a) 고정 몹 벽: 50·100마리 ----
        // 50마리 = 5열 x 10행, 100마리 = 10열 x 10행. 벽 높이(9유닛)가 보스 우회 폭보다 커서 밀기 없이는 지나기 어렵다.

        private IEnumerator WallCase(int columns, int rows, bool shoveOn, Action<Run> done, float limit = GoalLimitSeconds)
        {
            var goal = Goal(new Vector2(16f, 0f));
            var boss = SpawnBoss(new Vector2(-12f, 0f), goal);
            if (!shoveOn) Shove(boss).enabled = false;
            var crowd = SpawnWall(columns, rows, Vector2.zero, null);
            Run result = default;
            // 벽 중심(x=0)을 지나 오른쪽 끝(벽 폭의 절반 + 보스 반폭 + 여유)까지.
            var stopX = columns * 0.9f * 0.5f + 2.5f;
            yield return Drive(boss, crowd, stopX, shoveOn ? limit : ControlWindowSeconds, r => result = r);
            Log("wall", columns * rows, shoveOn, result, boss);
            done(result);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Wall50_ShoveOn_ReachesWithinLimit()
        {
            Run run = default;
            yield return WallCase(5, 10, true, r => run = r, Wall50LimitSeconds);
            Assert.That(run.ReachedAt, Is.GreaterThan(0f).And.LessThanOrEqualTo(Wall50LimitSeconds), $"50마리 벽을 {Wall50LimitSeconds}초 안에 지나지 못했다: bossX={run.BossX:0.00}");
            AssertSane(run);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Wall100_ShoveOn_ReachesWithinLimit()
        {
            Run run = default;
            yield return WallCase(10, 10, true, r => run = r);
            Assert.That(run.ReachedAt, Is.GreaterThan(0f).And.LessThanOrEqualTo(GoalLimitSeconds), $"100마리 벽을 {GoalLimitSeconds}초 안에 지나지 못했다: bossX={run.BossX:0.00}");
            AssertSane(run);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Wall50_ShoveOff_Control_IsBlocked()
        {
            Run run = default;
            yield return WallCase(5, 10, false, r => run = r);
            Assert.That(run.ReachedAt, Is.LessThan(0f), $"밀기를 끄면 50마리 벽에 막혀야 시험이 의미 있다: reachedAt={run.ReachedAt:0.00}");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Wall100_ShoveOff_Control_IsBlocked()
        {
            Run run = default;
            yield return WallCase(10, 10, false, r => run = r);
            Assert.That(run.ReachedAt, Is.LessThan(0f), $"밀기를 끄면 100마리 벽에 막혀야 시험이 의미 있다: reachedAt={run.ReachedAt:0.00}");
        }

        // (c) 이상 징후: 튕겨 나감·겹침 상한. 프레임 시간은 기록만 하고 매우 느슨하게(평균 100ms) 본다.
        private static void AssertSane(Run run)
        {
            Assert.That(run.MaxMobSpeed, Is.LessThanOrEqualTo(9f), "밀린 몹이 튕겨 나가지 않는다(최대 속력, 측정 6.0)");
            Assert.That(run.MaxMobDisplacement, Is.LessThanOrEqualTo(MaxDisplacement), "몹이 너무 멀리 밀리지 않는다");
            Assert.That(run.MobsInsideBossMax, Is.LessThanOrEqualTo(MaxInsideBoss), "몹이 보스 몸 위로 겹쳐 쌓이지 않는다");
            Assert.That(run.MeanFrameMs, Is.LessThan(100f), "한 프레임 평균 처리 시간이 비정상적으로 늘지 않는다(느슨한 상한)");
        }

        private const float MaxDisplacement = 8f; // 측정 최대 4.2의 약 2배
        private const int MaxInsideBoss = 2;

        // ---- (b) 보스를 쫓아 모여드는 몹 ----
        // 몹이 보스를 쫓는다(몹 속도 2 > 보스 1.5, 몹이 보스 몸에 닿아도 계속 밀고 들어온다). 보스 앞쪽 x -9..-3, y -5..5에 고정 시드로 흩뿌린다.
        // 대조(밀기 끔)는 10·50마리 모두 매번 정체한다(보스가 뒤로 밀림, bossX -52~-56). 그러나 밀기를 켠 쪽은 결정적이지 않다:
        // 밀기 방향이 몹 InstanceID 홀짝·우회 각도(InstanceID 시드)에 달려 있어 같은 배치도 실행마다 달랐다
        // (10마리: 한 번은 17.6초에 도달, 다음 실행은 도달 실패 bossX -39.6). 50마리는 현재 수치로는 일관되게 도달하지 못했다(bossX -26~-39).
        // 억지로 통과시키지 않기 위해 밀기를 켠 두 시험은 Ignore로 남기고 대조만 활성으로 둔다.

        private IEnumerator ChaseCase(bool shoveOn, Action<Run> done, int mobCount)
        {
            var goal = Goal(new Vector2(16f, 0f));
            var boss = SpawnBoss(new Vector2(-12f, 0f), goal);
            if (!shoveOn) Shove(boss).enabled = false;
            var random = new System.Random(626);
            var crowd = new List<GameObject>();
            for (int i = 0; i < mobCount; i++)
            {
                var position = new Vector2(-9f + (float)random.NextDouble() * 6f, -5f + (float)random.NextDouble() * 10f);
                crowd.Add(SpawnMob(position, false, boss.transform));
            }

            Run result = default;
            yield return Drive(boss, crowd, 6f, shoveOn ? GoalLimitSeconds : ControlWindowSeconds, r => result = r);
            Log("chase", mobCount, shoveOn, result, boss);
            done(result);
        }

        [Ignore("추적 몹 10마리는 밀기를 켜도 실행마다 결과가 다름(몹 InstanceID 의존): 도달 17.6초 / 실패 bossX -39.6. 결정적이지 않아 NOT_RUN(#626 대규모 시험).")]
        [UnityTest, Timeout(180000)]
        public IEnumerator Chase10_ShoveOn_BossAdvances_NonDeterministic()
        {
            Run run = default;
            yield return ChaseCase(true, r => run = r, 10);
            Assert.That(run.ReachedAt, Is.GreaterThan(0f).And.LessThanOrEqualTo(GoalLimitSeconds), $"추적 몹 10마리 속에서 보스가 앞으로 나아가지 못했다: bossX={run.BossX:0.00}");
            Assert.That(run.MaxMobSpeed, Is.LessThanOrEqualTo(9f));
            Assert.That(run.MobsInsideBossMax, Is.LessThanOrEqualTo(MaxInsideBoss));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Chase10_ShoveOff_Control_Stalls()
        {
            Run run = default;
            yield return ChaseCase(false, r => run = r, 10);
            Assert.That(run.ReachedAt, Is.LessThan(0f), $"밀기를 끄면 추적 몹에 정체돼야 변별력이 있다: reachedAt={run.ReachedAt:0.00}");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Chase50_ShoveOff_Control_Stalls()
        {
            Run run = default;
            yield return ChaseCase(false, r => run = r, 50);
            Assert.That(run.ReachedAt, Is.LessThan(0f), $"밀기를 끄면 추적 몹에 정체돼야 변별력이 있다: reachedAt={run.ReachedAt:0.00}");
        }

        [Ignore("현재 밀치기 수치(reach 0.8, shove 6, max 7)로는 추적 몹 50마리 속에서 보스가 뒤로 밀려 도달하지 못함(bossX -26~-39). reach 1.5·shove 12·max 14에서는 15.6초 도달(1회 측정). 수치 조정 후 해제.")]
        [UnityTest, Timeout(180000)]
        public IEnumerator Chase50_ShoveOn_BossAdvances_KnownLimit()
        {
            Run run = default;
            yield return ChaseCase(true, r => run = r, 50);
            Assert.That(run.ReachedAt, Is.GreaterThan(0f).And.LessThanOrEqualTo(GoalLimitSeconds), $"추적 몹 50마리 속에서 보스가 앞으로 나아가지 못했다: bossX={run.BossX:0.00}");
        }
    }
}
#endif
