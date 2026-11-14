#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Bosses.Tests
{
    /// <summary>
    /// #344: 영혼 60초 타이머는 보스 등장 연출(컷씬·필드 확장) 동안만 멈추고, 전투 중에는 흐르며,
    /// 중단·재시작·일시정지와 겹쳐도 정지가 남지 않는지 확인한다. 운영 코드는 바꾸지 않고 검증만 한다.
    /// 기본 정지·재개 단언은 BossArrivalSequencePlayModeTests가 이미 가진다. 여기서는 겹치지 않는 변형만 둔다.
    /// </summary>
    public sealed class BossArrivalSoulTimerPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Test/BossArrivalTest.unity";
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private Scene scene;
        private Component arrival;
        private Component flow;
        private Component player;

        [UnityTearDown]
        public IEnumerator Unload()
        {
            if (scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            // BossRewardGranter.Bootstrap이 씬 로드마다 만드는 Granter는 언로드로 지워지지 않아 직접 정리한다.
            foreach (var behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour != null && behaviour.GetType().Name == "BossRewardGranter") Object.DestroyImmediate(behaviour.gameObject);
            }

            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator TimerHoldsEveryFrameThroughCinematicThenResumesFromRemainingValue()
        {
            yield return Load(fightSeconds: 30f);
            yield return WaitFor(() => Bool(arrival, "IsCinematic"));
            var held = Float(player, "SoulTimeRemaining");
            Assert.That(held, Is.LessThan(Float(player, "SoulTimeLimit")), "컷씬 전에 이미 줄어든 값이어야 리셋과 구분된다.");

            // 컷씬과 필드 확장 전체(전투 시작 직전까지) 동안 매 프레임 값이 그대로여야 한다.
            var deadline = Time.realtimeSinceStartup + 15f;
            while (Float(arrival, "RemainingSeconds") <= 0f && Time.realtimeSinceStartup < deadline)
            {
                Assert.That(Float(player, "SoulTimeRemaining"), Is.EqualTo(held), "연출 중에는 영혼 시간이 줄지 않는다.");
                yield return null;
            }
            Assert.That(Float(arrival, "RemainingSeconds"), Is.GreaterThan(0f), "전투 단계에 도달해야 한다.");

            var until = Time.realtimeSinceStartup + .4f;
            while (Time.realtimeSinceStartup < until) yield return null;
            var resumed = Float(player, "SoulTimeRemaining");
            Assert.That(resumed, Is.LessThan(held), "전투 중에는 영혼 시간이 흐른다.");
            Assert.That(resumed, Is.GreaterThan(held - 2f), "리셋이 아니라 남은 값부터 줄어든다.");
        }

        [UnityTest]
        public IEnumerator GameOverDuringCinematicLeavesNoHoldAndRestartRunsTimerNormally()
        {
            yield return Load(fightSeconds: 30f);
            yield return WaitFor(() => Bool(arrival, "IsCinematic"));
            Assert.That(Bool(player, "IsSoulTimerSuspended"), Is.True);

            Assert.That((bool)flow.GetType().GetMethod("GameOver").Invoke(flow, null), Is.True);
            Assert.That(Bool(arrival, "IsEncounterActive"), Is.False);
            Assert.That(Bool(player, "IsSoulTimerSuspended"), Is.False, "게임 오버로 연출이 끝나면 정지가 남지 않는다.");

            // 재시작: 새 런 초기화가 영혼 60초를 되돌리고 정지도 없어야 한다.
            var restarted = (bool)flow.GetType().GetMethod("TryChangeState")
                .Invoke(flow, new object[] { Enum.Parse(flow.GetType().GetProperty("State").PropertyType, "Play") });
            Assert.That(restarted, Is.True, "GameOver에서 PLAY로 다시 시작할 수 있어야 한다.");
            Assert.That(Bool(player, "IsSoulTimerSuspended"), Is.False);
            Assert.That(Float(player, "SoulTimeRemaining"), Is.EqualTo(Float(player, "SoulTimeLimit")));
            Assert.That(Bool(player, "IsSoulTimeExpired"), Is.False);

            var before = Float(player, "SoulTimeRemaining");
            yield return null;
            yield return null;
            Assert.That(Float(player, "SoulTimeRemaining"), Is.LessThan(before), "재시작 뒤 타이머가 멈춰 있지 않다.");
        }

        [UnityTest]
        public IEnumerator SoulTimeExpiringDuringFightRequestsGameOver()
        {
            yield return Load(fightSeconds: 60f);
            yield return WaitFor(() => Float(arrival, "RemainingSeconds") > 0f);
            Assert.That(Bool(player, "IsSoulTimerSuspended"), Is.False);

            // 전투 중 만료(TC-16)를 빠르게 보려고 제한 시간만 줄여 다시 영혼으로 시작한다. 보스 처치 제한(60초)은 아직 남아 있다.
            player.GetType().GetField("soulTimeLimit", Fields).SetValue(player, 1f);
            player.GetType().GetMethod("ResetForNewRun").Invoke(player, null);
            Assert.That(Float(player, "SoulTimeRemaining"), Is.EqualTo(1f));
            Assert.That(Bool(arrival, "IsEncounterActive"), Is.True);

            yield return WaitFor(() => State() == "GameOver");
            Assert.That(Bool(player, "IsSoulTimeExpired"), Is.True);
            Assert.That(Bool(player, "IsGameOverRequested"), Is.True);
            Assert.That(Float(arrival, "RemainingSeconds"), Is.Zero, "게임 오버로 보스전도 끝난다.");
        }

        [UnityTest]
        public IEnumerator PauseOverlappingCinematicAndFightFreezesTimerAndReleasesAfterResume()
        {
            yield return Load(fightSeconds: 30f);
            yield return WaitFor(() => Bool(arrival, "IsCinematic"));
            var held = Float(player, "SoulTimeRemaining");
            var pause = flow.GetType().GetMethod("Pause", new[] { flow.GetType().Assembly.GetType("SoulShift.Core.PauseReason") });
            var resume = flow.GetType().GetMethod("Resume", new[] { flow.GetType().Assembly.GetType("SoulShift.Core.PauseReason") });
            var selection = Enum.Parse(flow.GetType().Assembly.GetType("SoulShift.Core.PauseReason"), "Selection");

            // 능력 선택(timeScale 0)과 컷씬이 겹친다: 연출도 타이머도 앞으로 가지 않는다.
            Assert.That((bool)pause.Invoke(flow, new[] { selection }), Is.True);
            Assert.That(Time.timeScale, Is.Zero);
            var until = Time.realtimeSinceStartup + .5f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(Bool(arrival, "IsCinematic"), Is.True, "일시정지 중에는 연출 단계가 넘어가지 않는다.");
            Assert.That(Bool(player, "IsSoulTimerSuspended"), Is.True);
            Assert.That(Float(player, "SoulTimeRemaining"), Is.EqualTo(held));

            Assert.That((bool)resume.Invoke(flow, new[] { selection }), Is.True);
            yield return WaitFor(() => Float(arrival, "RemainingSeconds") > 0f);
            Assert.That(Bool(player, "IsSoulTimerSuspended"), Is.False, "재개 뒤 연출이 끝나면 정지가 풀린다.");
            Assert.That(Float(player, "SoulTimeRemaining"), Is.LessThanOrEqualTo(held));

            // 전투 중 일시정지: 값이 고정되고, 재개하면 다시 줄어든다.
            yield return null;
            Assert.That((bool)pause.Invoke(flow, new[] { selection }), Is.True);
            var paused = Float(player, "SoulTimeRemaining");
            until = Time.realtimeSinceStartup + .3f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That(Float(player, "SoulTimeRemaining"), Is.EqualTo(paused));
            Assert.That((bool)resume.Invoke(flow, new[] { selection }), Is.True);
            yield return null;
            yield return null;
            Assert.That(Float(player, "SoulTimeRemaining"), Is.LessThan(paused));
        }

        private IEnumerator Load(float fightSeconds)
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            scene = SceneManager.GetSceneByPath(ScenePath);
            arrival = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .First(component => component != null && component.GetType().Name == "BossArrivalSequence");
            flow = Get<Component>(arrival, "flow");
            var clock = Get<Behaviour>(arrival, "clock");
            var collapse = Get<Behaviour>(arrival, "collapse");
            player = collapse.GetComponents<MonoBehaviour>().First(component =>
                component != null && component.GetType().Name == "PlayerStateController");
            Get<float[]>(clock, "bossTimes")[0] = .3f;
            arrival.GetType().GetField("fightSeconds", Fields).SetValue(arrival, fightSeconds);
            Assert.That(flow.GetType().GetMethod("StartGame").Invoke(flow, null), Is.True);
        }

        private string State() => flow.GetType().GetProperty("State").GetValue(flow).ToString();

        private static IEnumerator WaitFor(Func<bool> condition)
        {
            var deadline = Time.realtimeSinceStartup + 15f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "Expected phase was not reached.");
        }

        private static T Get<T>(Component component, string name) =>
            (T)component.GetType().GetField(name, Fields).GetValue(component);

        private static bool Bool(Component component, string name) =>
            (bool)component.GetType().GetProperty(name).GetValue(component);

        private static float Float(Component component, string name) =>
            (float)component.GetType().GetProperty(name).GetValue(component);
    }
}
#endif
