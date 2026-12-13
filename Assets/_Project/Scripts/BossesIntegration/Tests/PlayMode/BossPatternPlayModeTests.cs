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
    /// 최종 보스 패턴 3개를 실제 Boss_Final·Player 프리팹으로 확인한다. BossPatternController·Player·GameFlow는 Assembly-CSharp에 있어
    /// 이 어셈블리가 직접 참조할 수 없으므로 리플렉션으로 읽고 쓴다. 시간은 짧게 줄인 값(쿨다운·예고)으로 돌린다.
    /// 접촉 근접 공격은 패턴 피해와 섞이지 않도록 EnemyMeleeDamageAdapter·BossMeleeDamageAdapter·BossAttackSequence를 꺼서 격리한다.
    /// </summary>
    public sealed class BossPatternPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private GameObject player;
        private GameObject gameFlowObject;
        private Type flowType;
        private Component flow;

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
            public readonly List<(BossPatternKind kind, float time)> Started = new List<(BossPatternKind, float)>();
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(actor.gameObject);
            }

            foreach (var projectile in Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None))
            {
                Object.Destroy(projectile.gameObject);
            }

            foreach (var leftover in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)
                         .Where(r => r.name == "BossPatternTelegraph"))
            {
                Object.Destroy(leftover.gameObject);
            }

            if (player != null) Object.Destroy(player);
            if (gameFlowObject != null) Object.Destroy(gameFlowObject);
            player = null;
            gameFlowObject = null;
        }

        private static Component ControllerOf(GameObject target)
        {
            return target.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossPatternController");
        }

        private static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, Any);
            Assert.That(info, Is.Not.Null, field);
            info.SetValue(target, value);
        }

        private static object Get(object target, string member)
        {
            var type = target.GetType();
            var property = type.GetProperty(member, Any);
            return property != null ? property.GetValue(target) : type.GetField(member, Any).GetValue(target);
        }

        private GameObject CreatePlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            var state = PlayerState();
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            // 큰 피해(돌진 75)로 게임 오버가 걸리지 않게 HP를 크게 잡고 감소량만 본다.
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            return player;
        }

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private float PlayerHp()
        {
            var state = PlayerState();
            return (float)state.GetType().GetProperty("CurrentHp").GetValue(state);
        }

        private static Transform DummyTarget(Vector2 position)
        {
            return new GameObject("DummyTarget") { transform = { position = position } }.transform;
        }

        private static Boss SpawnBoss(Vector2 position, Transform target, BossPatternKind[] order,
            float cooldown = 0.3f, float telegraph = 0.2f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);

            foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
            }

            var boss = new Boss { Object = instance, Lifecycle = lifecycle, Controller = ControllerOf(instance) };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Final에 BossPatternController가 있어야 한다");
            Set(boss.Controller, "patternOrder", order);
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Controller, "chargeTelegraphSeconds", telegraph);
            Set(boss.Controller, "chargeSeconds", 1f);
            Set(boss.Controller, "shockwaveTelegraphSeconds", telegraph);
            // 시간 값은 Awake에서 스케줄러로 옮겨지므로 값을 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            Action<BossPatternKind> started = kind => boss.Started.Add((kind, Time.time));
            Action<BossPatternKind> finished = kind => boss.Finished.Add(kind);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, started);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, finished);
            return boss;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout, string message)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("시간 초과: " + message);
                yield return null;
            }
        }

        private static void StopTicking(Boss boss) => ((Behaviour)boss.Controller).enabled = false;

        private IEnumerator CreateFlow()
        {
            flowType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift.Core.GameFlow")).First(t => t != null);
            gameFlowObject = new GameObject("GameFlow");
            flow = gameFlowObject.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
        }

        // ---- 구조 ----

        [Test]
        public void OnlyBossesWithPatternsHavePatternController()
        {
            // 보스 3종 모두 패턴 컨트롤러가 있고 일반 적에는 없다.
            Assert.That(ControllerOf(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab)), Is.Not.Null);
            // 집행관(Boss_Mid1, #351·#352)과 감찰관(Boss_Mid2, #354~#357)도 모듈 패턴을 위해 컨트롤러를 갖는다.
            Assert.That(ControllerOf(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab")), Is.Not.Null);
            Assert.That(ControllerOf(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab")), Is.Not.Null);
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab", "Assets/_Project/Prefabs/Enemies/Enemy_Mage.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Golem.prefab", "Assets/_Project/Prefabs/Enemies/Enemy_Assassin.prefab",
                     })
            {
                Assert.That(ControllerOf(AssetDatabase.LoadAssetAtPath<GameObject>(path)), Is.Null, path);
            }
        }

        // ---- 패턴 1회당 피해 1회 ----

        [UnityTest]
        public IEnumerator Charge_DamagesPlayerOnce_PerCharge()
        {
            CreatePlayer(new Vector2(4f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.Charge });
            var finished = false;
            Action<BossPatternKind> stop = _ => { finished = true; StopTicking(boss); };
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => finished, 4f, "돌진이 끝나야 한다");

            float expected = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * 1.5f;
            Assert.That(before - PlayerHp(), Is.EqualTo(expected), "돌진 중 여러 프레임 닿아도 피해는 1회(공격력 × 1.5)");
            Assert.That(boss.Object.transform.position.x, Is.GreaterThan(1f), "플레이어 방향(+x)으로 돌진했다");
        }

        [UnityTest]
        public IEnumerator Radial_Fires8Directions_AndHitsPlayerOnce()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.Radial });
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count > 0, 2f, "방사형 발사");
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(8));
            var angles = Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None)
                .Select(p => Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(p.Direction.y, p.Direction.x) * Mathf.Rad2Deg, 360f)) % 360)
                .OrderBy(a => a).ToArray();
            Assert.That(angles, Is.EqualTo(new[] { 0, 45, 90, 135, 180, 225, 270, 315 }));

            yield return new WaitForSeconds(1.2f);

            float expected = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage;
            Assert.That(before - PlayerHp(), Is.EqualTo(expected), "플레이어 방향 투사체 1발만 맞아 공격력만큼 1회");
        }

        [UnityTest]
        public IEnumerator Radial_AfterLauncherComponentDestroyed_StillHitsPlayer()
        {
            AssertRadialHitAfterLauncherDestroyed(false);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Radial_AfterLauncherObjectDestroyed_StillHitsPlayer()
        {
            AssertRadialHitAfterLauncherDestroyed(true);
            yield return null;
        }

        private void AssertRadialHitAfterLauncherDestroyed(bool destroyWholeObject)
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.Radial });
            boss.Controller.GetType().GetMethod("FireRadial", Any).Invoke(boss.Controller, null);
            var projectiles = Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None);
            Assert.That(projectiles, Has.Length.EqualTo(8));
            if (!destroyWholeObject)
            {
                // 모듈 컴포넌트가 [RequireComponent(BossPatternController)]로 컨트롤러 제거를 막으므로 먼저 치운다.
                foreach (var module in boss.Object.GetComponents<MonoBehaviour>()
                             .Where(c => c != null && c.GetType().GetInterfaces().Any(i => i.Name == "IBossPatternModule")).ToArray())
                {
                    Object.DestroyImmediate(module);
                }
            }

            Object.DestroyImmediate(destroyWholeObject ? (Object)boss.Object : boss.Controller);
            Physics2D.SyncTransforms();
            foreach (var projectile in projectiles) projectile.Step(1f);
            float expected = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage;
            Assert.That(before - PlayerHp(), Is.EqualTo(expected));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Ranged_AfterLauncherComponentDestroyed_StillHitsPlayer()
        {
            AssertRangedHitAfterLauncherDestroyed(false);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Ranged_AfterLauncherObjectDestroyed_StillHitsPlayer()
        {
            AssertRangedHitAfterLauncherDestroyed(true);
            yield return null;
        }

        private void AssertRangedHitAfterLauncherDestroyed(bool destroyWholeObject)
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Mage.prefab");
            var enemy = Object.Instantiate(prefab, Vector2.zero, Quaternion.identity);
            var lifecycle = enemy.GetComponent<EnemyLifecycle2D>();
            var adapter = enemy.GetComponent("EnemyRangedAttackAdapter");
            adapter.GetType().GetMethod("OnAttackRequested", Any).Invoke(adapter,
                new object[] { new EnemyAttackRequest(lifecycle.Brain, player.transform, Time.time) });
            var projectiles = Object.FindObjectsByType<EnemyProjectile2D>(FindObjectsSortMode.None);
            Assert.That(projectiles, Has.Length.EqualTo(1));
            float expected = lifecycle.Definition.AttackDamage * lifecycle.DamageMultiplier;
            Object.DestroyImmediate(destroyWholeObject ? (Object)enemy : adapter);
            Physics2D.SyncTransforms();
            projectiles[0].Step(1f);
            Assert.That(before - PlayerHp(), Is.EqualTo(expected));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Shockwave_TelegraphsThenDamagesOnlyInsideRadius()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.Shockwave });
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => (bool)Get(boss.Controller, "HasTelegraph"), 2f, "충격파 예고 표시");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 중에는 피해가 없다");
            yield return WaitUntil(() => boss.Finished.Count > 0, 2f, "충격파 실행");

            float expected = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * 1.2f;
            Assert.That(before - PlayerHp(), Is.EqualTo(expected).Within(0.001f), "반지름 4 안: 공격력 × 1.2 한 번");
            Assert.That((bool)Get(boss.Controller, "HasTelegraph"), Is.False, "실행하면 예고가 사라진다");
        }

        [UnityTest]
        public IEnumerator Shockwave_DoesNotDamagePlayerOutsideRadius()
        {
            CreatePlayer(new Vector2(7f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.Shockwave });
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count > 0, 3f, "충격파 실행");

            Assert.That(PlayerHp(), Is.EqualTo(before));
        }

        // ---- 쿨다운 ----

        [UnityTest]
        public IEnumerator Patterns_StartOneCooldownApart()
        {
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial }, 0.4f);

            yield return WaitUntil(() => boss.Started.Count >= 3, 4f, "패턴 3회");
            StopTicking(boss);

            Assert.That(boss.Started[1].time - boss.Started[0].time, Is.EqualTo(0.4f).Within(0.12f));
            Assert.That(boss.Started[2].time - boss.Started[1].time, Is.EqualTo(0.4f).Within(0.12f));
        }

        // ---- 일시정지 ----

        [UnityTest]
        public IEnumerator Pause_FreezesCooldownAndTelegraph()
        {
            CreatePlayer(new Vector2(7f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.Shockwave }, 0.3f, 0.4f);

            yield return WaitUntil(() => boss.Started.Count == 1, 2f, "예고 시작");
            Time.timeScale = 0f;
            yield return null;
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(boss.Finished, Is.Empty, "예고(0.4초) 중 정지 0.8초 동안 실행되지 않는다");
            Assert.That((bool)Get(boss.Controller, "HasTelegraph"), Is.True, "정지 중 예고 유지");

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 2f, "재개 후 실행");
            StopTicking(boss);
        }

        // ---- 사망 ----

        [UnityTest]
        public IEnumerator Death_DuringTelegraph_StopsPatternAndClearsTelegraph()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.Shockwave }, 0.3f, 0.6f);

            yield return WaitUntil(() => (bool)Get(boss.Controller, "HasTelegraph"), 2f, "예고 표시");
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That((bool)Get(boss.Controller, "HasTelegraph"), Is.False, "사망 시 예고 제거");
            yield return new WaitForSeconds(1.5f);
            Assert.That(boss.Finished, Is.Empty, "죽은 보스는 패턴을 실행하지 않는다");
            Assert.That(boss.Started.Count, Is.EqualTo(1));
            Assert.That(PlayerHp(), Is.EqualTo(before));
            // 보스는 사망하면 파괴될 수 있다. 남아 있다면 사망 상태여야 한다.
            if (boss.Object != null)
            {
                Assert.That(boss.Lifecycle.Brain.State, Is.EqualTo(EnemyAiState.Dead));
                Assert.That(boss.Lifecycle.Brain.enabled, Is.False, "죽은 보스의 추적을 다시 켜지 않는다");
            }
        }

        [UnityTest]
        public IEnumerator Death_ClearsRemainingProjectiles()
        {
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial });

            yield return WaitUntil(() => EnemyProjectile2D.LiveCount == 8, 2f, "투사체 8발");
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0), "사망 시 남은 패턴 투사체 제거");
        }

        // ---- 재시작 ----

        [UnityTest]
        public IEnumerator RunReset_ClearsProjectilesAndTelegraph_AndRestartsCooldown()
        {
            yield return CreateFlow();
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial });
            yield return WaitUntil(() => EnemyProjectile2D.LiveCount == 8, 2f, "투사체 8발");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0), "재시작 후 잔존 투사체 0");
            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That((bool)Get(boss.Controller, "HasTelegraph"), Is.False);
            StopTicking(boss);
        }

        [UnityTest]
        public IEnumerator RunReset_ClearsProjectiles_EvenAfterBossIsDestroyed()
        {
            yield return CreateFlow();
            var boss = SpawnBoss(new Vector2(0f, 50f), DummyTarget(new Vector2(0f, -50f)), new[] { BossPatternKind.Radial });
            yield return WaitUntil(() => EnemyProjectile2D.LiveCount == 8, 2f, "투사체 8발");
            StopTicking(boss);

            // 발사자를 완전히 파괴한 뒤(구독자가 사라진 상태)에 재시작한다.
            Object.Destroy(boss.Object);
            yield return null;
            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(8), "발사자가 사라져도 투사체는 남아 있다(수명 전)");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(EnemyProjectile2D.LiveCount, Is.EqualTo(0), "발사자 파괴 후 재시작에도 투사체 0");
        }
    }
}
#endif
