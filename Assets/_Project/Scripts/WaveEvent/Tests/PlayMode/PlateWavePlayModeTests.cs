#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.WaveEvent.Tests
{
    /// <summary>
    /// 감찰관 발판 웨이브(#683)를 실제 Main 씬(감찰관 맵·SpawnDirector·정규 웨이브)으로 확인한다.
    /// Main에는 PlateWaveController가 구워져 있다(#720, Tools/SoulShift/Main/Apply Plate Wave To Main). 시험은 그 컨트롤러를 그대로 쓰고 설정 값만 줄인다.
    /// 웨이브 길이·수량은 시험용으로 줄여 쓴다(기본값 5초·15마리는 EditMode에서 확인).
    /// </summary>
    public sealed class PlateWavePlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const float Duration = 0.6f;
        private const int Total = 6; // 6마리 / 0.6초
        // 발판 개수의 단일 출처는 InspectorPlateBoost.PlateCount(#789). 이 시험 어셈블리는 MapEffects를 참조하지 않아 반영으로 읽는다.
        private static readonly int PlateCount = (int)Type.GetType("SoulShift.MapEffects.InspectorPlateBoost, SoulShift.MapEffects", true).GetField("PlateCount").GetRawConstantValue();

        private Component flow, player, bounds, theme, runtime, director, plate, regular;
        private EnemyLifecycle2D boss;
        private PlateWaveSettings plateSettings;
        private WaveEventSettings baseSettings;
        private int plateStarted, plateEnded, regularStarted;
        private float cooldown = 0.5f;

        private static Type TypeOf(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static Component Find(string name) => (Component)Object.FindFirstObjectByType(TypeOf(name));
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Any)
            .Single(m => m.Name == name && m.GetParameters().Length == args.Length &&
                m.GetParameters().Select((p, i) => args[i] == null || p.ParameterType.IsInstanceOfType(args[i])).All(matches => matches))
            .Invoke(target, args);
        private static T Read<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static void Write(object target, string name, object value) => target.GetType().GetProperty(name).SetValue(target, value);
        private static void SetField(object target, string name, object value) => target.GetType().GetField(name, Any).SetValue(target, value);
        private Vector2[] Positions => Read<Vector2[]>(runtime, "PlatePositions");
        private void Advance(float seconds) => Call(runtime, "Advance", seconds);
        private bool PlateActive => Read<bool>(plate, "IsActive");

        private int WaveEnemies() => Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None)
            .Count(e => e.GetComponent(TypeOf("Core.WaveSpawnedEnemy")) != null);

        private void Subscribe(object target, string eventName, Action handler)
        {
            var evt = target.GetType().GetEvent(eventName);
            evt.AddEventHandler(target, handler);
        }

        private void Step(int index)
        {
            player.transform.position = Positions[index];
            Advance(.01f);
        }

        private IEnumerator Prepare(float cooldownSeconds = 0.5f, bool baked = false)
        {
            cooldown = cooldownSeconds;
            plateStarted = plateEnded = regularStarted = 0;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            flow = Find("Core.GameFlow"); player = Find("Player.PlayerStateController"); bounds = Find("Core.MapBounds");
            theme = Find("Core.BossMapThemeController"); runtime = Find("InspectorMap.InspectorObservationMap");
            regular = Find("Core.WaveEventController"); director = Find("Bosses.BossDirector");
            Assert.That(runtime, Is.Not.Null);
            Assert.That(regular, Is.Not.Null, "Main must contain the regular wave controller.");
            Call(flow, "StartGame");
            var story = Find("UI.Story.StoryGameplayController");
            if (story != null && Read<bool>(story, "IsShowing")) Call(story, "SkipCurrentStory");
            yield return null;
            ((Behaviour)Find("Player.CollapseSystem")).enabled = false;
            ((Behaviour)Find("Bosses.BossArrivalSequence")).enabled = false;
            Write(player, "IsDamageBlockedForTesting", true); Write(player, "IsSoulTimerSuspended", true);
            var body = UnityEditor.AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.That(Call(player, "EnterBody", body), Is.EqualTo(true));

            var adapter = Object.FindFirstObjectByType(TypeOf("Core.SpawnDirectorWaveSpawner"));
            Assert.That(adapter, Is.Not.Null, "Main must contain the wave spawner adapter.");
            plate = Find("Core.PlateWaveController");
            Assert.That(plate, Is.Not.Null, "Main must contain the baked PlateWaveController (#720).");
            Assert.That(Object.FindObjectsByType(TypeOf("Core.PlateWaveController"), FindObjectsSortMode.None).Length, Is.EqualTo(1));
            if (!baked)
            {
                // 시험용으로 웨이브 길이·수량만 줄인 설정으로 바꾼다(연결은 씬에 구운 그대로).
                baseSettings = WaveEventSettings.Create(Total / Duration, Duration, 12f, 14f, 8, 22.5f);
                plateSettings = PlateWaveSettings.Create(baseSettings, Duration, 1f, cooldown);
                SetField(plate, "settings", plateSettings);
            }

            Subscribe(plate, "PlateWaveStarted", () => plateStarted++);
            Subscribe(plate, "PlateWaveEnded", () => plateEnded++);
            Subscribe(regular, "WaveStarted", () => regularStarted++);

            Call(director, "OnBossTimeReached", 1);
            boss = Object.FindObjectsByType<EnemyLifecycle2D>(FindObjectsSortMode.None).First(a => a.Definition.Id == "boss.mid2");
            Call(boss.GetComponent(TypeOf("Integration.BossEntrance")), "Skip");
            Call(theme, "ShowTheme", 1, (Vector2)boss.transform.position, true);
            Advance(.001f);
            Assert.That(Positions.Length, Is.EqualTo(PlateCount));
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeout)
        {
            var end = Time.realtimeSinceStartup + timeout;
            while (!condition() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.Destroy(root);
            if (plateSettings != null) Object.DestroyImmediate(plateSettings);
            if (baseSettings != null) Object.DestroyImmediate(baseSettings);
            yield return null;
        }

        [UnityTest]
        public IEnumerator SteppingOnPlate_StartsWave_WithoutRegularWaveStarted_ThenEnds()
        {
            yield return Prepare();
            Assert.That(PlateActive, Is.False, "밟기 전에는 웨이브가 없다");
            Step(0);
            Assert.That(PlateActive, Is.True);
            Assert.That(plateStarted, Is.EqualTo(1));
            yield return WaitUntil(() => !PlateActive, 5f);
            Assert.That(PlateActive, Is.False, "시간이 지나면 끝난다");
            Assert.That(plateEnded, Is.EqualTo(1));
            Assert.That(Read<int>(plate, "SpawnedCount"), Is.EqualTo(Total));
            Assert.That(WaveEnemies(), Is.EqualTo(Total), "웨이브 적에는 표식이 붙는다");
            Assert.That(regularStarted, Is.Zero, "정규 WaveStarted(#714 경고)는 불리지 않는다");
            Assert.That(Read<bool>(regular, "IsActive"), Is.False);
        }

        [UnityTest]
        public IEnumerator BakedMain_PlateWaveController_Wired_StepStartsWave_NoRegularWaveStarted()
        {
            yield return Prepare(baked: true);
            foreach (var field in new[] { "gameFlow", "settings", "center", "spawnerBehaviour", "plateMap", "regularWave" })
                Assert.That(plate.GetType().GetField(field, Any).GetValue(plate), Is.Not.Null, field + " 연결(Main 직렬화)");
            Assert.That(plate.gameObject, Is.SameAs(((Component)Object.FindFirstObjectByType(TypeOf("Core.SpawnDirectorWaveSpawner"))).gameObject));

            Step(0);
            Assert.That(PlateActive, Is.True, "일반 Main에서 발판을 밟으면 웨이브가 발동한다");
            Assert.That(plateStarted, Is.EqualTo(1));
            Assert.That(regularStarted, Is.Zero, "정규 WaveStarted(#714 경고)는 불리지 않는다");
            Assert.That(Read<bool>(regular, "IsActive"), Is.False);
            yield return WaitUntil(() => WaveEnemies() >= 1, 3f);
            Assert.That(WaveEnemies(), Is.GreaterThanOrEqualTo(1));
            Assert.That(regularStarted, Is.Zero);
        }

        [UnityTest]
        public IEnumerator ExistingPlateBoost_StillTriples_AndRules()
        {
            yield return Prepare();
            Step(0);
            Assert.That(Read<float>(runtime, "BoostRemaining"), Is.EqualTo(5f));
            Assert.That(Read<float>(runtime, "SpeedMultiplier"), Is.EqualTo(3f));
            Assert.That(boss.Brain.MapMoveSpeedMultiplier, Is.EqualTo(3f));
            Assert.That(Read<int>(runtime, "PlateCount"), Is.EqualTo(PlateCount), "밟은 발판은 다른 자리에서 다시 생긴다");
        }

        [UnityTest]
        public IEnumerator SteppingAgainWhileActive_IsIgnored_AfterEndCooldownGatesRestart()
        {
            yield return Prepare(0.4f);
            Step(0);
            Assert.That(plateStarted, Is.EqualTo(1));
            yield return null;
            Step(1); // 진행 중 다른 발판: 무시(연장·재시작 없음)
            Assert.That(plateStarted, Is.EqualTo(1));
            yield return WaitUntil(() => !PlateActive, 5f);
            Assert.That(plateEnded, Is.EqualTo(1));
            Assert.That(Read<float>(plate, "CooldownRemaining"), Is.GreaterThan(0f));
            Step(2); // 쿨다운 중
            Assert.That(plateStarted, Is.EqualTo(1), "쿨다운 중에는 시작하지 않는다");
            yield return WaitUntil(() => Read<float>(plate, "CooldownRemaining") <= 0f, 5f);
            Step(3);
            Assert.That(plateStarted, Is.EqualTo(2), "쿨다운이 지나면 다시 발동한다");
        }

        [UnityTest]
        public IEnumerator RegularWaveActive_BlocksPlateWave()
        {
            yield return Prepare(0f);
            Assert.That((bool)regular.GetType().GetMethod("StartWave", Type.EmptyTypes).Invoke(regular, null), Is.True);
            Assert.That(Read<bool>(regular, "IsActive"), Is.True);
            Step(0);
            Assert.That(PlateActive, Is.False, "정규 웨이브 중에는 발판 웨이브를 시작하지 않는다");
            Assert.That(plateStarted, Is.Zero);
        }

        [UnityTest]
        public IEnumerator RegularWaveStartingDuringPlateWave_CancelsPlateWave()
        {
            yield return Prepare(0f);
            Step(0);
            Assert.That(PlateActive, Is.True);
            Assert.That((bool)regular.GetType().GetMethod("StartWave", Type.EmptyTypes).Invoke(regular, null), Is.True);
            yield return null; yield return null;
            Assert.That(PlateActive, Is.False, "동시에 웨이브는 최대 1개");
            Assert.That(plateEnded, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator PauseAndSpawnerOff_StopTimeAndSpawn_ThenResume()
        {
            yield return Prepare();
            Step(0);
            yield return WaitUntil(() => WaveEnemies() >= 1, 3f);
            Call(flow, "Pause");
            var before = WaveEnemies();
            yield return new WaitForSecondsRealtime(Duration + .3f);
            Assert.That(WaveEnemies(), Is.EqualTo(before), "일시정지 중에는 생성이 멈춘다");
            Assert.That(PlateActive, Is.True, "시간도 멈춘다");
            Call(flow, "Resume");

            var spawner = (Behaviour)Find("Core.SpawnDirector");
            spawner.enabled = false; // 보스 등장 연출이 일반 스포너를 꺼 두는 것과 같은 경로
            var mid = WaveEnemies();
            yield return new WaitForSecondsRealtime(Duration + .3f);
            Assert.That(WaveEnemies(), Is.EqualTo(mid), "보스 등장 연출 중에는 생성이 멈춘다");
            Assert.That(PlateActive, Is.True);
            spawner.enabled = true;
            yield return WaitUntil(() => !PlateActive, 5f);
            Assert.That(PlateActive, Is.False, "연출이 끝나면 남은 시간으로 이어서 끝난다");
        }

        [UnityTest]
        public IEnumerator RunReset_ClearsWaveAndCooldown()
        {
            yield return Prepare(30f);
            Step(0);
            Assert.That(PlateActive, Is.True);
            Call(flow, "GameOver");
            Call(flow, "BackToStart");
            Call(flow, "StartGame");
            yield return null;
            Assert.That(PlateActive, Is.False, "새 런에서는 진행 중 웨이브가 지워진다");
            Assert.That(Read<float>(plate, "CooldownRemaining"), Is.Zero, "쿨다운도 초기화된다");
        }

        [UnityTest]
        public IEnumerator OutsideInspectorFight_NoPlatesNoWave()
        {
            yield return Prepare();
            Call(runtime, "ResetMap"); // 감찰관 전투가 끝난 상태
            Assert.That(Read<int>(runtime, "PlateCount"), Is.Zero);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(PlateActive, Is.False);
            Assert.That(WaveEnemies(), Is.Zero);
            Assert.That(plateStarted, Is.Zero);
        }

        [UnityTest]
        public IEnumerator InspectorFightEnding_CancelsRunningWave()
        {
            yield return Prepare();
            Step(0);
            Assert.That(PlateActive, Is.True);
            Call(runtime, "ResetMap");
            yield return null; yield return null;
            Assert.That(PlateActive, Is.False);
            Assert.That(plateEnded, Is.EqualTo(1));
        }
    }
}
#endif
