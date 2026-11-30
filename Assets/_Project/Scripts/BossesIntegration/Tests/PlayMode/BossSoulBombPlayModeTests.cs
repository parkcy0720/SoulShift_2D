#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Enemies;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// 영혼 폭탄(제안, 팀 합의 대기)을 실제 Boss_Final·Player 프리팹으로 확인한다.
    /// BossPatternController·BossSoulBombPattern·BossSoulOrb·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 시간은 짧게 줄인 값(쿨다운·소환·폭발까지·예고)으로 돌린다. 접촉 근접 공격과 플레이어 자동 공격은 패턴과 섞이지 않도록 꺼서 격리한다
    /// (자동 공격으로 구체를 부수는 시험만 켠다).
    /// </summary>
    public sealed class BossSoulBombPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string PatternTelegraphName = "BossPatternTelegraph";
        private const string BlastName = "SoulBombBlast";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private GameObject player;
        private Type flowType;
        private Component flow;
        private int deathEvents;
        private Action<EnemyDeathInfo> deathHandler;

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
            public Component Module;
            public readonly List<BossPatternKind> Started = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            deathEvents = 0;
            deathHandler = _ => deathEvents++;
            EnemyDeathEvents.Died += deathHandler;
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            EnemyDeathEvents.Died -= deathHandler;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var orb in Orbs()) Object.Destroy(orb.gameObject);
            foreach (var leftover in TelegraphsNamed(PatternTelegraphName)) Object.Destroy(leftover);
            foreach (var blast in TelegraphsNamed(BlastName)) Object.Destroy(blast);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            if (player != null) Object.Destroy(player);
            player = null;
            flow = null;
        }

        // ---- 도우미 ----

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

        private static Component Find(GameObject target, string typeName) =>
            target.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == typeName);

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

        private static GameObject[] TelegraphsNamed(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == name).Select(t => t.gameObject).ToArray();

        private static int ActiveTelegraphCount() => TelegraphsNamed(PatternTelegraphName).Count(t => t.activeInHierarchy);

        private static Component[] Orbs() =>
            Object.FindObjectsByType(FindType("SoulShift.Integration.BossSoulOrb"), FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Cast<Component>().Where(c => c != null && c.gameObject.activeInHierarchy).OrderBy(c => c.name).ToArray();

        private static Vector2[] OrbPositions() => Orbs().Select(c => (Vector2)c.transform.position).ToArray();

        private static int DropComponentCount() =>
            Object.FindObjectsByType(FindType("SoulShift.Mobs.MobDropOnDeath"), FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        private static IDamageable AsDamageable(Component orb) => (IDamageable)orb;

        private GameObject CreatePlayer(Vector2 position, bool bodyForm = true, bool autoAttack = false)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            if (bodyForm)
            {
                var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
                var state = PlayerState();
                Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
                state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            }

            if (!autoAttack)
            {
                foreach (var behaviour in player.GetComponents<MonoBehaviour>())
                {
                    if (behaviour.GetType().Name is "PlayerAutoAttackController" or "SoulAutoAttack") behaviour.enabled = false;
                }
            }
            else if (Find(player, "PlayerAutoAttackController") == null)
            {
                // Player 프리팹에 없을 수 있어 실제 게임처럼 붙여 쓴다(다른 전투 시험과 같은 방식).
                player.AddComponent(FindType("SoulShift.Integration.PlayerAutoAttackController"));
            }

            return player;
        }

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        private Boss SpawnBoss(Vector2 position, Transform target, BossPatternKind[] order,
            float cooldown = 0.2f, float summon = 0.4f, float fuse = 1.5f, float warning = 0.5f, int count = 3, float speedRatio = -1f)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath);
            var instance = Object.Instantiate(prefab, position, Quaternion.identity);
            spawned.Add(instance);
            var lifecycle = instance.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Configure(definition.Enemy, target), Is.True);

            foreach (var behaviour in instance.GetComponents<MonoBehaviour>())
            {
                if (behaviour.GetType().Name is "EnemyMeleeDamageAdapter" or "BossMeleeDamageAdapter" or "BossAttackSequence") behaviour.enabled = false;
            }

            var boss = new Boss
            {
                Object = instance,
                Lifecycle = lifecycle,
                Controller = Find(instance, "BossPatternController"),
                Module = Find(instance, "BossSoulBombPattern")
            };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Final에 BossPatternController가 있어야 한다");
            Assert.That(boss.Module, Is.Not.Null, "Boss_Final에 BossSoulBombPattern이 있어야 한다");
            Set(boss.Controller, "patternOrder", order);
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Module, "orbCount", count);
            Set(boss.Module, "summonSeconds", summon);
            Set(boss.Module, "fuseSeconds", fuse);
            Set(boss.Module, "warningSeconds", warning);
            if (speedRatio > 0f) Set(boss.Module, "speedRatioToPlayer", speedRatio);
            // 값은 Awake에서 모듈·스케줄러로 옮겨지므로 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            Action<BossPatternKind> started = kind => boss.Started.Add(kind);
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

        private static string Step(Boss boss) => Get(boss.Module, "Step").ToString();

        private static int Live(Boss boss) => (int)Get(boss.Module, "LiveOrbCount");

        private static int Exploded(Boss boss) => (int)Get(boss.Module, "ExplodedCount");

        private static float ScaledDamage(Boss boss, float multiplier) =>
            (float)boss.Controller.GetType().GetMethod("ScaledDamage", Any).Invoke(boss.Controller, new object[] { multiplier });

        private IEnumerator CreateFlow()
        {
            flowType = FindType("SoulShift.Core.GameFlow");
            foreach (var stale in Object.FindObjectsByType(flowType, FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Object.DestroyImmediate(((Component)stale).gameObject);
            }

            var go = new GameObject("GameFlow");
            spawned.Add(go);
            flow = go.AddComponent(flowType);
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
        }

        private static readonly BossPatternKind[] OnlyBomb = { BossPatternKind.SoulBomb };

        // ---- 구조 ----

        [Test]
        public void FinalBossPrefab_HasModule_SoulBombFollowsExistingPatterns_InputReversalIsLast()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, "BossSoulBombPattern"), Is.Not.Null);

            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            // #608 이후 순서: 기존 7개 → SoulBomb(104) → InputReversal(105)
            Assert.That(order, Is.EqualTo(new[]
            {
                BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave,
                BossPatternKind.ChainCharge, BossPatternKind.SoulAbsorb, BossPatternKind.SpiralBarrage, BossPatternKind.ShadowClone,
                BossPatternKind.SoulBomb, BossPatternKind.InputReversal
            }), "기존 7개 순서 그대로 → SoulBomb → InputReversal");
            Assert.That(order.Take(3), Is.EqualTo(new[] { BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave }),
                "기존 3패턴 순서는 그대로");
            Assert.That(Array.IndexOf(order, BossPatternKind.SoulBomb), Is.EqualTo(order.Length - 2), "SoulBomb은 기존 패턴 바로 뒤");
            Assert.That(order.Last(), Is.EqualTo(BossPatternKind.InputReversal), "입력 반전(#608)이 마지막");
            Assert.That(order.Count(k => k == BossPatternKind.SoulBomb), Is.EqualTo(1), "한 번만 들어 있다");
            Assert.That(order.Where(k => k != BossPatternKind.SoulBomb).Distinct().Count(), Is.EqualTo(order.Length - 1),
                "기존 패턴 항목은 그대로(중복 추가 없음)");
        }

        [Test]
        public void SoulBombEntersTheSchedulerOrder_ExistingPatternsKeepTheirOrder()
        {
            var timings = new[]
            {
                new BossPatternTiming(BossPatternKind.Charge, 0.1f, 0.1f), new BossPatternTiming(BossPatternKind.Radial, 0.1f, 0.1f),
                new BossPatternTiming(BossPatternKind.Shockwave, 0.1f, 0.1f), new BossPatternTiming(BossPatternKind.SoulBomb, 0.1f, 0.1f),
            };
            var scheduler = new BossPatternScheduler(0.1f, timings);
            var seen = new List<BossPatternKind>();
            scheduler.TelegraphStarted += seen.Add;
            for (int i = 0; i < 200 && seen.Count < 5; i++) scheduler.Tick(0.05f);

            Assert.That(seen.Take(5), Is.EqualTo(new[]
            {
                BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave, BossPatternKind.SoulBomb, BossPatternKind.Charge
            }), "새 패턴은 끝에 끼고 앞의 순서는 그대로, 한 바퀴 돌면 다시 처음부터");
        }

        [Test]
        public void MidBossAndNormalEnemyPrefabs_HaveNoSoulBombModule()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>(path), "BossSoulBombPattern"), Is.Null, path);
            }
        }

        [Test]
        public void Setup_IsIdempotent()
        {
            var root = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab));
            spawned.Add(root);
            var setup = FindType("SoulShift.IntegrationEditor.BossSoulBombPatternSetup");
            var before = ((BossPatternKind[])Get(Find(root, "BossPatternController"), "patternOrder")).ToArray();

            setup.GetMethod("Apply").Invoke(null, new object[] { root });
            setup.GetMethod("Apply").Invoke(null, new object[] { root });

            Assert.That(root.GetComponents<Component>().Count(c => c != null && c.GetType().Name == "BossSoulBombPattern"), Is.EqualTo(1));
            Assert.That(((BossPatternKind[])Get(Find(root, "BossPatternController"), "patternOrder")).ToArray(), Is.EqualTo(before),
                "이미 들어 있으면 순서를 바꾸지 않는다");
        }

        // ---- 구체는 적 시스템에 등록되지 않는다 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Orb_HasNoEnemyKillDropCorpseOrPossessionComponents_ButIsDamageableWithACollider()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 1.0f);
            yield return WaitUntil(() => Live(boss) == 3, 3f, "구체 3개 소환");
            StopTicking(boss);

            foreach (var orb in Orbs())
            {
                var names = orb.GetComponents<Component>().Select(c => c.GetType().Name).ToArray();
                Assert.That(names, Does.Not.Contain("EnemyHealth"), "처치 수 이벤트는 EnemyHealth에서만 나온다");
                Assert.That(names, Does.Not.Contain("EnemyLifecycle2D"));
                Assert.That(names, Does.Not.Contain("EnemyBrain2D"));
                Assert.That(names, Does.Not.Contain("EnemyCorpse"));
                Assert.That(names, Does.Not.Contain("MobDropOnDeath"));
                Assert.That(names, Does.Not.Contain("EnemyPossessableCorpseAdapter"));
                Assert.That(orb.GetComponents<MonoBehaviour>().Any(b => b.GetType().GetInterfaces().Any(i => i.Name == "IPossessableCorpse")),
                    Is.False, "빙의 대상(IPossessableCorpse)이 아니다");
                Assert.That(orb is IDamageable, Is.True, "플레이어 자동 공격이 찾는 IDamageable");
                var collider = orb.GetComponent<Collider2D>();
                Assert.That(collider, Is.Not.Null, "자동 공격은 콜라이더를 찾는다");
                Assert.That(collider.isTrigger, Is.True);
            }
        }

        // ---- (g) 소환 수·위치 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Summon_SpawnsThreeOrbsAroundTheBoss_Standing_NoRingYet()
        {
            CreatePlayer(new Vector2(40f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.6f);
            yield return WaitUntil(() => Live(boss) == 3, 3f, "소환 단계에서 구체 3개");

            Assert.That(Step(boss), Is.EqualTo("Idle"), "소환 중에는 아직 시간이 흐르지 않는다");
            Assert.That(Get(boss.Module, "SummonedCount"), Is.EqualTo(3));
            Assert.That(ActiveTelegraphCount(), Is.Zero, "폭발 예고는 마지막 구간에만");
            var positions = OrbPositions();
            foreach (var position in positions)
            {
                Assert.That(Vector2.Distance(position, boss.Object.transform.position), Is.InRange(2.9f, 4.1f), "보스 주변 반지름 3~4");
            }

            yield return new WaitForSeconds(0.2f);
            Assert.That(OrbPositions(), Is.EqualTo(positions), "소환 중에는 구체가 움직이지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Orbs_MoveTowardThePlayer_SlowerThanThePlayer()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 4f, 1f);
            yield return WaitUntil(() => Step(boss) == "Chase" && Live(boss) == 3, 3f, "추격 시작");
            var start = OrbPositions();
            var target = (Vector2)player.transform.position;
            float startDistance = start.Min(p => Vector2.Distance(p, target));
            yield return new WaitForSeconds(0.6f);
            var now = OrbPositions();
            StopTicking(boss);

            Assert.That(now.Length, Is.EqualTo(3));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(Vector2.Distance(now[i], target), Is.LessThan(Vector2.Distance(start[i], target) - 0.4f), "플레이어(+x) 쪽으로 이동");
                Assert.That(Vector2.Distance(now[i], start[i]), Is.LessThan(5f * 0.6f), "플레이어 이속(5)보다 느리다");
            }

            Assert.That(startDistance, Is.GreaterThan(30f));
        }

        // ---- 파괴 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator DestroyingAllOrbs_InTime_NoExplosionNoDamageNoKillCountDropCorpse_PatternEndsEarly()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 8f, 1f, speedRatio: 20f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
            yield return WaitUntil(() => Step(boss) == "Chase" && Live(boss) == 3, 3f, "추격 시작");
            var corpsesBefore = Object.FindObjectsByType<EnemyCorpse>(FindObjectsSortMode.None).Length;
            var dropsBefore = DropComponentCount();
            var system = player.GetComponents<Component>().First(c => c.GetType().Name == "PossessionSystem");
            Assert.That(system.GetType().GetMethod("FindNearestCorpse").Invoke(system, null), Is.Null, "구체는 빙의 후보가 아니다");

            foreach (var orb in Orbs())
            {
                Assert.That(AsDamageable(orb).IsAlive, Is.True);
                Assert.That(AsDamageable(orb).TryTakeDamage(new DamageInfo(100000f)), Is.True, "플레이어 공격으로 파괴할 수 있다");
            }

            yield return WaitUntil(() => boss.Finished.Count == 1, 3f, "구체를 다 부수면 8초를 기다리지 않고 끝난다");

            Assert.That(Exploded(boss), Is.Zero, "파괴되면 폭발하지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "폭발 피해가 없다");
            Assert.That(deathEvents, Is.Zero, "EnemyDeathEvents(처치 수 집계 경로)가 발생하지 않는다");
            Assert.That(Object.FindObjectsByType<EnemyCorpse>(FindObjectsSortMode.None).Length, Is.EqualTo(corpsesBefore), "시체가 늘지 않는다");
            Assert.That(DropComponentCount(), Is.EqualTo(dropsBefore), "드롭 컴포넌트가 늘지 않는다");
            Assert.That(system.GetType().GetMethod("FindNearestCorpse").Invoke(system, null), Is.Null, "파괴한 자리에도 빙의 대상이 생기지 않는다");
            Assert.That(Orbs().Length, Is.Zero);
            Assert.That(ActiveTelegraphCount(), Is.Zero);
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.SoulBomb }));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator DestroyingOneOrb_DuringWarning_RemovesItsRing_OthersStillExplodeOnce()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 2.0f, 1.5f, speedRatio: 20f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);
            yield return WaitUntil(() => Step(boss) == "Warning" && ActiveTelegraphCount() == 3, 4f, "폭발 예고 3개");

            Assert.That(AsDamageable(Orbs()[0]).TryTakeDamage(new DamageInfo(100000f)), Is.True);
            yield return null;
            yield return null;
            Assert.That(ActiveTelegraphCount(), Is.EqualTo(2), "파괴된 구체의 예고 링도 사라진다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            Assert.That(Exploded(boss), Is.EqualTo(2), "남은 구체만 폭발");
            Assert.That(before - PlayerHp(), Is.EqualTo(ScaledDamage(boss, 1.2f) * 2f).Within(0.01f));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator PlayerAutoAttack_CanTargetAndDestroyAnOrb_WithoutKillCountOrDrop()
        {
            CreatePlayer(new Vector2(3f, 0f), autoAttack: true);
            // 기사 자동 공격은 바라보는 방향 부채꼴이다(#520). 구체는 왼쪽(보스 쪽)에서 오므로 플레이어가 서쪽(W, 인덱스 2)을 보게 한다.
            var movement = player.GetComponent(FindType("SoulShift.Player.PlayerMovement"));
            movement.GetType().GetMethod("FaceDirection", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                .Invoke(movement, new object[] { 2 });
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 20f, 1f, count: 1, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Chase" && Live(boss) == 1, 3f, "추격 시작");

            yield return WaitUntil(() => Live(boss) == 0, 15f, "플레이어 자동 공격이 구체를 부순다(표적이 된다)");
            Assert.That(deathEvents, Is.Zero, "처치 수 이벤트 없음");
            Assert.That(Exploded(boss), Is.Zero);
            StopTicking(boss);
        }

        // ---- 폭발 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Fuse_RingInLastPart_OrbsStop_ThenExplodeOncePerOrb_ThenRemoved()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 2.0f, 1.0f, speedRatio: 20f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => Step(boss) == "Chase" && Live(boss) == 3, 3f, "추격 시작");
            Assert.That(ActiveTelegraphCount(), Is.Zero, "추격 중에는 폭발 예고가 없다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 전에는 피해가 없다");

            yield return WaitUntil(() => Step(boss) == "Warning", 3f, "마지막 구간 예고");
            Assert.That(ActiveTelegraphCount(), Is.EqualTo(3), "구체마다 폭발 예고 링");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 구간에는 피해가 없다(판정 구간 밖)");
            var frozen = OrbPositions();
            yield return new WaitForSeconds(0.2f);
            Assert.That(OrbPositions(), Is.EqualTo(frozen), "예고 중에는 구체가 제자리에 멈춘다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");

            Assert.That(Exploded(boss), Is.EqualTo(3), "구체당 폭발 1회");
            Assert.That(before - PlayerHp(), Is.EqualTo(ScaledDamage(boss, 1.2f) * 3f).Within(0.01f), "구체마다 피해 1회(공격력 × 1.2)");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.SoulBomb }), "예고→종료 1회씩");
            Assert.That(Orbs().Length, Is.Zero, "폭발 뒤 구체가 사라진다");
            Assert.That(ActiveTelegraphCount(), Is.Zero, "끝나면 예고가 남지 않는다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(deathEvents, Is.Zero, "구체가 폭발해도 처치 이벤트는 없다");

            float after = PlayerHp();
            yield return new WaitForSeconds(0.5f);
            Assert.That(PlayerHp(), Is.EqualTo(after), "끝난 뒤 추가 피해가 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Explosion_FarFromThePlayer_DealsNoDamage_ButStillExplodesOnce()
        {
            CreatePlayer(new Vector2(40f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 1.2f, 0.5f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");

            Assert.That(Exploded(boss), Is.EqualTo(3));
            Assert.That(PlayerHp(), Is.EqualTo(before), "폭발 반경 밖이면 피해가 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ExplosionDamage_FollowsLifecycleDamageMultiplier_OncePerOrb()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 1.2f, 0.5f, count: 2, speedRatio: 20f);
            Assert.That(boss.Lifecycle.ApplyDifficulty(1f, 2f), Is.True);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");

            float expectedPerOrb = AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * 1.2f * 2f;
            Assert.That(ScaledDamage(boss, 1.2f), Is.EqualTo(expectedPerOrb).Within(0.01f), "DamageMultiplier 반영");
            Assert.That(before - PlayerHp(), Is.EqualTo(expectedPerOrb * 2f).Within(0.01f), "구체 2개 × 1회");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator SoulForm_TakesNoDamage_ButPatternStillRuns()
        {
            CreatePlayer(new Vector2(3f, 0f), bodyForm: false);
            var state = PlayerState();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 1.2f, 0.5f, speedRatio: 20f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");

            Assert.That(Exploded(boss), Is.EqualTo(3), "영혼 상태여도 폭발은 일어난다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
            Assert.That(Live(boss), Is.Zero);
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesOrbsAndFuseTimer_ThenResumes()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 3.0f, 1.0f);
            yield return WaitUntil(() => Step(boss) == "Chase" && Orbs().Length == 3 && Orbs()[0].transform.position.x != 0f, 4f, "추격 진행");

            Time.timeScale = 0f;
            yield return null;
            var frozen = OrbPositions();
            // 폭발 시한(3초)보다 길게 멈춰 둬도 폭발하지 않는다.
            yield return new WaitForSecondsRealtime(3.5f);

            Assert.That(Step(boss), Is.EqualTo("Chase"), "정지 중에는 폭발 타이머가 흐르지 않는다");
            Assert.That(OrbPositions(), Is.EqualTo(frozen), "정지 중에는 구체가 움직이지 않는다");
            Assert.That(Exploded(boss), Is.Zero);
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "재개 후 끝까지 진행");
            Assert.That(Exploded(boss), Is.EqualTo(3));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_DuringSummon_KeepsOrbsAndDoesNotStartTheFuse()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.5f, 1.0f, 0.5f);
            yield return WaitUntil(() => Live(boss) == 3, 3f, "구체 소환");

            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(1.0f);
            Assert.That(Step(boss), Is.EqualTo("Idle"), "소환 시간도 정지한다");
            Assert.That(Live(boss), Is.EqualTo(3));

            Time.timeScale = 1f;
            yield return WaitUntil(() => Step(boss) == "Chase", 3f, "재개 후 추격");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDeath_DuringChase_RemovesOrbsAndNeverExplodes()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 2.0f, 0.5f, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Chase" && Live(boss) == 3, 4f, "추격 중");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(Orbs().Length, Is.Zero, "보스가 죽으면 구체가 사라진다");
            Assert.That(ActiveTelegraphCount(), Is.Zero);
            yield return new WaitForSeconds(2.5f);
            Assert.That(Orbs().Length, Is.Zero, "죽은 보스는 구체를 다시 만들지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "죽은 뒤 폭발이 없다");
            Assert.That(Exploded(boss), Is.Zero);
            Assert.That(boss.Finished, Is.Empty);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDeath_DuringWarning_RemovesOrbsAndRings()
        {
            CreatePlayer(new Vector2(3f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 2.0f, 1.5f, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Warning" && ActiveTelegraphCount() == 3, 4f, "폭발 예고 중");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(Orbs().Length, Is.Zero);
            Assert.That(ActiveTelegraphCount(), Is.Zero, "예고 링이 남지 않는다");
            yield return new WaitForSeconds(2.0f);
            Assert.That(PlayerHp(), Is.EqualTo(before), "죽은 보스의 구체는 폭발하지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDeath_DuringSummon_RemovesOrbs()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 1.5f);
            yield return WaitUntil(() => Live(boss) == 3, 3f, "소환 중 구체");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(Orbs().Length, Is.Zero);
            yield return new WaitForSeconds(1.8f);
            Assert.That(Step(boss), Is.EqualTo("Idle"), "죽은 보스는 추격을 시작하지 않는다");
            Assert.That(Orbs().Length, Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator RunReset_AndGameOver_RemoveOrbsAndRings()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 3.0f, 2.0f, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Warning" && ActiveTelegraphCount() == 3, 4f, "폭발 예고 중");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(Orbs().Length, Is.Zero, "게임 오버에서 구체가 사라진다");
            Assert.That(ActiveTelegraphCount(), Is.Zero);

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(Orbs().Length, Is.Zero, "새 런에서도 구체가 없다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(Exploded(boss), Is.Zero, "취소된 구체는 폭발하지 않는다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator DisablingTheController_RemovesOrbsAndRings()
        {
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 3.0f, 2.0f, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Warning" && ActiveTelegraphCount() == 3, 4f, "폭발 예고 중");

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            Assert.That(Orbs().Length, Is.Zero);
            Assert.That(ActiveTelegraphCount(), Is.Zero);
        }

        // ---- 연출 그림(#505) ----

        private static GameObject[] Blasts() => TelegraphsNamed(BlastName).Where(t => t.activeInHierarchy).ToArray();

        // 구체는 6프레임 그림이고 표시 지름은 orbRadius x 2를 따르며(충돌체와 같은 크기), 프레임이 시간에 따라 바뀐다.
        [UnityTest, Timeout(30000)]
        public IEnumerator Art_Orbs_UseSixFrameSprites_DiameterFollowsOrbRadius_AndAnimate()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 3.0f, 1.0f);
            yield return WaitUntil(() => Live(boss) == 3, 3f, "구체 소환");

            float orbRadius = (float)Get(boss.Module, "orbRadius");
            var renderers = Orbs().Select(o => o.GetComponent<SpriteRenderer>()).ToArray();
            Assert.That(renderers.All(r => r.sprite != null && r.sprite.name.StartsWith("SoulBomb_Orb_v1_")), Is.True, "그림 프레임을 쓴다");
            Assert.That(renderers.All(r => r.color == Color.white), Is.True, "그림 원래 색");
            foreach (var r in renderers)
            {
                Assert.That(r.bounds.size.x, Is.EqualTo(orbRadius * 2f).Within(0.01f), "표시 지름 = orbRadius x 2");
                Assert.That(r.GetComponent<CircleCollider2D>().radius * r.transform.lossyScale.x, Is.EqualTo(orbRadius).Within(0.01f), "충돌체와 같은 크기");
            }

            var first = renderers[0].sprite;
            float until = Time.realtimeSinceStartup + 0.6f;
            while (renderers[0] != null && renderers[0].sprite == first && Time.realtimeSinceStartup < until) yield return null;
            Assert.That(renderers[0].sprite, Is.Not.EqualTo(first), "프레임이 바뀐다");
            StopTicking(boss);
        }

        // 폭발한 구체마다 그 자리에서 지름 4유닛 폭발 그림이 한 번 나오고 스스로 사라진다.
        [UnityTest, Timeout(30000)]
        public IEnumerator Art_Explosion_PlaysOncePerExplodedOrbAtItsPosition_Diameter4_ThenDisappears()
        {
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 2.0f, 1.0f, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Warning", 3f, "예고");
            Assert.That(Blasts().Length, Is.Zero, "폭발 전에는 폭발 그림이 없다");
            var frozen = OrbPositions();

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            var blasts = Blasts();
            Assert.That(blasts.Length, Is.EqualTo(3), "구체당 폭발 그림 1개");
            foreach (var position in frozen)
            {
                Assert.That(blasts.Any(b => Vector2.Distance(b.transform.position, position) < 0.05f), Is.True, "폭발한 구체 위치에서 재생");
            }

            Assert.That(blasts.All(b => Mathf.Abs(b.GetComponent<SpriteRenderer>().bounds.size.x - 4f) < 0.02f), Is.True, "지름 4유닛");
            Assert.That(blasts.All(b => b.GetComponent<SpriteRenderer>().sprite.name.StartsWith("SoulBomb_Blast_v1_")), Is.True);

            yield return WaitUntil(() => Blasts().Length == 0, 3f, "폭발 그림이 한 번 재생된 뒤 사라짐");
        }

        // 공격으로 파괴된 구체는 폭발 그림을 만들지 않는다(남은 구체만 폭발).
        [UnityTest, Timeout(30000)]
        public IEnumerator Art_DestroyedOrb_ShowsNoBlast_OthersDo()
        {
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 2.0f, 1.0f, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Warning" && ActiveTelegraphCount() == 3, 3f, "예고");

            Assert.That(AsDamageable(Orbs()[0]).TryTakeDamage(new DamageInfo(100000f)), Is.True);
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");

            Assert.That(Exploded(boss), Is.EqualTo(2));
            Assert.That(Blasts().Length, Is.EqualTo(2), "파괴된 구체는 폭발 그림이 없다");
        }

        // 치명 피해로 게임 오버 정리가 동기로 끝난 뒤에는 폭발 그림을 새로 만들지 않는다(리뷰 회귀 시험).
        [UnityTest, Timeout(30000)]
        public IEnumerator Review_LethalExplosion_DoesNotRecreateBlastAfterGameOverCleanup()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 3.0f, 2.0f, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Warning" && ActiveTelegraphCount() == 3, 4f, "폭발 예고 중");

            // 예고 중 HP=1로 만들고 첫 구체 위로 이동한다. 구체는 예고 중 제자리에 멈춰 있다.
            var state = PlayerState();
            state.GetType().GetProperty("CurrentHp").SetValue(state, 1f);
            player.transform.position = Orbs()[0].transform.position;

            // #620 이후 HP 0은 영혼 복귀다. 게임 오버 정리 시험을 유지하려고 영혼이 된 뒤 영혼 시간을 바로 만료시킨다(부활권 없음).
            yield return WaitUntil(() => state.GetType().GetProperty("Form").GetValue(state).ToString() == "Soul", 5f, "치명 폭발·영혼 복귀");
            state.GetType().GetField("soulTimeRemaining", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(state, 0.05f);
            yield return WaitUntil(() => !(bool)flowType.GetProperty("IsPlaying").GetValue(flow), 5f, "영혼 시간 만료·게임 오버");
            yield return null;

            Assert.That(Blasts().Length, Is.Zero, "게임 오버 정리 뒤에 폭발 그림이 새로 생기지 않는다");
            Assert.That(Orbs().Length, Is.Zero);
        }

        // 모두 파괴하면 폭발 그림이 하나도 나오지 않는다.
        [UnityTest, Timeout(30000)]
        public IEnumerator Art_AllOrbsDestroyed_ShowsNoBlast()
        {
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 8f, 1f, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Chase" && Live(boss) == 3, 3f, "추격");

            foreach (var orb in Orbs()) Assert.That(AsDamageable(orb).TryTakeDamage(new DamageInfo(100000f)), Is.True);
            yield return WaitUntil(() => boss.Finished.Count == 1, 3f, "패턴 종료");
            yield return new WaitForSeconds(0.2f);
            Assert.That(Blasts().Length, Is.Zero);
        }

        // 폭발 그림이 재생되는 동안 보스(컨트롤러)가 꺼지면 그림이 바로 지워진다. 사망·게임 오버·새 런은 같은 Cancel 경로(ClearVisuals·OnGameStateChanged)다.
        [UnityTest, Timeout(30000)]
        public IEnumerator Art_BlastIsRemoved_WhenControllerDisabledDuringPlayback()
        {
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 2.0f, 1.0f, speedRatio: 20f);
            yield return WaitUntil(() => Step(boss) == "Warning", 3f, "예고");
            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "패턴 종료");
            Assert.That(Blasts().Length, Is.EqualTo(3), "재생 중");

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;
            Assert.That(Blasts().Length, Is.Zero, "컨트롤러가 꺼지면 폭발 그림도 지워진다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Art_BlastIsRemoved_WhenBossDiesDuringPlayback()
        {
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 2.0f, 1.0f, speedRatio: 20f);
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");
            Assert.That(Blasts().Length, Is.EqualTo(3), "재생 중");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            Assert.That(Blasts().Length, Is.Zero, "보스가 죽으면 폭발 그림도 지워진다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Art_BlastIsRemoved_OnGameOverDuringPlayback()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(3f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.2f, 0.3f, 2.0f, 1.0f, speedRatio: 20f);
            yield return WaitUntil(() => boss.Finished.Count == 1, 5f, "패턴 종료");
            Assert.That(Blasts().Length, Is.EqualTo(3), "재생 중");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(Blasts().Length, Is.Zero, "게임 오버에서 폭발 그림이 지워진다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator WhileEntrancePlays_NoOrbsAppear_ThenSummonAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyBomb, 0.1f, 0.3f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.5f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(Orbs().Length, Is.Zero, "등장 연출 중에는 구체가 없다");

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => Live(boss) == 3, 3f, "연출이 끝나면 구체가 나온다");
            StopTicking(boss);
        }

        // ---- 기존 패턴과 함께 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator InAFullOrder_SoulBombRunsBetweenOtherPatterns_AndLeavesNothingBehind()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.Radial, BossPatternKind.SoulBomb, BossPatternKind.Radial },
                0.1f, 0.3f, 1.0f, 0.5f);
            yield return WaitUntil(() => boss.Finished.Count(k => k == BossPatternKind.SoulBomb) >= 1 && boss.Started.Count >= 3, 20f, "영혼 폭탄이 순서대로 지나간다");
            StopTicking(boss);

            Assert.That(boss.Started.Take(3), Is.EqualTo(new[] { BossPatternKind.Radial, BossPatternKind.SoulBomb, BossPatternKind.Radial }));
            Assert.That(Orbs().Length, Is.Zero);
        }
    }
}
#endif
