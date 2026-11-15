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
    /// 영혼 사냥꾼 영혼 흡수(#359, 제안, 팀 합의 대기)를 실제 Boss_Final·Player 프리팹으로 확인한다.
    /// 예고 → 끌림 + 피해 틱 → 종료 1회, 영혼은 끌리되 피해 없음, 육체↔영혼 전환, 정지·사망·새 런·등장 연출·구역 밖·기존 패턴 회귀.
    /// BossPatternController·BossSoulAbsorbPattern·Player·GameFlow는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다(BossChainChargePlayModeTests 형식).
    /// 접촉 근접 공격은 패턴 피해와 섞이지 않도록 꺼서 격리한다. 수치는 테스트용으로 줄여 쓴다.
    /// </summary>
    public sealed class BossSoulAbsorbPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string PatternTelegraphName = "BossPatternTelegraph";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private GameObject player;
        private Type flowType;
        private Component flow;

        private sealed class Boss
        {
            public GameObject Object;
            public EnemyLifecycle2D Lifecycle;
            public Component Controller;
            public Component Module;
            public readonly List<BossPatternKind> Started = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Activated = new List<BossPatternKind>();
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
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

        private static int ActiveTelegraphs() => TelegraphsNamed(PatternTelegraphName).Count(t => t.activeInHierarchy);

        private static bool HasPatternTelegraph() => ActiveTelegraphs() > 0;

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private Component PlayerEffects() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStatusEffects");

        private float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        private bool PlayerIsPulled() => (bool)PlayerEffects().GetType().GetProperty("IsPulled").GetValue(PlayerEffects());

        private GameObject CreatePlayer(Vector2 position, bool body)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            if (body) SwitchToBody();
            return player;
        }

        private void SwitchToBody()
        {
            var bodyData = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            var state = PlayerState();
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { bodyData }), Is.EqualTo(true));
            // 큰 피해로 게임 오버가 걸리지 않게 HP를 크게 잡고 감소량만 본다.
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
        }

        private void MovePlayer(Vector2 position)
        {
            var rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = position;
            player.transform.position = new Vector3(position.x, position.y, 0f);
        }

        private float DistanceToBoss(Boss boss) => Vector2.Distance(boss.Object.transform.position, player.transform.position);

        private Boss SpawnBoss(Vector2 position, Transform target, BossPatternKind[] order,
            float cooldown = 0.2f, float telegraph = 0.4f, float absorb = 1.5f, float tick = 0.3f, float recover = 0.2f)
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
                Module = Find(instance, "BossSoulAbsorbPattern")
            };
            Assert.That(boss.Controller, Is.Not.Null, "Boss_Final에 BossPatternController가 있어야 한다");
            Assert.That(boss.Module, Is.Not.Null, "Boss_Final에 BossSoulAbsorbPattern이 있어야 한다");
            Set(boss.Controller, "patternOrder", order);
            Set(boss.Controller, "cooldownSeconds", cooldown);
            Set(boss.Module, "telegraphSeconds", telegraph);
            Set(boss.Module, "absorbSeconds", absorb);
            Set(boss.Module, "tickIntervalSeconds", tick);
            Set(boss.Module, "recoverSeconds", recover);
            // 값은 Awake에서 모듈·스케줄러로 옮겨지므로 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            Action<BossPatternKind> started = kind => boss.Started.Add(kind);
            Action<BossPatternKind> activated = kind => boss.Activated.Add(kind);
            Action<BossPatternKind> finished = kind => boss.Finished.Add(kind);
            boss.Controller.GetType().GetEvent("PatternStarted").AddEventHandler(boss.Controller, started);
            boss.Controller.GetType().GetEvent("PatternActivated").AddEventHandler(boss.Controller, activated);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, finished);
            return boss;
        }

        private static readonly BossPatternKind[] AbsorbOnly = { BossPatternKind.SoulAbsorb };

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

        private static int Ticks(Boss boss) => (int)Get(boss.Module, "TicksFired");

        private static int DamageAttempts(Boss boss) => (int)Get(boss.Module, "DamageAttempts");

        private static bool ModulePulling(Boss boss) => (bool)Get(boss.Module, "IsPulling");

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

        private static float ExpectedTick(float multiplier = 0.25f) =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * multiplier;

        // ---- 구조 ----

        [Test]
        public void FinalBossPrefab_HasModule_OrderKeepsExistingPatternsFirst_AndSoulAbsorbIsInTheOrder()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BossPrefab);
            Assert.That(Find(prefab, "BossSoulAbsorbPattern"), Is.Not.Null);

            var order = ((BossPatternKind[])Get(Find(prefab, "BossPatternController"), "patternOrder")).ToArray();
            Assert.That(order.Take(4), Is.EqualTo(new[]
            {
                BossPatternKind.Charge, BossPatternKind.Radial, BossPatternKind.Shockwave, BossPatternKind.ChainCharge
            }), "기존 4패턴 순서는 그대로");
            Assert.That(order, Does.Contain(BossPatternKind.SoulAbsorb), "영혼 흡수가 순서에 들어 있다");
            Assert.That(order.Count(k => k == BossPatternKind.SoulAbsorb), Is.EqualTo(1));
            Assert.That(Get(Find(prefab, "BossSoulAbsorbPattern"), "zoneTelegraphPrefab"), Is.Not.Null, "구역 예고 프리팹 연결");
        }

        [Test]
        public void SoulAbsorbKindNumberIs101()
        {
            Assert.That((int)BossPatternKind.SoulAbsorb, Is.EqualTo(101));
        }

        [Test]
        public void MidBossAndNormalEnemyPrefabs_HaveNoAbsorbModule()
        {
            foreach (var path in new[]
                     {
                         "Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab", "Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab",
                         "Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab",
                     })
            {
                Assert.That(Find(AssetDatabase.LoadAssetAtPath<GameObject>(path), "BossSoulAbsorbPattern"), Is.Null, path);
            }
        }

        // ---- 예고 → 끌림 + 피해 틱 → 종료 1회 (육체) ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_Body_TelegraphThenPullAndDamageTicksThenFinishOnce()
        {
            CreatePlayer(new Vector2(4f, 0f), true);
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => HasPatternTelegraph(), 2f, "예고");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.SoulAbsorb }));
            Assert.That(boss.Activated, Is.Empty, "예고 중에는 실행 전");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 중에는 피해가 없다");
            Assert.That(PlayerIsPulled(), Is.False, "예고 중에는 끌지 않는다");
            Assert.That(Vector2.Distance(player.transform.position, new Vector2(4f, 0f)), Is.LessThan(0.05f), "예고 중 위치 불변");

            yield return WaitUntil(() => boss.Activated.Count == 1, 2f, "실행 시작");
            Assert.That(Step(boss), Is.EqualTo("Absorb"));
            Assert.That(ActiveTelegraphs(), Is.EqualTo(1), "흡수 중에는 구역 표시가 하나 있다(예고 슬롯은 지워지고 추가 예고로 대체)");
            float startDistance = DistanceToBoss(boss);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "흡수 종료");

            Assert.That(startDistance - DistanceToBoss(boss), Is.GreaterThan(0.5f), "끌려왔다");
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedTick() * 5f).Within(0.01f), "1.5초 / 0.3초 = 틱 5번, 틱마다 피해 한 번");
            Assert.That(Ticks(boss), Is.Zero, "마무리 뒤 상태는 초기화");
            Assert.That(boss.Started, Is.EqualTo(new[] { BossPatternKind.SoulAbsorb }), "예고→판정→종료 1회");
            Assert.That(boss.Activated, Is.EqualTo(new[] { BossPatternKind.SoulAbsorb }));
            Assert.That(HasPatternTelegraph(), Is.False, "끝나면 예고·구역 표시가 남지 않는다");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            yield return null;
            Assert.That(ModulePulling(boss), Is.False);
            Assert.That(PlayerIsPulled(), Is.False, "끝나면 끌림이 풀린다");
        }

        private sealed class DamageSink
        {
            public readonly List<GameObject> Sources = new List<GameObject>();

            public void On<T>(T result) => Sources.Add((GameObject)typeof(T).GetProperty("Source").GetValue(result));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_TickDamage_ReportsBossAsAttacker()
        {
            CreatePlayer(new Vector2(4f, 0f), true);
            var state = PlayerState();
            var evt = state.GetType().GetEvent("Damaged");
            var sink = new DamageSink();
            var resultType = evt.EventHandlerType.GetGenericArguments()[0];
            evt.AddEventHandler(state, Delegate.CreateDelegate(evt.EventHandlerType, sink, typeof(DamageSink).GetMethod("On").MakeGenericMethod(resultType)));
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "흡수 종료");
            StopTicking(boss);

            Assert.That(sink.Sources.Count, Is.GreaterThan(0), "틱 피해가 들어와야 한다");
            Assert.That(sink.Sources.All(s => s == boss.Object), Is.True, "Damaged.Source는 보스여야 한다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_Body_IsPulledTowardTheBossAndStopsNearTheStopDistance()
        {
            CreatePlayer(new Vector2(4f, 0f), true);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, absorb: 3f);
            Set(boss.Module, "pullSpeed", 4f);
            Set(boss.Module, "tickDamageMultiplier", 0f);

            yield return WaitUntil(() => Step(boss) == "Absorb", 3f, "흡수 시작");
            float first = DistanceToBoss(boss);
            yield return new WaitForSeconds(0.4f);
            float later = DistanceToBoss(boss);
            Assert.That(later, Is.LessThan(first - 0.3f), "보스 쪽으로 끌려온다");
            Assert.That(PlayerIsPulled(), Is.True, "끌리는 동안 수신 쪽이 끌림 상태다");

            yield return WaitUntil(() => Step(boss) != "Absorb", 6f, "흡수 종료");
            StopTicking(boss);
            Assert.That(DistanceToBoss(boss), Is.GreaterThan(0.8f), "몸체 안으로 파고들지 않는다(정지 거리 근처에서 멈춘다)");
        }

        // ---- 영혼: 끌리되 피해 없음 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_Soul_IsPulledButTakesNoDamage()
        {
            CreatePlayer(new Vector2(4f, 0f), false);
            var state = PlayerState();
            Assert.That(state.GetType().GetProperty("IsInvincible").GetValue(state), Is.EqualTo(true), "영혼 상태는 무적");
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly);
            Set(boss.Module, "pullSpeed", 4f);

            yield return WaitUntil(() => Step(boss) == "Absorb", 3f, "흡수 시작");
            float first = DistanceToBoss(boss);
            yield return new WaitForSeconds(0.5f);
            Assert.That(DistanceToBoss(boss), Is.LessThan(first - 0.3f), "영혼도 끌려온다(FR-P10 예외)");
            Assert.That(PlayerIsPulled(), Is.True);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "흡수 종료");
            StopTicking(boss);
            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
            Assert.That(DamageAttempts(boss), Is.Zero, "영혼에게는 피해 호출도 하지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_BodyToSoulSwitch_DuringAbsorb_KeepsPullingButStopsDamage()
        {
            CreatePlayer(new Vector2(4f, 0f), true);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, absorb: 3f, tick: 0.3f);
            Set(boss.Module, "pullSpeed", 1.5f);

            yield return WaitUntil(() => Ticks(boss) >= 1, 4f, "첫 피해 틱");
            float hpAfterFirst = PlayerHp();
            Assert.That(hpAfterFirst, Is.LessThan(100000f), "육체는 틱 피해를 받는다");

            var state = PlayerState();
            state.GetType().GetMethod("EnterSoul", Any).Invoke(state, Array.Empty<object>());
            yield return null;
            yield return null;
            Assert.That(state.GetType().GetProperty("Form").GetValue(state).ToString(), Is.EqualTo("Soul"));

            float hpAsSoul = PlayerHp(); // 영혼 전환 자체가 HP를 바꿀 수 있어 전환 뒤 값을 기준으로 삼는다.
            float distance = DistanceToBoss(boss);
            yield return new WaitForSeconds(0.5f);
            Assert.That(DistanceToBoss(boss), Is.LessThan(distance - 0.1f), "영혼으로 바뀐 뒤에도 구역 안이면 다시 끌린다(전환 때 끌림은 수신 쪽이 한 번 취소, 다음 물리 프레임에 다시 건다)");
            Assert.That(PlayerHp(), Is.GreaterThanOrEqualTo(hpAsSoul - 0.001f), "영혼이 된 뒤에는 더 이상 피해가 없다");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_SoulToBodyPossession_DuringAbsorb_DamageResumesOnlyAfterProtectionEnds()
        {
            CreatePlayer(new Vector2(4f, 0f), false);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, absorb: 3f, tick: 0.3f);
            Set(boss.Module, "pullSpeed", 1f);

            yield return WaitUntil(() => Step(boss) == "Absorb", 3f, "흡수 시작");
            yield return new WaitForSeconds(0.4f);

            SwitchToBody();
            float before = PlayerHp();
            yield return WaitUntil(() => PlayerHp() < before - 0.001f || Step(boss) != "Absorb", 4f, "육체가 되면 구역 안에서 다시 틱 피해");
            StopTicking(boss);
            Assert.That(PlayerHp(), Is.LessThan(before), "육체로 돌아오면 지속 피해를 받는다");
        }

        // ---- 구역 밖 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_PlayerOutsideZone_IsNotPulledAndNotDamaged()
        {
            CreatePlayer(new Vector2(30f, 0f), true);
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "흡수 종료");
            StopTicking(boss);
            Assert.That(PlayerHp(), Is.EqualTo(before), "구역 밖은 피해 없음");
            Assert.That(Vector2.Distance(player.transform.position, new Vector2(30f, 0f)), Is.LessThan(0.05f), "구역 밖은 끌리지 않는다");
            Assert.That(DamageAttempts(boss), Is.Zero, "구역 밖이면 피해 호출도 없다");
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_Pause_FreezesPullTicksAndTimer_ThenResumes()
        {
            CreatePlayer(new Vector2(4f, 0f), true);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, absorb: 2f, tick: 0.3f);
            Set(boss.Module, "pullSpeed", 1.5f);

            yield return WaitUntil(() => Ticks(boss) >= 1, 4f, "첫 틱");
            Time.timeScale = 0f;
            yield return null;
            yield return null;
            var frozenPlayer = player.transform.position;
            float frozenHp = PlayerHp();
            int frozenTicks = Ticks(boss);
            yield return new WaitForSecondsRealtime(0.8f);

            Assert.That(Step(boss), Is.EqualTo("Absorb"), "정지 중에는 단계가 넘어가지 않는다");
            Assert.That(Ticks(boss), Is.EqualTo(frozenTicks), "정지 중에는 틱이 없다");
            Assert.That(PlayerHp(), Is.EqualTo(frozenHp), "정지 중에는 피해가 없다");
            Assert.That(Vector2.Distance(player.transform.position, frozenPlayer), Is.LessThan(0.01f), "정지 중에는 끌리지 않는다");
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "재개 후 끝까지 진행");
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_Death_DuringAbsorb_RemovesTelegraphReleasesPullAndStopsDamage()
        {
            CreatePlayer(new Vector2(4f, 0f), true);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, absorb: 3f);
            var lifecycle = boss.Lifecycle;
            var module = boss.Module;
            Set(module, "pullSpeed", 1f);

            yield return WaitUntil(() => Ticks(boss) >= 1, 4f, "흡수 진행");
            Assert.That(PlayerIsPulled(), Is.True);
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "사망 시 구역 표시 제거");
            Assert.That(PlayerIsPulled(), Is.False, "사망 시 끌림 해제");
            float hp = PlayerHp();
            var position = player.transform.position;
            yield return new WaitForSeconds(0.8f);
            Assert.That(PlayerHp(), Is.EqualTo(hp), "죽은 보스는 더 이상 피해를 주지 않는다");
            Assert.That(Vector2.Distance(player.transform.position, position), Is.LessThan(0.05f), "죽은 보스는 더 이상 끌지 않는다");
            Assert.That(boss.Finished, Is.Empty, "죽은 보스는 패턴을 끝까지 실행하지 않는다");
            Assert.That(Get(module, "Step").ToString(), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_Death_DuringTelegraph_RemovesTelegraphAndNeverActivates()
        {
            CreatePlayer(new Vector2(4f, 0f), true);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, telegraph: 0.8f);

            yield return WaitUntil(() => HasPatternTelegraph(), 3f, "예고");
            Assert.That(boss.Lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "예고 중 사망 시 예고 제거");
            yield return new WaitForSeconds(1.2f);
            Assert.That(boss.Activated, Is.Empty);
            Assert.That(PlayerIsPulled(), Is.False);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_RunReset_CancelsPattern_AndRestartsCooldown()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(4f, 0f), true);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, absorb: 3f);
            Set(boss.Module, "pullSpeed", 1f);
            yield return WaitUntil(() => Ticks(boss) >= 1, 4f, "흡수 진행");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("BackToStart").Invoke(flow, null), Is.EqualTo(true));
            Assert.That(flowType.GetMethod("StartGame").Invoke(flow, null), Is.EqualTo(true));
            yield return null;

            Assert.That(Get(boss.Controller, "Phase").ToString(), Is.EqualTo("Cooldown"));
            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(ModulePulling(boss), Is.False);
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_GameOver_CancelsPullAndMarker_WithoutNewRun()
        {
            yield return CreateFlow();
            CreatePlayer(new Vector2(4f, 0f), true);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, absorb: 3f);
            Set(boss.Module, "pullSpeed", 1f);
            yield return WaitUntil(() => Ticks(boss) >= 1, 4f, "흡수 진행");

            Assert.That(flowType.GetMethod("GameOver").Invoke(flow, null), Is.EqualTo(true));
            yield return null;
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False, "게임 오버 시 구역 표시 제거");
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(ModulePulling(boss), Is.False);
            Assert.That(PlayerIsPulled(), Is.False);
            StopTicking(boss);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_DisablingTheBoss_ReleasesPullAndMarker()
        {
            CreatePlayer(new Vector2(4f, 0f), true);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, absorb: 3f);
            Set(boss.Module, "pullSpeed", 1f);
            yield return WaitUntil(() => Ticks(boss) >= 1, 4f, "흡수 진행");

            boss.Object.SetActive(false);
            yield return null;
            yield return null;

            Assert.That(HasPatternTelegraph(), Is.False);
            Assert.That(PlayerIsPulled(), Is.False);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_WhileEntrancePlays_DoesNotStart_ThenStartsAfterSkip()
        {
            CreatePlayer(new Vector2(4f, 0f), true);
            var boss = SpawnBoss(Vector2.zero, player.transform, AbsorbOnly, 0.1f, 0.1f);
            var entranceType = FindType("SoulShift.Integration.BossEntrance");
            var entrance = boss.Object.GetComponent(entranceType) ?? boss.Object.AddComponent(entranceType);
            Assert.That(entranceType.GetMethod("Begin").Invoke(entrance, new object[] { Vector2.right }), Is.EqualTo(true));

            float before = PlayerHp();
            yield return new WaitForSeconds(0.5f);
            Assert.That(boss.Started, Is.Empty, "등장 연출 중에는 패턴을 시작하지 않는다");
            Assert.That(PlayerIsPulled(), Is.False);
            Assert.That(PlayerHp(), Is.EqualTo(before));

            entranceType.GetMethod("Skip").Invoke(entrance, null);
            yield return WaitUntil(() => boss.Started.Count >= 1, 3f, "연출이 끝나면 패턴이 시작된다");
            StopTicking(boss);
        }

        // ---- 기존 패턴 회귀 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Absorb_AmongExistingPatterns_RunsInOrderWithoutDisturbingThem()
        {
            CreatePlayer(new Vector2(30f, 0f), true);
            var order = new[] { BossPatternKind.Radial, BossPatternKind.SoulAbsorb, BossPatternKind.Shockwave };
            var boss = SpawnBoss(Vector2.zero, player.transform, order, cooldown: 0.1f, telegraph: 0.2f, absorb: 0.6f, tick: 0.3f, recover: 0.1f);
            // 앞뒤 기본 패턴의 예고·실행 시간은 기본값이다. 한 바퀴 이상 돌 시간을 준다.
            yield return WaitUntil(() => boss.Finished.Count >= 3, 20f, "세 패턴 한 바퀴");
            StopTicking(boss);

            Assert.That(boss.Finished.Take(3), Is.EqualTo(order), "순서대로 한 번씩 끝난다");
            Assert.That(boss.Started.Take(3), Is.EqualTo(order));
        }
    }
}
#endif
