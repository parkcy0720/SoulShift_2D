using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Core.Tests
{
    /// <summary>GameFlow.RequestSlowMotion(보스 처치 슬로모션) 시험. 어셈블리 참조 없이 리플렉션으로 쓴다.</summary>
    public sealed class GameFlowSlowMotionPlayModeTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly List<Object> created = new List<Object>();
        private Component flow;

        private static Type FlowType => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("SoulShift.Core.GameFlow")).First(t => t != null);

        private object Call(string name, params object[] args) =>
            FlowType.GetMethods(Any).First(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(flow, args);

        private bool Slow => (bool)FlowType.GetProperty("IsSlowMotionActive").GetValue(flow);

        private bool HitStop => (bool)FlowType.GetProperty("IsHitStopActive").GetValue(flow);

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            var go = new GameObject("SlowMotionFlow");
            created.Add(go);
            flow = go.AddComponent(FlowType);
            Assert.That(Call("StartGame"), Is.EqualTo(true));
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
            Time.timeScale = 1f;
        }

        [Test]
        public void RequestSlowMotion_SlowsTime_WithoutPausing()
        {
            Assert.That(Call("RequestSlowMotion", 0.3f, 0.5f), Is.EqualTo(true));
            Assert.That(Slow, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(Time.timeScale, Is.GreaterThan(0f), "정지로 보이면 PlayerPauseRule이 회복·피해를 거절한다");
        }

        [Test]
        public void RequestSlowMotion_RejectsBadValues_AndClampsScale()
        {
            Assert.That(Call("RequestSlowMotion", 0.3f, 0f), Is.EqualTo(false));
            Assert.That(Call("RequestSlowMotion", 0.3f, -1f), Is.EqualTo(false));
            Assert.That(Call("RequestSlowMotion", float.NaN, 0.5f), Is.EqualTo(false));
            Assert.That(Slow, Is.False);

            Assert.That(Call("RequestSlowMotion", 0f, 0.5f), Is.EqualTo(true));
            Assert.That(Time.timeScale, Is.EqualTo(0.1f).Within(1e-4f), "배율 하한 0.1");
        }

        [Test]
        public void RequestSlowMotion_OutsidePlay_IsRejected()
        {
            Call("Pause");
            Assert.That(Call("RequestSlowMotion", 0.3f, 0.5f), Is.EqualTo(false));
            Assert.That(Slow, Is.False);
            Assert.That(Time.timeScale, Is.Zero);
        }

        [Test]
        public void Pause_EndsSlowMotion_AndPauseWins()
        {
            Call("RequestSlowMotion", 0.3f, 1f);
            Call("Pause");
            Assert.That(Slow, Is.False, "상태가 바뀌면 슬로모션은 끝난다");
            Assert.That(Time.timeScale, Is.Zero);
            Call("Resume");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "재개하면 느려진 채로 돌아오지 않는다");
        }

        [Test]
        public void HitStop_TakesPriorityOverSlowMotion_AndSlowResumesAfter()
        {
            Call("RequestSlowMotion", 0.3f, 1f);
            Call("RequestHitStop", 0.05f);
            Assert.That(HitStop, Is.True);
            Assert.That(Time.timeScale, Is.Zero, "히트스톱이 우선");
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator SlowMotion_EndsOnItsOwn_AndReturnsToNormalSpeed()
        {
            Call("RequestSlowMotion", 0.3f, 0.3f);
            Assert.That(Time.timeScale, Is.EqualTo(0.3f).Within(1e-4f));
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.That(Slow, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "끝나면 평소 속도");
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator SlowMotion_EasesBackToNormalNearTheEnd()
        {
            Call("RequestSlowMotion", 0.2f, 1.0f);
            yield return new WaitForSecondsRealtime(0.85f);
            Assert.That(Slow, Is.True);
            Assert.That(Time.timeScale, Is.GreaterThan(0.2f).And.LessThan(1f), "끝 30% 구간에서는 부드럽게 1로 돌아오는 중");
        }

        [UnityTest, Timeout(15000)]
        public IEnumerator TwoSecondSlow_HoldsUntilLastPointThreeSeconds()
        {
            Call("RequestSlowMotion", 0.15f, 2f);
            FlowType.GetField("slowStart", Any).SetValue(flow, Time.unscaledTime - 1.5f);
            FlowType.GetField("slowUntil", Any).SetValue(flow, Time.unscaledTime + 0.5f);
            yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(0.15f).Within(0.001f));
            FlowType.GetField("slowUntil", Any).SetValue(flow, Time.unscaledTime + 0.15f);
            yield return null;
            Assert.That(Time.timeScale, Is.GreaterThan(0.15f).And.LessThan(1f));
        }

        [Test]
        public void SecondRequest_DoesNotShortenTheFirst()
        {
            Call("RequestSlowMotion", 0.3f, 1.0f);
            Call("RequestSlowMotion", 0.5f, 0.1f);
            Assert.That(Time.timeScale, Is.EqualTo(0.3f).Within(1e-4f), "더 늦게 끝나는 쪽을 따른다");
        }
    }
}
