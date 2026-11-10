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
    /// 적 추적 차단(AD-S07 B 연결 지점, 제안·팀 합의 대기)을 실제 프리팹·실제 시간에서 확인한다.
    /// 차단 입구를 부르는 스킬(C)은 아직 없으므로 EnemyStatusEffects.ApplyChaseBlock을 직접 호출한다.
    /// </summary>
    public sealed class EnemyChaseBlockPlayModeTests
    {
        private const string EnemyRoot = "Assets/_Project/Prefabs/Enemies/";
        private const string BossRoot = "Assets/_Project/Prefabs/Bosses/";
        private const int SourceId = 296;

        private Transform target;
        private GameObject gameFlowObject;

        public static string[] NormalEnemyNames => new[] { "Enemy_Warrior", "Enemy_Mage", "Enemy_Assassin", "Enemy_Golem" };

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            target = new GameObject("DummyTarget").transform;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(actor.gameObject);
            }

            Object.Destroy(target.gameObject);
            if (gameFlowObject != null) Object.Destroy(gameFlowObject);
            EnemyProjectile2D.DestroyAll();
        }

        private EnemyLifecycle2D Spawn(string name, Vector2 position, bool straight = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + name + ".prefab");
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            lifecycle.SetTarget(target);
            if (straight && lifecycle.Definition != null && lifecycle.Definition.ChaseStyle != EnemyChaseStyle.Straight)
            {
                EnemyChaseTestUtil.PinStraight(lifecycle, target);
            }

            return lifecycle;
        }

        private float DistanceToTarget(Component actor) => Vector2.Distance(actor.transform.position, target.position);

        [UnityTest]
        public IEnumerator Blocked_DoesNotMoveTowardTarget_ThenChasesAfterExpiry([ValueSource(nameof(NormalEnemyNames))] string name)
        {
            var enemy = Spawn(name, new Vector2(12f, 0f));
            var effects = enemy.GetComponent<EnemyStatusEffects>();
            Assert.That(effects.ApplyChaseBlock(SourceId, 0.6f), Is.True, name);
            var start = enemy.transform.position;

            yield return new WaitForSeconds(0.4f);
            Assert.That(Vector2.Distance(start, enemy.transform.position), Is.LessThan(0.05f), name + ": 차단 중에는 대상 쪽으로 움직이지 않는다");

            yield return new WaitForSeconds(0.5f);
            Assert.That(effects.IsChaseBlocked, Is.False, name);
            var resumedFrom = enemy.transform.position;
            yield return new WaitForSeconds(0.4f);
            Assert.That(Vector2.Distance(resumedFrom, enemy.transform.position), Is.GreaterThan(0.1f), name + ": 만료 후 다시 추적한다");
            Assert.That(DistanceToTarget(enemy), Is.LessThan(Vector2.Distance(start, target.position)), name);
        }

        [UnityTest]
        public IEnumerator Blocked_InsideAttackRange_KeepsAttacking()
        {
            target.position = new Vector3(0.3f, 0f, 0f);
            var enemy = Spawn("Enemy_Warrior", Vector2.zero);
            var attacks = 0;
            enemy.Brain.AttackRequested += _ => attacks++;
            Assert.That(enemy.GetComponent<EnemyStatusEffects>().ApplyChaseBlock(SourceId, 5f), Is.True);

            yield return new WaitForSeconds(0.5f);

            Assert.That(attacks, Is.GreaterThanOrEqualTo(1), "사거리 안이면 차단 중에도 공격 요청을 계속한다");
            Assert.That(enemy.Brain.State, Is.EqualTo(EnemyAiState.Attacking));
        }

        [UnityTest]
        public IEnumerator OnlyTheBlockedEnemy_Stops()
        {
            var blocked = Spawn("Enemy_Warrior", new Vector2(12f, 3f));
            var free = Spawn("Enemy_Warrior", new Vector2(12f, -3f));
            blocked.GetComponent<EnemyStatusEffects>().ApplyChaseBlock(SourceId, 5f);
            var blockedStart = blocked.transform.position;
            var freeStart = free.transform.position;

            yield return new WaitForSeconds(0.5f);

            Assert.That(Vector2.Distance(blockedStart, blocked.transform.position), Is.LessThan(0.05f));
            Assert.That(Vector2.Distance(freeStart, free.transform.position), Is.GreaterThan(0.3f), "다른 적은 계속 추적한다");
        }

        [UnityTest]
        public IEnumerator StunAndBlock_RecoverAfterBothEnd()
        {
            var enemy = Spawn("Enemy_Warrior", new Vector2(12f, 0f));
            var effects = enemy.GetComponent<EnemyStatusEffects>();
            effects.ApplyStun(0.3f);
            effects.ApplyChaseBlock(SourceId, 0.6f);
            var start = enemy.transform.position;

            yield return new WaitForSeconds(0.45f);
            Assert.That(effects.IsStunned, Is.False);
            Assert.That(Vector2.Distance(start, enemy.transform.position), Is.LessThan(0.05f), "기절이 끝나도 차단이 남아 있으면 멈춰 있다");

            yield return new WaitForSeconds(0.5f);
            var resumedFrom = enemy.transform.position;
            yield return new WaitForSeconds(0.4f);
            Assert.That(Vector2.Distance(resumedFrom, enemy.transform.position), Is.GreaterThan(0.1f), "둘 다 끝나면 정상 추적");
        }

        [UnityTest]
        public IEnumerator KnockbackAndBlock_KnockbackStillMoves_ThenRecovers()
        {
            var enemy = Spawn("Enemy_Warrior", new Vector2(12f, 0f));
            var effects = enemy.GetComponent<EnemyStatusEffects>();
            effects.ApplyChaseBlock(SourceId, 0.8f);
            effects.ApplyKnockback(Vector2.up, 1f, 0.3f);
            var start = enemy.transform.position;

            yield return new WaitForSeconds(0.5f);
            Assert.That(enemy.transform.position.y - start.y, Is.InRange(0.7f, 1.2f), "밀쳐내기는 차단과 무관하게 기존대로 움직인다");
            Assert.That(Mathf.Abs(enemy.transform.position.x - start.x), Is.LessThan(0.1f), "차단 중이라 대상 쪽(-x)으로는 가지 않는다");

            yield return new WaitForSeconds(0.6f);
            var resumedFrom = enemy.transform.position;
            yield return new WaitForSeconds(0.4f);
            Assert.That(resumedFrom.x - enemy.transform.position.x, Is.GreaterThan(0.1f), "풀린 뒤 다시 대상 쪽으로 추적한다");
        }

        [UnityTest]
        public IEnumerator RunRestart_LeavesNoBlock()
        {
            var flowType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("SoulShift.Core.GameFlow")).First(t => t != null);
            gameFlowObject = new GameObject("GameFlow");
            var flow = gameFlowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));

            var enemy = Spawn("Enemy_Warrior", new Vector2(12f, 0f));
            var effects = enemy.GetComponent<EnemyStatusEffects>();
            yield return null; // 재시작 구독은 Start에서 이뤄진다
            Assert.That(effects.ApplyChaseBlock(SourceId, 8f), Is.True);

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(effects.IsChaseBlocked, Is.False, "새 런이 시작되면 차단이 남지 않는다");
        }

        [UnityTest]
        public IEnumerator DisableAndReenable_LeavesNoBlock()
        {
            var enemy = Spawn("Enemy_Warrior", new Vector2(12f, 0f));
            var effects = enemy.GetComponent<EnemyStatusEffects>();
            yield return null;
            Assert.That(effects.ApplyChaseBlock(SourceId, 8f), Is.True);

            enemy.gameObject.SetActive(false); // 풀·재사용 오브젝트가 꺼졌다 켜지는 경우
            enemy.gameObject.SetActive(true);
            yield return null;

            Assert.That(effects.IsChaseBlocked, Is.False, "다시 켜질 때 차단이 남지 않는다");
        }

        [UnityTest]
        public IEnumerator Death_EndsBlock()
        {
            var enemy = Spawn("Enemy_Warrior", new Vector2(12f, 0f));
            var effects = enemy.GetComponent<EnemyStatusEffects>();
            effects.ApplyChaseBlock(SourceId, 8f);

            enemy.ApplyDamage(100000f);
            yield return null;

            Assert.That(effects.IsChaseBlocked, Is.False);
            Assert.That(effects.ApplyChaseBlock(SourceId, 1f), Is.False, "시체는 차단을 받지 않는다");
        }

        [Test]
        public void Bosses_AreImmuneToChaseBlock()
        {
            foreach (var name in new[] { "Boss_Mid1", "Boss_Mid2", "Boss_Final" })
            {
                var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossRoot + name + ".prefab"));
                try
                {
                    var effects = instance.GetComponent<EnemyStatusEffects>();
                    Assert.That(effects, Is.Not.Null, name);
                    Assert.That(effects.ImmuneToChaseBlock, Is.True, name);
                    Assert.That(effects.ApplyChaseBlock(SourceId, 1f), Is.False, name);
                    Assert.That(effects.IsChaseBlocked, Is.False, name);
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
        }

        [Test]
        public void NormalEnemyPrefabs_AreNotImmuneToChaseBlock()
        {
            foreach (var name in NormalEnemyNames)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyRoot + name + ".prefab");
                Assert.That(prefab.GetComponent<EnemyStatusEffects>().ImmuneToChaseBlock, Is.False, name);
            }
        }

        [UnityTest]
        public IEnumerator WithoutBlock_NormalEnemiesStillChase_StraightAndDetour([ValueSource(nameof(NormalEnemyNames))] string name)
        {
            var straight = Spawn(name, new Vector2(12f, 0f));
            var detour = Spawn(name, new Vector2(12f, 6f), false);
            var straightStart = DistanceToTarget(straight);
            var detourStart = DistanceToTarget(detour);

            yield return new WaitForSeconds(0.5f);

            Assert.That(straight.GetComponent<EnemyStatusEffects>().IsChaseBlocked, Is.False, name);
            Assert.That(DistanceToTarget(straight), Is.LessThan(straightStart - 0.2f), name + ": 직선 추적");
            Assert.That(DistanceToTarget(detour), Is.LessThan(detourStart - 0.1f), name + ": 우회 추적도 대상에 가까워진다");
        }
    }
}
#endif
