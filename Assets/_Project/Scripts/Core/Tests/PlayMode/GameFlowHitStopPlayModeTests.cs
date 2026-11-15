#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>히트스톱이 PLAY 중에만 시간을 멈추고 다른 정지를 덮어쓰지 않는지 확인한다(#348).</summary>
    public class GameFlowHitStopPlayModeTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type Find(string name) => Type.GetType("SoulShift." + name + ", Assembly-CSharp", true);
        private static object Call(object obj, string name, params object[] args) =>
            obj.GetType().GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(obj, args);
        private static T Get<T>(object obj, string name) => (T)obj.GetType().GetProperty(name, Flags).GetValue(obj);

        private GameObject flowObject;
        private Component flow;
        private float previousScale;

        [SetUp]
        public void Setup()
        {
            previousScale = Time.timeScale;
            flowObject = new GameObject("HitStopFlow");
            flow = flowObject.AddComponent(Find("Core.GameFlow"));
            flow.GetType().GetField("logTransitions", Flags).SetValue(flow, false);
        }

        [TearDown]
        public void Teardown()
        {
            if (flowObject != null) Object.DestroyImmediate(flowObject);
            Time.timeScale = previousScale;
        }

        private bool HitStop(float seconds) => (bool)Call(flow, "RequestHitStop", seconds);
        private string State => Get<object>(flow, "State").ToString();

        [UnityTest]
        public IEnumerator HitStopFreezesTimeBrieflyAndKeepsPlayState()
        {
            Call(flow, "StartGame");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(HitStop(0.08f), Is.True);
            Assert.That(Time.timeScale, Is.Zero, "요청한 프레임부터 멈춘다.");
            Assert.That(State, Is.EqualTo("Play"), "상태는 PLAY 그대로다.");
            Assert.That(Get<bool>(flow, "IsHitStopActive"), Is.True);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "시간이 지나면 다시 흐른다.");
            Assert.That(Get<bool>(flow, "IsHitStopActive"), Is.False);
        }

        [UnityTest]
        public IEnumerator HitStopIsRefusedOutsidePlayAndForBadValues()
        {
            Assert.That(State, Is.EqualTo("Start"));
            Assert.That(HitStop(0.08f), Is.False, "PLAY가 아니면 받지 않는다.");
            Assert.That(Time.timeScale, Is.Zero);
            Call(flow, "StartGame");
            Assert.That(HitStop(0f), Is.False);
            Assert.That(HitStop(-1f), Is.False);
            Assert.That(HitStop(float.NaN), Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator PauseDuringHitStopWinsAndTimeStaysStoppedUntilResume()
        {
            Call(flow, "StartGame");
            Assert.That(HitStop(0.08f), Is.True);
            Assert.That(Call(flow, "Pause"), Is.EqualTo(true), "히트스톱 중에도 일시정지할 수 있다.");
            Assert.That(State, Is.EqualTo("Pause"));
            Assert.That(Get<bool>(flow, "IsHitStopActive"), Is.False, "상태가 바뀌면 히트스톱은 끝난다.");
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(Time.timeScale, Is.Zero, "히트스톱이 끝날 시각이 지나도 일시정지를 풀지 않는다.");
            Assert.That(HitStop(0.08f), Is.False, "일시정지 중에는 받지 않는다.");
            Call(flow, "Resume");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator GameOverDuringHitStopKeepsResultScreenStopped()
        {
            Call(flow, "StartGame");
            Assert.That(HitStop(0.08f), Is.True);
            Call(flow, "GameOver");
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(State, Is.EqualTo("GameOver"));
            Assert.That(Time.timeScale, Is.Zero, "결과 화면의 정지를 풀지 않는다.");
            Call(flow, "StartGame");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "새 런은 이전 히트스톱 없이 시작한다.");
        }

        [UnityTest]
        public IEnumerator LongerRequestExtendsAndShorterDoesNotShortenAndLengthIsCapped()
        {
            Call(flow, "StartGame");
            Assert.That(HitStop(0.3f), Is.True);
            Assert.That(HitStop(0.02f), Is.True);
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.That(Time.timeScale, Is.Zero, "짧은 요청이 긴 멈춤을 줄이지 않는다.");
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            Assert.That(HitStop(100f), Is.True);
            yield return new WaitForSecondsRealtime(0.75f);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "한 번의 멈춤은 최대 길이를 넘지 않는다.");
        }

        [UnityTest]
        public IEnumerator Main_PossessionTriggersHitStopOnce()
        {
            Object.DestroyImmediate(flowObject);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Main.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var mainFlow = (Component)Object.FindFirstObjectByType(Find("Core.GameFlow"));
            var hitStop = (Component)Object.FindFirstObjectByType(Find("Core.PossessionHitStop"));
            var possession = (Component)Object.FindFirstObjectByType(Find("Player.PossessionSystem"));
            Assert.That(hitStop, Is.Not.Null, "Main의 Player에 빙의 히트스톱이 있다.");
            Assert.That(hitStop.gameObject, Is.SameAs(possession.gameObject));
            Call(mainFlow, "StartGame");
            yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // 실제 빙의 성공 이벤트를 그대로 발생시킨다(구독자: 빙의 연출·능력 선택·히트스톱).
            var raised = (MulticastDelegate)possession.GetType().GetField("Possessed", Flags).GetValue(possession);
            Assert.That(raised, Is.Not.Null);
            var handler = raised.GetInvocationList().First(d => ReferenceEquals(d.Target, hitStop));
            handler.DynamicInvoke(null, Enum.ToObject(Find("Player.PossessionKind"), 0));
            Assert.That(Time.timeScale, Is.Zero, "빙의 순간 시간이 멈춘다.");
            Assert.That(Get<object>(mainFlow, "State").ToString(), Is.EqualTo("Play"));
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "약 0.08초 뒤 다시 흐른다.");

            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects()) Object.DestroyImmediate(root);
            Time.timeScale = 1f;
        }
    }
}
#endif
