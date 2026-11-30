#if UNITY_EDITOR
using System;
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests
{
    /// <summary>
    /// 최종 보스전 소모 배율(#553): 실제 Player 프리팹에서 영혼 시간과 육체 붕괴가 배율만큼 빨리 줄고, 새 런에서 1배로 돌아오는지 본다.
    /// 27.3초를 그대로 기다리지 않고 같은 길이 구간의 감소 속도(초당 감소량)로 1.0배와 1.1배를 비교한다.
    /// </summary>
    public sealed class PlayerDrainPlayModeTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private GameObject player, flow;
        private float priorScale;

        [SetUp]
        public void SetUp()
        {
            priorScale = Time.timeScale;
            Time.timeScale = 1f;
            flow = new GameObject("Drain Test Flow");
            Call(flow.AddComponent(GameType("SoulShift.Core.GameFlow")), "StartGame");
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab));
            player.transform.position = new Vector3(60f, 60f);
        }

        [TearDown]
        public void TearDown()
        {
            if (player != null) Object.DestroyImmediate(player);
            if (flow != null) Object.DestroyImmediate(flow);
            Time.timeScale = priorScale;
        }

        [UnityTest]
        public IEnumerator SoulTimeDrains1_1TimesFasterOnlyWhileMultiplierIsSet()
        {
            var state = player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            Assert.That(Property(state, "DrainSpeedMultiplier"), Is.EqualTo(1f));
            yield return null;

            var normal = new RateProbe(state, "SoulTimeRemaining");
            yield return normal;

            SetProperty(state, "DrainSpeedMultiplier", 1.1f);
            var boss = new RateProbe(state, "SoulTimeRemaining");
            yield return boss;

            Assert.That(normal.Rate, Is.EqualTo(1f).Within(0.05f), "평소 영혼 시간은 초당 1씩 준다.");
            Assert.That(boss.Rate, Is.EqualTo(1.1f).Within(0.06f), "최종 보스전에는 초당 1.1씩 준다.");

            Call(state, "ResetForNewRun");
            Assert.That(Property(state, "DrainSpeedMultiplier"), Is.EqualTo(1f), "새 런이면 1배로 돌아온다.");
        }

        [UnityTest]
        public IEnumerator PausedTimeDrainsNothingEvenWithTheMultiplier()
        {
            var state = player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            SetProperty(state, "DrainSpeedMultiplier", 1.1f);
            yield return null;
            var before = (float)Property(state, "SoulTimeRemaining");
            Time.timeScale = 0f;
            var until = Time.realtimeSinceStartup + 0.3f;
            while (Time.realtimeSinceStartup < until) yield return null;
            Assert.That((float)Property(state, "SoulTimeRemaining"), Is.EqualTo(before).Within(1e-4f), "정지 중에는 소모하지 않는다.");
        }

        [UnityTest]
        public IEnumerator CollapseDrains1_1TimesFasterOnlyWhileMultiplierIsSet()
        {
            var state = player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            var collapse = player.GetComponent(GameType("SoulShift.Player.CollapseSystem"));
            var body = AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_Mage.asset");
            Assert.That(Call(state, "EnterBody", body), Is.True);
            yield return null;

            var normal = new RateProbe(collapse, "Value");
            yield return normal;

            SetProperty(state, "DrainSpeedMultiplier", 1.1f);
            var boss = new RateProbe(collapse, "Value");
            yield return boss;

            Assert.That(normal.Rate, Is.GreaterThan(0f));
            Assert.That(boss.Rate / normal.Rate, Is.EqualTo(1.1f).Within(0.08f), "붕괴도 최종 보스전에는 1.1배 빨리 준다.");
        }

        // 0.6초 동안 값이 초당 얼마나 줄었는지 측정한다. yield return으로 기다리면 끝났을 때 Rate에 속도가 들어 있다.
        private sealed class RateProbe : IEnumerator
        {
            private readonly object owner;
            private readonly string property;
            private float startValue;
            private double startTime;
            private bool started;

            public float Rate { get; private set; }
            public object Current => null;

            public RateProbe(object owner, string property)
            {
                this.owner = owner;
                this.property = property;
            }

            public bool MoveNext()
            {
                var value = (float)Property(owner, property);
                if (!started)
                {
                    started = true;
                    startValue = value;
                    startTime = Time.timeAsDouble;
                    return true;
                }

                var elapsed = Time.timeAsDouble - startTime;
                if (elapsed < 0.6) return true;
                Rate = (float)((startValue - value) / elapsed);
                return false;
            }

            public void Reset() { }
        }

        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Property(object owner, string name) => owner.GetType().GetProperty(name).GetValue(owner);
        private static void SetProperty(object owner, string name, object value) => owner.GetType().GetProperty(name).SetValue(owner, value);
        private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name).Invoke(owner, args);
    }
}
#endif
