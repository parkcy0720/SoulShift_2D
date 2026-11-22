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
    /// 철쇄 집행관 사슬 당기기(#350, 제안, 팀 합의 대기)를 실제 Boss_Final 프리팹에 모듈을 붙이고 Player 프리팹으로 확인한다.
    /// BossPatternController·BossChainPullPattern·Player는 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다.
    /// 중간 보스 프리팹에는 아직 붙이지 않으므로(351/352 브랜치와 겹치지 않게) 테스트가 모듈을 직접 더한다.
    /// 시간은 짧게 줄인 값으로 돌리고, 접촉 근접 공격은 패턴 피해와 섞이지 않게 꺼서 격리한다.
    /// </summary>
    public sealed class BossChainPullPlayModeTests
    {
        private const string BossPrefab = "Assets/_Project/Prefabs/Bosses/Boss_Final.prefab";
        private const string BossDefinitionPath = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string PatternTelegraphName = "BossPatternTelegraph";
        private const string ChainVisualName = "BossChainVisual";
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private readonly List<GameObject> spawned = new List<GameObject>();
        private GameObject player;

        private sealed class Boss
        {
            public GameObject Object;
            public Component Controller;
            public Component Module;
            public readonly List<BossPatternKind> Finished = new List<BossPatternKind>();
        }

        [SetUp]
        public void SetUp() => Time.timeScale = 1f;

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.Destroy(actor.gameObject);
            foreach (var leftover in ObjectsNamed(PatternTelegraphName).Concat(ObjectsNamed(ChainVisualName))) Object.Destroy(leftover);
            foreach (var go in spawned) if (go != null) Object.Destroy(go);
            spawned.Clear();
            if (player != null) Object.Destroy(player);
            player = null;
        }

        // ---- 도우미 ----

        private static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(fullName)).First(t => t != null);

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

        private static GameObject[] ObjectsNamed(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == name).Select(t => t.gameObject).ToArray();

        private static bool HasActive(string name) => ObjectsNamed(name).Any(t => t.activeInHierarchy);

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private float PlayerHp() => (float)PlayerState().GetType().GetProperty("CurrentHp").GetValue(PlayerState());

        private bool PlayerPulled()
        {
            var receiver = player.GetComponentsInChildren<Component>(true).First(c => c.GetType().Name == "PlayerStatusEffects");
            return (bool)receiver.GetType().GetProperty("IsPulled").GetValue(receiver);
        }

        /// <summary>육체(전사) 상태의 플레이어. HP는 크게 잡아 피해량만 본다.</summary>
        private GameObject CreateBodyPlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            var state = PlayerState();
            Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            state.GetType().GetProperty("CurrentHp").SetValue(state, 100000f);
            return player;
        }

        /// <summary>영혼 상태의 플레이어(프리팹 기본값).</summary>
        private GameObject CreateSoulPlayer(Vector2 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, position, Quaternion.identity);
            return player;
        }

        private Boss SpawnBoss(Vector2 position, Transform target,
            float telegraph = 0.3f, float range = 6f, float throwSpeed = 30f, float retract = 0.2f, float pullMax = 1.5f)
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

            var moduleType = FindType("SoulShift.Integration.BossChainPullPattern");
            var boss = new Boss
            {
                Object = instance,
                Controller = instance.GetComponents<Component>().First(c => c.GetType().Name == "BossPatternController"),
                Module = instance.GetComponent(moduleType) ?? instance.AddComponent(moduleType)
            };
            Set(boss.Controller, "patternOrder", new[] { BossPatternKind.ChainPull });
            Set(boss.Controller, "cooldownSeconds", 0.2f);
            // 기존 기하·피해 회귀는 원래 시험 반경을 명시한다. v2 프리팹 기본값은 별도 시험한다.
            Set(boss.Module, "artRangeScale", 1f);
            Set(boss.Module, "telegraphSeconds", telegraph);
            Set(boss.Module, "chainRange", range);
            Set(boss.Module, "throwSpeed", throwSpeed);
            Set(boss.Module, "retractSeconds", retract);
            Set(boss.Module, "pullMaxSeconds", pullMax);
            // 값은 Awake에서 모듈·스케줄러로 옮겨지므로 바꾼 뒤 다시 만든다(첫 Update 전이라 아직 아무것도 시작하지 않았다).
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);

            Action<BossPatternKind> finished = kind => boss.Finished.Add(kind);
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

        private static float ExpectedHit(float multiplier) =>
            AssetDatabase.LoadAssetAtPath<BossDefinition>(BossDefinitionPath).Enemy.AttackDamage * multiplier;

        // ---- 구조 ----

        [Test]
        public void PatternKind_ChainPull_UsesTheReservedNumber200()
        {
            Assert.That((int)BossPatternKind.ChainPull, Is.EqualTo(200));
        }

        [Test]
        public void ChainPull_IsOnlyOnMid1Prefab_NotOnMid2OrFinal()
        {
            bool Has(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponents<Component>()
                .Any(c => c != null && c.GetType().Name == "BossChainPullPattern");

            Assert.That(Has("Assets/_Project/Prefabs/Bosses/Boss_Mid1.prefab"), Is.True, "집행관(Mid1)에는 붙어 있어야 한다");
            Assert.That(Has("Assets/_Project/Prefabs/Bosses/Boss_Mid2.prefab"), Is.False);
            Assert.That(Has("Assets/_Project/Prefabs/Bosses/Boss_Final.prefab"), Is.False);
        }

        // ---- 예고 → 던지기 → 맞으면 피해 1회 + 당김 → 회수 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator HitsBodyPlayer_DamagesOnce_AndPullsTowardTheBoss_ThenRetracts()
        {
            CreateBodyPlayer(new Vector2(5f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => HasActive(PatternTelegraphName), 2f, "예고");
            Assert.That(Step(boss), Is.EqualTo("Idle"), "예고 중에는 사슬을 던지지 않는다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 중에는 피해가 없다");
            Assert.That(HasActive(ChainVisualName), Is.False);

            yield return WaitUntil(() => Step(boss) == "Pulling", 2f, "사슬이 맞아 당기기 시작");
            Assert.That(HasActive(PatternTelegraphName), Is.False, "던지는 동안 예고는 사라진다");
            Assert.That(HasActive(ChainVisualName), Is.True, "사슬이 보인다");
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedHit(0.8f)).Within(0.01f), "맞은 순간 피해 1회(공격력 × 0.8)");
            Assert.That(PlayerPulled(), Is.True);

            float startX = player.transform.position.x;
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");

            Assert.That(player.transform.position.x, Is.LessThan(startX - 1.5f), "플레이어가 보스 쪽(-x)으로 끌려왔다");
            Assert.That(before - PlayerHp(), Is.EqualTo(ExpectedHit(0.8f)).Within(0.01f), "피해는 끝까지 1회뿐이다");
            Assert.That(PlayerPulled(), Is.False, "끝나면 끌어당김이 남지 않는다");
            Assert.That(HasActive(ChainVisualName), Is.False, "끝나면 사슬이 남지 않는다");
            Assert.That(HasActive(PatternTelegraphName), Is.False);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That((bool)Get(boss.Module, "DidPull"), Is.False, "상태가 초기화됐다");
        }

        /// <summary>PlayerStateController.Damaged 이벤트의 Source를 모은다. 결과 구조체 타입을 컴파일 시점에 몰라 제네릭 메서드로 연결한다.</summary>
        private sealed class SourceRecorder
        {
            public readonly List<GameObject> Sources = new List<GameObject>();

            public void On<T>(T result) => Sources.Add((GameObject)typeof(T).GetProperty("Source").GetValue(result));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ChainHit_PassesBossAsAttacker()
        {
            CreateBodyPlayer(new Vector2(5f, 0f));
            var recorder = new SourceRecorder();
            var state = PlayerState();
            var evt = state.GetType().GetEvent("Damaged");
            var resultType = evt.EventHandlerType.GetGenericArguments()[0];
            evt.AddEventHandler(state, Delegate.CreateDelegate(evt.EventHandlerType, recorder,
                typeof(SourceRecorder).GetMethod("On").MakeGenericMethod(resultType)));
            var boss = SpawnBoss(Vector2.zero, player.transform);

            yield return WaitUntil(() => recorder.Sources.Count > 0, 4f, "사슬 피해");

            Assert.That(recorder.Sources, Has.Count.EqualTo(1));
            Assert.That(recorder.Sources[0], Is.EqualTo(boss.Object), "사슬 피해의 공격자는 보스(#381 방어·감소·반사 필터용)");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PullStopsNearTheStopDistance_AndTheBossStaysPut()
        {
            CreateBodyPlayer(new Vector2(5f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Set(boss.Module, "pullStopDistance", 2f);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => Step(boss) == "Throw", 4f, "던지기 시작");
            var anchor = (Vector2)boss.Object.transform.position;
            yield return WaitUntil(() => boss.Finished.Count == 1, 8f, "패턴 종료");

            Assert.That(Vector2.Distance(boss.Object.transform.position, anchor), Is.LessThan(0.5f),
                "끌려온 플레이어에 밀려도 보스는 사슬을 쓰는 동안 제자리에 있다");
            float distance = Vector2.Distance(player.transform.position, boss.Object.transform.position);
            Assert.That(distance, Is.GreaterThan(1.2f), "보스 몸 안으로 끌려 들어가지 않는다");
            Assert.That(distance, Is.LessThan(3.2f), "멈춤 거리(2) 근처까지는 끌려온다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PlayerOutOfRange_ChainMisses_NoDamageNoPull_StillFinishes()
        {
            CreateBodyPlayer(new Vector2(30f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            var sawThrow = false;
            var end = Time.realtimeSinceStartup + 6f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                if (Step(boss) == "Throw" && HasActive(ChainVisualName)) sawThrow = true;
                Assert.That(PlayerPulled(), Is.False, "놓친 사슬은 끌어당기지 않는다");
                yield return null;
            }

            Assert.That(sawThrow, Is.True, "사슬을 던지는 동안 사슬이 보인다");
            Assert.That(PlayerHp(), Is.EqualTo(before), "사거리 밖이면 피해가 없다");
            Assert.That(HasActive(ChainVisualName), Is.False);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator SoulForm_PassesThroughTheChain_NoDamageNoPull()
        {
            CreateSoulPlayer(new Vector2(4f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            var end = Time.realtimeSinceStartup + 6f;
            while (boss.Finished.Count == 0)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "시간 초과");
                Assert.That(Step(boss), Is.Not.EqualTo("Pulling"), "영혼은 사슬에 맞지 않는다");
                yield return null;
            }

            Assert.That(PlayerHp(), Is.EqualTo(before), "영혼은 피해를 받지 않는다");
            Assert.That(PlayerPulled(), Is.False, "영혼은 사슬로 끌려오지 않는다(Chain은 육체만)");
            Assert.That(player.transform.position.x, Is.GreaterThan(3.5f), "영혼 위치는 그대로다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator InvinciblePossessionProtectedBody_IsNotHit()
        {
            CreateBodyPlayer(new Vector2(4f, 0f));
            var state = PlayerState();
            state.GetType().GetProperty("PossessionProtection", Any).SetValue(state, true);
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");

            Assert.That(PlayerHp(), Is.EqualTo(before), "빙의 연출 중 무적인 육체는 맞지 않는다");
            Assert.That(PlayerPulled(), Is.False);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator DirectionIsFixedAtTelegraphStart_PlayerWhoMovesAwayIsMissed()
        {
            CreateBodyPlayer(new Vector2(5f, 0f));
            float before = PlayerHp();
            var boss = SpawnBoss(Vector2.zero, player.transform, 0.5f);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => HasActive(PatternTelegraphName), 2f, "예고");
            // 예고 중에 플레이어가 반대편으로 비켜선다.
            var playerBody = player.GetComponent<Rigidbody2D>();
            if (playerBody != null) playerBody.position = new Vector2(0f, 5f);
            player.transform.position = new Vector3(0f, 5f, 0f);

            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "패턴 종료");

            Assert.That(PlayerHp(), Is.EqualTo(before), "예고 방향(+x)에서 벗어나면 맞지 않는다");
            Assert.That(PlayerPulled(), Is.False);
        }

        // ---- 정지·취소 ----

        [UnityTest, Timeout(30000)]
        public IEnumerator Pause_FreezesTheChainAndThePull_ThenResumes()
        {
            CreateBodyPlayer(new Vector2(5f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => Step(boss) == "Pulling", 4f, "당기기 시작");
            Time.timeScale = 0f;
            yield return null;
            var frozenAt = player.transform.position;
            yield return new WaitForSecondsRealtime(0.5f);

            Assert.That(Step(boss), Is.EqualTo("Pulling"), "정지 중에는 단계가 넘어가지 않는다");
            Assert.That(Vector2.Distance(player.transform.position, frozenAt), Is.LessThan(0.01f), "정지 중에는 끌려오지 않는다");
            Assert.That(boss.Finished, Is.Empty);

            Time.timeScale = 1f;
            yield return WaitUntil(() => boss.Finished.Count == 1, 6f, "재개 후 끝까지 진행");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator BossDeath_DuringPull_ReleasesThePlayerAndRemovesTheChain()
        {
            CreateBodyPlayer(new Vector2(5f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, pullMax: 5f);
            Set(boss.Module, "pullSpeed", 0.5f);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            var lifecycle = boss.Object.GetComponent<EnemyLifecycle2D>();

            yield return WaitUntil(() => Step(boss) == "Pulling", 4f, "당기기 시작");
            Assert.That(PlayerPulled(), Is.True);
            Assert.That(lifecycle.ApplyDamage(100000f), Is.True);
            yield return null;
            yield return null;

            Assert.That(PlayerPulled(), Is.False, "보스가 죽으면 끌어당김이 풀린다");
            Assert.That(HasActive(ChainVisualName), Is.False, "사슬이 남지 않는다");
            Assert.That(HasActive(PatternTelegraphName), Is.False);
            Assert.That(Step(boss), Is.EqualTo("Idle"));
            Assert.That(boss.Finished, Is.Empty, "죽은 보스는 패턴을 끝까지 실행하지 않는다");
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ControllerDisabled_DuringThrow_RemovesTheChain()
        {
            CreateBodyPlayer(new Vector2(30f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, range: 6f, throwSpeed: 2f);

            yield return WaitUntil(() => Step(boss) == "Throw" && HasActive(ChainVisualName), 3f, "던지는 중");
            ((Behaviour)boss.Controller).enabled = false;
            ((Behaviour)boss.Module).enabled = false;
            yield return null;

            Assert.That(HasActive(ChainVisualName), Is.False, "비활성이 되면 사슬이 남지 않는다");
            Assert.That(HasActive(PatternTelegraphName), Is.False);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator PlayerSwitchedToSoul_DuringPull_EndsThePullAndTheChainRetracts()
        {
            CreateBodyPlayer(new Vector2(5f, 0f));
            var boss = SpawnBoss(Vector2.zero, player.transform, pullMax: 5f);
            Set(boss.Module, "pullSpeed", 0.5f);
            boss.Controller.GetType().GetMethod("Awake", Any).Invoke(boss.Controller, null);
            Action<BossPatternKind> stop = _ => StopTicking(boss);
            boss.Controller.GetType().GetEvent("PatternFinished").AddEventHandler(boss.Controller, stop);

            yield return WaitUntil(() => Step(boss) == "Pulling", 4f, "당기기 시작");
            var state = PlayerState();
            var clear = player.GetComponentsInChildren<Component>(true).First(c => c.GetType().Name == "PlayerStatusEffects");
            clear.GetType().GetMethod("ClearAll").Invoke(clear, null);

            yield return WaitUntil(() => boss.Finished.Count == 1, 4f, "끌림이 풀리고 패턴 종료");
            Assert.That(PlayerPulled(), Is.False);
            Assert.That(HasActive(ChainVisualName), Is.False);
        }
    }
}
#endif
