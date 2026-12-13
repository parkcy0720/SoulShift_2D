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
    /// 사냥꾼 전투 붕괴(#687, AD-Q52)와 디버그 붕괴 기능(#688): 실제 Player 프리팹에서 영혼 시간은 그대로이고 붕괴만 30초에 끝나는지,
    /// 새 런에서 평소로 돌아오는지 본다. 같은 길이 구간의 감소 속도(초당 감소량)로 비교한다.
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
        public IEnumerator SoulTimeKeepsNormalSpeedEvenInHunterFight()
        {
            var state = player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            Assert.That(Property(state, "DrainSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(Property(state, "IsHunterFight"), Is.False);
            yield return null;

            var normal = new RateProbe(state, "SoulTimeRemaining");
            yield return normal;

            SetProperty(state, "DrainSpeedMultiplier", 1.1f);
            Assert.That(Property(state, "IsHunterFight"), Is.True);
            var boss = new RateProbe(state, "SoulTimeRemaining");
            yield return boss;

            Assert.That(normal.Rate, Is.EqualTo(1f).Within(0.05f), "평소 영혼 시간은 초당 1씩 준다.");
            Assert.That(boss.Rate, Is.EqualTo(1f).Within(0.05f), "사냥꾼 전투에서도 영혼 30초는 그대로다(#687).");

            Call(state, "ResetForNewRun");
            Assert.That(Property(state, "DrainSpeedMultiplier"), Is.EqualTo(1f), "새 런이면 1배로 돌아온다.");
            Assert.That(Property(state, "IsHunterFight"), Is.False);
        }

        [UnityTest]
        public IEnumerator PausedTimeDrainsNothingInHunterFight()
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
        public IEnumerator CollapseTakes30SecondsOnlyInHunterFight()
        {
            var state = player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            var collapse = player.GetComponent(GameType("SoulShift.Player.CollapseSystem"));
            var body = AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_Mage.asset");
            Assert.That(Call(state, "EnterBody", body), Is.True);
            yield return null;

            var normal = new RateProbe(collapse, "Value");
            yield return normal;

            SetProperty(state, "DrainSpeedMultiplier", 1.1f);
            Assert.That(Property(collapse, "CurrentDurationSeconds"), Is.EqualTo(30f).Within(1e-4f));
            var boss = new RateProbe(collapse, "Value");
            yield return boss;

            Assert.That(normal.Rate, Is.EqualTo(100f / 60f).Within(0.15f), "평소 붕괴는 60초에 100→0.");
            Assert.That(boss.Rate, Is.EqualTo(100f / 30f).Within(0.3f), "사냥꾼 전투 붕괴는 30초에 100→0.");

            Call(state, "ResetForNewRun");
            Assert.That(Property(collapse, "CurrentDurationSeconds"), Is.EqualTo(60f).Within(1e-4f), "새 런이면 평소로 돌아온다.");
        }

        [UnityTest]
        public IEnumerator DebugFreezeStopsCollapseAndAddRaisesItAndNewRunClearsFreeze()
        {
            var state = player.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            var collapse = player.GetComponent(GameType("SoulShift.Player.CollapseSystem"));
            var body = AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_Mage.asset");
            Assert.That(Call(state, "EnterBody", body), Is.True);
            yield return null;

            Assert.That(Call(collapse, "TrySetValueForTesting", 50f), Is.True);
            Assert.That(Call(collapse, "TryAddValueForTesting", 10f), Is.True);
            Assert.That((float)Property(collapse, "Value"), Is.EqualTo(60f).Within(0.5f), "+10으로 붕괴가 늘어난다.");
            Assert.That(Call(collapse, "TryAddValueForTesting", 500f), Is.True);
            Assert.That((float)Property(collapse, "Value"), Is.EqualTo(100f), "100을 넘지 않는다.");

            SetProperty(collapse, "IsFrozenForTesting", true);
            Call(collapse, "TrySetValueForTesting", 50f);
            var frozen = new RateProbe(collapse, "Value");
            yield return frozen;
            Assert.That(frozen.Rate, Is.EqualTo(0f).Within(0.01f), "고정 중에는 줄지 않는다.");

            Call(collapse, "ResetForNewRun");
            Assert.That(Property(collapse, "IsFrozenForTesting"), Is.False, "새 런에서 고정이 꺼진다.");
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
