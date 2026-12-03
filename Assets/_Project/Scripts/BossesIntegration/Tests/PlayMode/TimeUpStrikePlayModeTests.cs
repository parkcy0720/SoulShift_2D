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
    /// 시간 종료 연출(#686): 영혼 사냥꾼(최종 보스)이 플레이어 옆으로 워프해 일격으로 처치한다.
    /// 실제 Boss_Final·Boss_Mid2 프리팹과 Player 프리팹, 실제 GameFlow·BossDirector로 확인한다.
    /// TimeUpStrikeSequence·GameFlow 등은 Assembly-CSharp에 있어 리플렉션으로 읽고 쓴다. 시간은 짧게 줄인 값으로 돌린다.
    /// </summary>
    public sealed class TimeUpStrikePlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const string FinalDefinition = "Assets/_Project/Data/Bosses/Boss_Final.asset";
        private const string Mid2Definition = "Assets/_Project/Data/Bosses/Boss_Mid2.asset";

        private readonly List<Object> created = new List<Object>();
        private readonly List<string> events = new List<string>();
        private GameObject player;
        private Component flow;
        private Component director;
        private Component sequence;
        private GameObject boss;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            events.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            if (sequence != null) Object.DestroyImmediate(sequence.gameObject);
            foreach (var actor in Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)) Object.DestroyImmediate(actor.gameObject);
            foreach (var go in created) if (go != null) Object.DestroyImmediate(go);
            created.Clear();
            if (player != null) Object.DestroyImmediate(player);
            player = null;
            sequence = null;
            director = null;
            flow = null;
            boss = null;
        }

        // ---- 도우미 ----

        private static Type CoreType(string name)
        {
            var type = Type.GetType($"{name}, Assembly-CSharp");
            Assert.That(type, Is.Not.Null, name);
            return type;
        }

        private static void Set(object target, string field, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var info = type.GetField(field, Any | BindingFlags.DeclaredOnly);
                if (info != null)
                {
                    info.SetValue(target, value);
                    return;
                }
            }

            Assert.Fail($"{target.GetType().Name}.{field} 필드가 없다.");
        }

        private static object Get(object target, string member)
        {
            var type = target.GetType();
            var property = type.GetProperty(member, Any);
            if (property != null) return property.GetValue(target);
            var field = type.GetField(member, Any);
            Assert.That(field, Is.Not.Null, member);
            return field.GetValue(target);
        }

        private static object Call(object target, string method, params object[] args)
        {
            var info = target.GetType().GetMethod(method, Any, null, args.Select(a => a.GetType()).ToArray(), null);
            Assert.That(info, Is.Not.Null, method);
            return info.Invoke(target, args);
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

        private GameObject Inactive(string name)
        {
            var go = new GameObject(name + " (test)");
            go.SetActive(false);
            created.Add(go);
            return go;
        }

        private Component PlayerState() => player.GetComponents<Component>().First(c => c.GetType().Name == "PlayerStateController");

        private bool PlayerGameOverRequested() => (bool)Get(PlayerState(), "IsGameOverRequested");

        private float PlayerHp() => (float)Get(PlayerState(), "CurrentHp");

        private void CreatePlayer(bool bodyForm = true)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab");
            player = Object.Instantiate(prefab, new Vector3(0f, 0f, 0f), Quaternion.identity);
            if (bodyForm)
            {
                var body = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
                var state = PlayerState();
                Assert.That(state.GetType().GetMethod("EnterBody").Invoke(state, new object[] { body }), Is.EqualTo(true));
            }
        }

        /// <summary>GameFlow·RunClock·BossDirector를 만들고 정의 하나를 일찍 등장시킨 뒤 PLAY로 보낸다. 보스가 등장해 등장 연출이 끝날 때까지 기다린다.</summary>
        private IEnumerator BuildRun(string definitionPath, int spawnIndexTime, bool bodyForm = true)
        {
            CreatePlayer(bodyForm);

            var flowObject = Inactive("GameFlow");
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            Set(flow, "logTransitions", false);
            flowObject.SetActive(true);

            var clockObject = Inactive("RunClock");
            var clock = clockObject.AddComponent(CoreType("SoulShift.Core.RunClock"));
            Set(clock, "gameFlow", flow);
            Set(clock, "bossTimes", new[] { 0.1f, 0.15f, 0.2f }); // 앞 번호는 정의가 없어 무시되고, 지정한 번호의 보스만 나온다.
            clockObject.SetActive(true);

            var definition = AssetDatabase.LoadAssetAtPath<BossDefinition>(definitionPath);
            var directorObject = Inactive("BossDirector");
            director = directorObject.AddComponent(CoreType("SoulShift.Bosses.BossDirector"));
            Set(director, "gameFlow", flow);
            Set(director, "runClock", clock);
            Set(director, "bosses", new[] { definition });
            directorObject.SetActive(true);

            Assert.That(Call(flow, "StartGame"), Is.EqualTo(true));
            yield return WaitUntil(() => (int)Get(director, "AliveCount") >= 1, 5f, "보스 등장");
            boss = Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)
                .First(l => l.Definition != null && l.Definition == definition.Enemy).gameObject;
            // 등장 연출(포탈·무적)은 건너뛴다. 시간 종료 연출은 전투 중에만 시작한다.
            var entrance = boss.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == "BossEntrance");
            if (entrance != null && (bool)Get(entrance, "IsPlaying")) Call(entrance, "Skip");
            yield return null;
        }

        private void CreateSequence(float telegraph = 0.2f, float windup = 0.15f, float hold = 0.1f)
        {
            var go = new GameObject("TimeUpStrikeSequence (test)");
            created.Add(go);
            sequence = go.AddComponent(CoreType("SoulShift.Integration.TimeUpStrikeSequence"));
            Set(sequence, "warpTelegraphSeconds", telegraph);
            Set(sequence, "strikeDelaySeconds", windup);
            Set(sequence, "completeHoldSeconds", hold);
            Set(sequence, "placementSeed", 7);
            foreach (var name in new[] { "Warped", "Struck", "Completed" })
            {
                var captured = name;
                sequence.GetType().GetEvent(name).AddEventHandler(sequence, (Action)(() => events.Add(captured)));
            }
        }

        private string Begin() => Call(sequence, "Begin").ToString();

        private string Step() => Get(sequence, "Step").ToString();

        private bool IsActive() => (bool)Get(sequence, "IsActive");

        private Component Controller() => boss.GetComponents<Component>().First(c => c.GetType().Name == "BossPatternController");

        private EnemyHealth BossHealth() => boss.GetComponent<EnemyLifecycle2D>().Health;

        // ---- 시험 ----

        [UnityTest, Timeout(60000)]
        public IEnumerator Hunter_Begin_WarpsNextToThePlayer_ThenStrikesAndKillsThePlayer()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence();
            Assert.That(PlayerHp(), Is.GreaterThan(0f));

            Assert.That(Begin(), Is.EqualTo("Started"));
            Assert.That(IsActive(), Is.True);
            Assert.That(Step(), Is.EqualTo("Telegraph"));
            Assert.That(BossHealth().IsInvulnerable, Is.True, "연출 내내 보스는 무적이다");

            yield return WaitUntil(() => events.Contains("Warped"), 5f, "워프");
            var distance = Vector2.Distance(boss.transform.position, player.transform.position);
            Assert.That(distance, Is.LessThan(4f), "워프한 보스는 플레이어 근처에 있다");
            Assert.That(distance, Is.GreaterThan(0.5f), "플레이어를 밀지 않도록 몸이 겹치지 않는다");
            Assert.That((bool)Get(sequence, "FoundDestination"), Is.True);
            Assert.That(PlayerGameOverRequested(), Is.False, "워프 순간에는 아직 일격 전이다");

            yield return WaitUntil(() => events.Contains("Completed"), 8f, "완료");
            Assert.That(events, Is.EqualTo(new[] { "Warped", "Struck", "Completed" }), "진행마다 한 번씩 순서대로");
            Assert.That(PlayerGameOverRequested(), Is.True, "일격이 플레이어를 죽인다");
            Assert.That(PlayerHp(), Is.EqualTo(0f));
            Assert.That(BossHealth().IsAlive, Is.True, "보스는 살아 있다");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Strike_KillsThePlayer_EvenWithShieldAndInvincibility()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence();
            var state = PlayerState();
            Call(state, "SetShielded", true);
            Call(state, "GrantInvincibility", 1000f);
            Assert.That((bool)Get(state, "IsInvincible"), Is.True);

            Assert.That(Begin(), Is.EqualTo("Started"));
            yield return WaitUntil(() => events.Contains("Struck"), 8f, "일격");

            Assert.That(PlayerGameOverRequested(), Is.True, "쉴드·무적을 우회한다");
            Assert.That(PlayerHp(), Is.EqualTo(0f));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Strike_AlsoKillsAPlayerInSoulForm()
        {
            yield return BuildRun(FinalDefinition, 2, bodyForm: false);
            CreateSequence();
            Assert.That(Get(PlayerState(), "Form").ToString(), Is.EqualTo("Soul"));

            Assert.That(Begin(), Is.EqualTo("Started"));
            yield return WaitUntil(() => events.Contains("Struck"), 8f, "일격");

            Assert.That(PlayerGameOverRequested(), Is.True, "영혼 상태도 사망 처리(게임 오버 요청)까지 간다");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Strike_DefeatsThroughTheGameFlow_ThenGameOver()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence();

            Assert.That(Begin(), Is.EqualTo("Started"));
            yield return WaitUntil(() => events.Contains("Struck"), 8f, "일격");
            Assert.That((bool)Get(flow, "IsDefeatPending") || Get(flow, "State").ToString() == "GameOver", Is.True, "사망 슬로우 뒤 게임 오버(#625 경로)");
            yield return WaitUntil(() => Get(flow, "State").ToString() == "GameOver", 5f, "게임 오버");
            Assert.That(events.Count(e => e == "Completed"), Is.EqualTo(1), "게임 오버로 정리돼도 Completed는 한 번");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator NonHunterBoss_DoesNothing()
        {
            yield return BuildRun(Mid2Definition, 1);
            CreateSequence();

            Assert.That(Begin(), Is.EqualTo("NoHunter"), "최종 보스(사냥꾼)가 아니면 동작하지 않는다");
            Assert.That(IsActive(), Is.False);
            Assert.That(BossHealth().IsInvulnerable, Is.False);
            yield return new WaitForSeconds(0.5f);
            Assert.That(events, Is.Empty);
            Assert.That(PlayerGameOverRequested(), Is.False);
            Assert.That(PlayerHp(), Is.GreaterThan(0f));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator NoBossAtAll_ReturnsNoHunter()
        {
            CreatePlayer();
            var flowObject = Inactive("GameFlow");
            flow = flowObject.AddComponent(CoreType("SoulShift.Core.GameFlow"));
            flowObject.SetActive(true);
            Call(flow, "StartGame");
            yield return null;
            CreateSequence();

            Assert.That(Begin(), Is.EqualTo("NoHunter"));
            Assert.That(IsActive(), Is.False);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Begin_WhileNotInARun_ReturnsNotInRun()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence();
            Call(flow, "Pause");
            Call(flow, "BackToStart");
            Assert.That(Get(flow, "State").ToString(), Is.EqualTo("Start"));

            Assert.That(Begin(), Is.EqualTo("NotInRun"));
            Assert.That(IsActive(), Is.False);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator DuplicateBegin_IsIgnored_AndEventsFireOnce()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence();

            Assert.That(Begin(), Is.EqualTo("Started"));
            Assert.That(Begin(), Is.EqualTo("AlreadyRunning"));
            yield return null;
            Assert.That(Begin(), Is.EqualTo("AlreadyRunning"));
            yield return WaitUntil(() => events.Contains("Completed"), 8f, "완료");
            Assert.That(Begin(), Is.EqualTo("AlreadyRunning"), "일격 뒤에도 정리되기 전에는 다시 시작하지 않는다");
            yield return new WaitForSecondsRealtime(0.3f);

            Assert.That(events, Is.EqualTo(new[] { "Warped", "Struck", "Completed" }));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Sequence_FreezesBossPatterns_AndTheBossStaysPut()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence(telegraph: 0.6f);
            var controller = Controller();
            var brain = boss.GetComponent<EnemyLifecycle2D>().Brain;
            yield return new WaitForSeconds(0.2f);

            Assert.That(Begin(), Is.EqualTo("Started"));
            Assert.That(brain.enabled, Is.False, "추적·접촉 공격(EnemyBrain2D)이 멈춘다");
            Assert.That(Get(controller, "Phase").ToString(), Is.EqualTo("Active"), "패턴 진행 중으로 보여 맵 변경이 시작하지 않는다");
            Assert.That((int)Get(controller, "ProjectileCount"), Is.Zero);
            Assert.That((bool)Get(controller, "HasTelegraph"), Is.False);
            var before = boss.transform.position;
            yield return new WaitForSeconds(0.3f);
            Assert.That(Step(), Is.EqualTo("Telegraph"));
            Assert.That(Vector2.Distance(boss.transform.position, before), Is.LessThan(0.05f), "예고 동안 보스는 움직이지 않는다");
            Assert.That((int)Get(controller, "ProjectileCount"), Is.Zero, "연출 중 새 패턴이 시작되지 않는다");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Sequence_SuspendsCollapseAndSoulTimer_AndCancelRestoresThem()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence(telegraph: 5f);
            var collapse = player.GetComponents<Component>().FirstOrDefault(c => c.GetType().Name == "CollapseSystem") as Behaviour;
            var state = PlayerState();
            Assert.That(collapse, Is.Not.Null);
            Assert.That(collapse.enabled, Is.True);
            Assert.That((bool)Get(state, "IsSoulTimerSuspended"), Is.False);

            Assert.That(Begin(), Is.EqualTo("Started"));
            Assert.That(collapse.enabled, Is.False, "연출 중 붕괴가 멈춘다");
            Assert.That((bool)Get(state, "IsSoulTimerSuspended"), Is.True, "영혼 제한 시간이 멈춘다");

            Call(sequence, "Cancel");
            Assert.That(collapse.enabled, Is.True);
            Assert.That((bool)Get(state, "IsSoulTimerSuspended"), Is.False);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Sequence_SuspendsNormalSpawning_AndCancelResumesIt()
        {
            yield return BuildRun(FinalDefinition, 2);
            var spawner = BuildSpawnDirector();
            CreateSequence(telegraph: 5f);
            Assert.That(spawner.enabled, Is.True);

            Assert.That(Begin(), Is.EqualTo("Started"));
            Assert.That(spawner.enabled, Is.False, "연출 중 일반 스폰이 멈춘다(웨이브는 스포너가 꺼지면 함께 멈춘다)");

            Call(sequence, "Cancel");
            Assert.That(spawner.enabled, Is.True);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Cancel_RestoresEverything_AndAllowsAFreshBegin()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence(telegraph: 5f);
            var controller = Controller();
            var brain = boss.GetComponent<EnemyLifecycle2D>().Brain;
            var renderers = boss.GetComponentsInChildren<SpriteRenderer>().Where(r => r.enabled).ToArray();
            var colliders = boss.GetComponentsInChildren<Collider2D>().Where(c => c.enabled).ToArray();
            Assert.That(BossHealth().IsInvulnerable, Is.False);

            Assert.That(Begin(), Is.EqualTo("Started"));
            yield return null;
            Assert.That(renderers.Any(r => !r.enabled), Is.True, "예고 동안 보스는 사라져 있다");
            Call(sequence, "Cancel");

            Assert.That(IsActive(), Is.False);
            Assert.That(Step(), Is.EqualTo("Idle"));
            Assert.That(BossHealth().IsInvulnerable, Is.False, "무적을 원복한다");
            Assert.That(renderers.All(r => r.enabled), Is.True, "숨긴 스프라이트를 되돌린다");
            Assert.That(colliders.All(c => c.enabled), Is.True, "숨긴 충돌체를 되돌린다");
            Assert.That(brain.enabled, Is.True, "추적을 재개한다");
            Assert.That(Get(controller, "Phase").ToString(), Is.Not.EqualTo("Active"), "패턴을 다시 시작할 수 있다");
            Assert.That(events, Is.Empty, "취소하면 이벤트가 오지 않는다");
            yield return new WaitForSeconds(0.4f);
            Assert.That(events, Is.Empty);
            Assert.That(PlayerGameOverRequested(), Is.False);

            Assert.That(Begin(), Is.EqualTo("Started"), "취소한 뒤 다시 시작할 수 있다");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator BackToTitle_CancelsAndRestoresTheBoss()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence(telegraph: 5f);
            Assert.That(Begin(), Is.EqualTo("Started"));
            yield return null;

            Call(flow, "Pause");
            Call(flow, "BackToStart");
            yield return null;

            Assert.That(IsActive(), Is.False);
            Assert.That(BossHealth().IsInvulnerable, Is.False);
            Assert.That(events, Is.Empty);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Pause_HoldsTheSequenceTime()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence(telegraph: 0.4f);
            Assert.That(Begin(), Is.EqualTo("Started"));
            yield return new WaitForSeconds(0.1f);

            Assert.That(Call(flow, "Pause"), Is.EqualTo(true));
            yield return new WaitForSecondsRealtime(0.8f);
            Assert.That(Step(), Is.EqualTo("Telegraph"), "일시정지 중에는 시간이 흐르지 않는다");
            Assert.That(events, Is.Empty);

            Assert.That(Call(flow, "Resume"), Is.EqualTo(true));
            yield return WaitUntil(() => events.Contains("Warped"), 5f, "재개 뒤 워프");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator BeginDuringPause_IsAccepted_AndRunsAfterResume()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence(telegraph: 0.2f);
            Call(flow, "Pause");

            Assert.That(Begin(), Is.EqualTo("Started"), "PAUSE 중에도 받아 둔다");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(events, Is.Empty, "정지 중에는 진행하지 않는다");

            Call(flow, "Resume");
            yield return WaitUntil(() => events.Contains("Completed"), 8f, "재개 뒤 완료");
            Assert.That(PlayerGameOverRequested(), Is.True);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator BossDeath_DuringTheSequence_CancelsIt()
        {
            yield return BuildRun(FinalDefinition, 2);
            CreateSequence(telegraph: 5f);
            Assert.That(Begin(), Is.EqualTo("Started"));
            yield return null;

            BossHealth().IsInvulnerable = false;
            boss.GetComponent<EnemyLifecycle2D>().ApplyDamage(1000000f);
            yield return null;
            yield return null;

            Assert.That(IsActive(), Is.False, "보스가 죽으면 연출을 이어 가지 않는다");
            Assert.That(events, Is.Empty);
            Assert.That(PlayerGameOverRequested(), Is.False);
        }

        // ---- 일반 스폰 ----

        private Behaviour BuildSpawnDirector()
        {
            var cameraObject = new GameObject("Main Camera (test)") { tag = "MainCamera" };
            created.Add(cameraObject);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 5f;

            var boundsObject = new GameObject("MapBounds (test)");
            created.Add(boundsObject);
            var bounds = boundsObject.AddComponent(CoreType("SoulShift.Core.MapBounds"));
            Call(bounds, "Configure", new Rect(-60f, -60f, 120f, 120f), new Rect(-50f, -50f, 100f, 100f));

            var settings = ScriptableObject.CreateInstance(CoreType("SoulShift.Core.SpawnSettings"));
            created.Add(settings);
            var weightType = CoreType("SoulShift.Core.SpawnSettings+EnemyWeight");
            var weight = Activator.CreateInstance(weightType);
            weightType.GetField("prefab").SetValue(weight, AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab"));
            var weights = Array.CreateInstance(weightType, 1);
            weights.SetValue(weight, 0);
            var phaseType = CoreType("SoulShift.Core.SpawnSettings+Phase");
            var phase = Activator.CreateInstance(phaseType);
            phaseType.GetField("startTime").SetValue(phase, 0f);
            phaseType.GetField("spawnInterval").SetValue(phase, 30f);
            phaseType.GetField("maxAlive").SetValue(phase, 1);
            phaseType.GetField("enemies").SetValue(phase, weights);
            var phases = Array.CreateInstance(phaseType, 1);
            phases.SetValue(phase, 0);
            Set(settings, "phases", phases);

            var clock = Object.FindFirstObjectByType(CoreType("SoulShift.Core.RunClock"));
            var spawnObject = Inactive("SpawnDirector");
            var spawn = spawnObject.AddComponent(CoreType("SoulShift.Core.SpawnDirector"));
            Set(spawn, "gameFlow", flow);
            Set(spawn, "runClock", clock);
            Set(spawn, "mapBounds", bounds);
            Set(spawn, "settings", settings);
            Set(spawn, "viewCamera", camera);
            spawnObject.SetActive(true);
            return (Behaviour)spawn;
        }
    }
}
#endif
