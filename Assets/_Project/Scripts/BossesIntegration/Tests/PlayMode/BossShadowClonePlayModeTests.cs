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
    /// 영혼 사냥꾼 분신 소환(#361, 제안, 팀 합의 대기)을 실제 Boss_Final·Player 프리팹으로 확인한다.
    /// BossPatternController·BossShadowClonePattern·BossShadowClone·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 시간은 짧게 줄인 값(쿨다운·예고·돌진)으로 돌린다. 접촉 근접 공격은 패턴 피해와 섞이지 않도록 꺼서 격리한다.
    /// </summary>
    public sealed class BossShadowClonePlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string PatternTelegraphName = "BossPatternTelegraph";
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
            foreach (var clone in Clones()) Object.Destroy(clone.gameObject);
            foreach (var leftover in TelegraphsNamed(PatternTelegraphName)) Object.Destroy(leftover);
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

        private static Component[] Clones() =>
            Object.FindObjectsByType(FindType("SoulShift.Integration.BossShadowClone"), FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Cast<Component>().Where(c => c != null && c.gameObject.activeInHierarchy).OrderBy(c => c.name).ToArray();

        private static int DropComponentCount() =>
            Object.FindObjectsByType(FindType("SoulShift.Mobs.MobDropOnDeath"), FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        private static IDamageable AsDamageable(Component clone) => (IDamageable)clone;

        private GameObject CreatePlayer(Vector2 position, bool bodyForm = true)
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

            return player;
        }

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        private Boss SpawnBoss(Vector2 position, Transform target, BossPatternKind[] order,
            float cooldown = 0.2f, float telegraph = 0.4f, float dash = 0.6f, int count = 2)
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
                Module = Find(instance, "BossShadowClonePattern")
            };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Final에 BossPatternController가 있어야 한다");
            Assert.That(boss.Module, Is.Not.Null, "Boss_Final에 BossShadowClonePattern이 있어야 한다");
            Set(boss.Controller, "patternOrder", order);
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Module, "cloneCount", count);
            Set(boss.Module, "telegraphSeconds", telegraph);
            Set(boss.Module, "dashSeconds", dash);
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

        private static int Live(Boss boss) => (int)Get(boss.Module, "LiveCloneCount");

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

        private static float ExpectedHitPerClone() =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * 0.5f;

        private static readonly BossPatternKind[] OnlyClone = { BossPatternKind.ShadowClone };

        // ---- 구조 ----

        [Test]
        public void FinalBossPrefab_HasModule_AndShadowCloneIsInTheOrder()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, "BossShadowClonePattern"), Is.Not.Null);

            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            Assert.That(order.Take(3), Is.EqualTo(new[] { BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave }),
                "기존 3패턴 순서는 그대로");
            Assert.That(order, Does.Contain(BossPatternKind.ShadowClone));
            Assert.That(order.Count(k => k == BossPatternKind.ShadowClone), Is.EqualTo(1), "한 번만 들어 있다");
        }

        [Test]
        public void MidBossAndNormalEnemyPrefabs_HaveNoCloneModule()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>(path), "BossShadowClonePattern"), Is.Null, path);
            }
        }

        [Test]
        public void Setup_IsIdempotent()
        {
            var root = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab));
            spawned.Add(root);
            var setup = FindType("SoulShift.IntegrationEditor.BossShadowClonePrefabSetup");
            var before = ((BossPatternKind[])Get(Find(root, "BossPatternController"), "patternOrder")).ToArray();

            setup.GetMethod("Apply").Invoke(null, new object[] { root });
            setup.GetMethod("Apply").Invoke(null, new object[] { root });

            Assert.That(root.GetComponents<Component>().Count(c => c != null && c.GetType().Name == "BossShadowClonePattern"), Is.EqualTo(1));
            Assert.That(((BossPatternKind[])Get(Find(root, "BossPatternController"), "patternOrder")).ToArray(), Is.EqualTo(before),
                "이미 들어 있으면 순서를 바꾸지 않는다");
        }

        // ---- 분신은 적 시스템에 등록되지 않는다 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Clone_HasNoEnemyKillDropCorpseOrPossessionComponents()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone);
            yield return WaitUntil(() => Live(boss) == 2, 3f, "분신 2기 소환");
            StopTicking(boss);

            foreach (var clone in Clones())
            {
                var names = clone.GetComponents<Component>().Select(c => c.GetType().Name).ToArray();
                Assert.That(names, Does.Not.Contain("EnemyHealth"), "처치 수 이벤트는 EnemyHealth에서만 나온다");
                Assert.That(names, Does.Not.Contain("EnemyLifecycle2D"));
                Assert.That(names, Does.Not.Contain("EnemyBrain2D"));
                Assert.That(names, Does.Not.Contain("EnemyCorpse"));
                Assert.That(names, Does.Not.Contain("MobDropOnDeath"));
                Assert.That(names, Does.Not.Contain("EnemyPossessableCorpseAdapter"));
                Assert.That(clone.GetComponents<MonoBehaviour>().Any(b => b.GetType().GetInterfaces().Any(i => i.Name == "IPossessableCorpse")),
                    Is.False, "빙의 대상(IPossessableCorpse)이 아니다");
            }
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator KillingAClone_AddsNoKillCountDeathEventCorpseOrDrop_AndCannotBePossessed()
        {
            CreatePlayer(new Vector2(1f, 1f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.2f, 1.5f);
            yield return WaitUntil(() => Live(boss) == 2, 3f, "분신 2기 소환");
            var corpsesBefore = Object.FindObjectsByType<EnemyCorpse>(FindObjectsSortMode.None).Length;
            var dropsBefore = DropComponentCount();
            var system = player.GetComponents<Component>().First(c => c.GetType().Name == "PossessionSystem");
            Assert.That(system.GetType().GetMethod("FindNearestCorpse").Invoke(system, null), Is.Null, "분신은 빙의 후보가 아니다");

            var victim = Clones()[0];
            Assert.That(AsDamageable(victim).IsAlive, Is.True);
            Assert.That(AsDamageable(victim).TryTakeDamage(new DamageInfo(100000f)), Is.True, "플레이어 공격으로 처치할 수 있다");
            yield return null;

            Assert.That(Live(boss), Is.EqualTo(1), "처치된 분신만 사라진다");
            Assert.That(deathEvents, Is.Zero, "EnemyDeathEvents(처치 수 집계 경로)가 발생하지 않는다");
            Assert.That(Object.FindObjectsByType<EnemyCorpse>(FindObjectsSortMode.None).Length, Is.EqualTo(corpsesBefore), "시체가 늘지 않는다");
            Assert.That(DropComponentCount(), Is.EqualTo(dropsBefore), "드롭 컴포넌트가 늘지 않는다");
            Assert.That(system.GetType().GetMethod("FindNearestCorpse").Invoke(system, null), Is.Null, "처치한 자리에도 빙의 대상이 생기지 않는다");
            StopTicking(boss);
        }

        // ---- 예고 → 판정 → 종료 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Telegraph_ThenClonesDash_DamageOncePerClone_ThenClonesRemoved()
        {
            CreatePlayer(new Vector2(1.5f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.2f, 0.4f, 1.0f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => Live(boss) == 2, 3f, "예고 단계에서 분신 2기 소환");
            Assert.That(Step(boss), Is.EqualTo("Idle"), "예고 중에는 돌진하지 않는다");
            Assert.That(ActiveTelegraphCount(), Is.EqualTo(2), "분신마다 돌진 예고");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 중에는 피해가 없다");
            var positions = Clones().Select(c => (Vector2)c.transform.position).ToArray();
            var bossAt = (Vector2)boss.Object.transform.position;
            Assert.That(Vector2.Distance(positions[0], bossAt), Is.EqualTo(2.5f).Within(0.05f), "보스에서 spawnDistance만큼");
            Assert.That(Vector2.Distance(positions[1], bossAt), Is.EqualTo(2.5f).Within(0.05f));
            Assert.That(((positions[0] + positions[1]) * 0.5f - bossAt).magnitude, Is.LessThan(0.05f), "보스를 사이에 두고 반대편(양옆)에 선다");

            yield return new WaitForSeconds(0.1f);
            Assert.That(Clones().Select(c => (Vector2)c.transform.position), Is.EqualTo(positions), "예고 중에는 분신이 움직이지 않는다");

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");


            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedHitPerClone() * 2f).Within(0.01f), "분신 하나에 피해 1회(공격력 × 0.5)");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.ShadowClone }), "예고→종료 1회씩");
            Assert.That(Live(boss), Is.Zero, "돌진이 끝나면 분신이 사라진다");
            Assert.That(Clones().Length, Is.Zero);
            Assert.That(ActiveTelegraphCount(), Is.Zero, "끝나면 예고가 남지 않는다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(deathEvents, Is.Zero, "분신이 사라져도 처치 이벤트는 없다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Clones_ActuallyMoveTowardThePlayerDuringTheDash()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.2f, 0.3f, 0.8f);
            yield return WaitUntil(() => Step(boss) == "Dash", 3f, "돌진 시작");
            var start = Clones().Select(c => (Vector2)c.transform.position).ToArray();
            yield return new WaitForSeconds(0.3f);
            var now = Clones().Select(c => (Vector2)c.transform.position).ToArray();
            StopTicking(boss);

            Assert.That(now.Length, Is.EqualTo(2));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(now[i].x - start[i].x, Is.GreaterThan(0.5f), "플레이어(+x) 쪽으로 이동");
            }
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator SoulForm_TakesNoDamage_ButPatternStillRuns()
        {
            CreatePlayer(new Vector2(1.5f, 0f), bodyForm: false);
            var state = PlayerState();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");
            StopTicking(boss);

            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
            Assert.That(Live(boss), Is.Zero);
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesClonesAndSequence_ThenResumes()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.2f, 0.3f, 0.8f);
            yield return WaitUntil(() => Step(boss) == "Dash" && Clones().Length == 2 && Clones()[0].transform.position.x > 0.3f, 4f, "돌진 진행");

            Time.timeScale = 0f;
            yield return null;
            var frozen = Clones().Select(c => (Vector2)c.transform.position).ToArray();
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(Step(boss), Is.EqualTo("Dash"), "정지 중에는 단계가 넘어가지 않는다");
            Assert.That(Clones().Select(c => (Vector2)c.transform.position), Is.EqualTo(frozen), "정지 중에는 분신이 움직이지 않는다");
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "재개 후 끝까지 진행");
            Assert.That(Live(boss), Is.Zero);
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_DuringTelegraph_KeepsClonesAndDoesNotStartDash()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.2f, 0.5f, 0.6f);
            yield return WaitUntil(() => Live(boss) == 2, 3f, "분신 소환");

            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(1.0f);
            Assert.That(Step(boss), Is.EqualTo("Idle"), "예고 시간도 정지한다");
            Assert.That(Live(boss), Is.EqualTo(2));
            Assert.That(ActiveTelegraphCount(), Is.EqualTo(2));

            Time.timeScale = 1f;
            yield return WaitUntil(() => Step(boss) == "Dash", 3f, "재개 후 돌진");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDeath_DuringDash_RemovesClonesAndTelegraphs()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.2f, 0.3f, 1.5f);
            yield return WaitUntil(() => Step(boss) == "Dash" && Live(boss) == 2, 4f, "돌진 중");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(Clones().Length, Is.Zero, "보스가 죽으면 분신이 사라진다");
            Assert.That(ActiveTelegraphCount(), Is.Zero);
            yield return new WaitForSeconds(1.0f);
            Assert.That(Clones().Length, Is.Zero, "죽은 보스는 분신을 다시 만들지 않는다");
            Assert.That(boss.Finished, Is.Empty);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDeath_DuringTelegraph_RemovesClonesAndTelegraphs()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.2f, 1.5f);
            yield return WaitUntil(() => Live(boss) == 2, 3f, "예고 중 분신 소환");

            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;

            Assert.That(Clones().Length, Is.Zero);
            Assert.That(ActiveTelegraphCount(), Is.Zero);
            yield return new WaitForSeconds(1.8f);
            Assert.That(Step(boss), Is.EqualTo("Idle"), "죽은 보스는 돌진을 시작하지 않는다");
            Assert.That(Clones().Length, Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator RunReset_AndGameOver_RemoveClones()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.2f, 0.3f, 1.5f);
            yield return WaitUntil(() => Step(boss) == "Dash" && Live(boss) == 2, 4f, "돌진 중");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            Assert.That(Clones().Length, Is.Zero, "게임 오버에서 분신이 사라진다");
            Assert.That(ActiveTelegraphCount(), Is.Zero);

            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(Clones().Length, Is.Zero, "새 런에서도 분신이 없다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator DisablingTheController_RemovesClones()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.2f, 1.5f);
            yield return WaitUntil(() => Live(boss) == 2, 3f, "분신 소환");

            ((Behaviour)boss.Controller).enabled = false;
            yield return null;

            Assert.That(Clones().Length, Is.Zero);
            Assert.That(ActiveTelegraphCount(), Is.Zero);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator WhileEntrancePlays_NoClonesAppear_ThenSummonAfterSkip()
        {
            CreatePlayer(new Vector2(40f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, OnlyClone, 0.1f, 0.3f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            yield return new WaitForSeconds(0.5f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(Clones().Length, Is.Zero, "등장 연출 중에는 분신이 없다");

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => Live(boss) == 2, 3f, "연출이 끝나면 분신이 나온다");
            StopTicking(boss);
        }

        // ---- 기존 패턴과 함께 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator InAFullOrder_CloneRunsBetweenOtherPatterns_AndLeavesNothingBehind()
        {
            CreatePlayer(new Vector2(1.5f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, new[] { BossPatternKind.Radial, BossPatternKind.ShadowClone, BossPatternKind.Radial });
            yield return WaitUntil(() => boss.Finished.Count(k => k == BossPatternKind.ShadowClone) >= 1 && boss.Started.Count >= 3, 15f, "분신 패턴이 순서대로 지나간다");
            StopTicking(boss);

            Assert.That(boss.Started.Take(3), Is.EqualTo(new[] { BossPatternKind.Radial, BossPatternKind.ShadowClone, BossPatternKind.Radial }));
            Assert.That(Clones().Length, Is.Zero);
        }
    }
}
#endif
