#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    // 2026-11-10 사용자 확정: 육체→육체 직접 빙의는 이전 HP 비율을 새 최대 HP에 적용한다(반올림·최소 1).
    // 영혼에서 빙의하면 기존처럼 최대치로 시작한다. 실제 A PlayerStateController.EnterBody를 검증한다.
    public sealed class PossessionHpRatioTests
    {
        private GameObject owner, flowObject;
        private Component flow, player;
        private readonly List<ScriptableObject> bodies = new List<ScriptableObject>();

        [SetUp] public void Setup()
        {
            flowObject = new GameObject("HpRatioFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            owner = new GameObject("HpRatioPlayer");
            LogAssert.Expect(LogType.Error, "HpRatioPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            player = owner.AddComponent(GameType("SoulShift.Player.PlayerStateController"));
            Call(flow, "StartGame");
        }

        [TearDown] public void Teardown()
        {
            Object.DestroyImmediate(owner);
            Object.DestroyImmediate(flowObject);
            foreach (var body in bodies) Object.DestroyImmediate(body);
            bodies.Clear();
            Time.timeScale = 1f;
        }

        [Test] public void DirectSwapKeepsHpRatio_50Of150Becomes60Of180()
        {
            Enter(Body(150f));
            Damage(100f);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(50f).Within(.0001));

            Enter(Body(180f));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(60f).Within(.0001));
            Assert.That(Hp("MaxHp"), Is.EqualTo(180f).Within(.0001));
        }

        [Test] public void SoulPossessionStartsAtFullHp()
        {
            Enter(Body(150f));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(150f).Within(.0001));

            Damage(100f);
            Assert.That((bool)Call(player, "LeaveBody", LeaveReason("Voluntary")), Is.True);
            Enter(Body(180f));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(180f).Within(.0001), "no ratio carries through the soul state");
        }

        [Test] public void FullHpStaysFullAcrossSwap()
        {
            Enter(Body(150f));
            Enter(Body(180f));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(180f).Within(.0001));
            Enter(Body(120f));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(120f).Within(.0001));
        }

        [TestCase(70f, 120f, 56f)]   // 70/150 → 56/120 정확히 나눠짐
        [TestCase(77f, 120f, 62f)]   // 61.6 → 62
        [TestCase(76f, 120f, 61f)]   // 60.8 → 61
        [TestCase(73f, 120f, 58f)]   // 58.4 → 58
        [TestCase(75f, 125f, 63f)]   // 62.5 → 63 (짝수 반올림이 아닌 일반 반올림)
        public void SwapRoundsToNearestInteger(float remaining, float newMax, float expected)
        {
            Enter(Body(150f));
            Damage(150f - remaining);
            Enter(Body(newMax));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(expected).Within(.0001));
        }

        [Test] public void LowHpSwapNeverDropsBelowOne()
        {
            Enter(Body(180f));
            Damage(179.6f);
            Assert.That(Hp("CurrentHp"), Is.GreaterThan(0f));
            Enter(Body(120f));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(1f).Within(.0001));
        }

        [Test] public void HpChangedReportsRatioHpAndNewMax()
        {
            Enter(Body(150f));
            Damage(100f);
            float reportedHp = -1f, reportedMax = -1f;
            var evt = player.GetType().GetEvent("HpChanged");
            Action<float, float> handler = (hp, max) => { reportedHp = hp; reportedMax = max; };
            evt.AddEventHandler(player, handler);
            try { Enter(Body(180f)); }
            finally { evt.RemoveEventHandler(player, handler); }
            Assert.That(reportedHp, Is.EqualTo(60f).Within(.0001));
            Assert.That(reportedMax, Is.EqualTo(180f).Within(.0001));
        }

        [Test] public void HealAfterSwapCapsAtNewMax()
        {
            Enter(Body(150f));
            Damage(100f);
            Enter(Body(120f));
            Assert.That(Hp("CurrentHp"), Is.EqualTo(40f).Within(.0001));
            Assert.That((bool)Call(player, "Heal", 500f), Is.True);
            Assert.That(Hp("CurrentHp"), Is.EqualTo(120f).Within(.0001));
        }

        private ScriptableObject Body(float maxHp)
        {
            var body = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            body.GetType().GetField("maxHp", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(body, maxHp);
            bodies.Add(body);
            return body;
        }

        private void Enter(ScriptableObject body) => Assert.That((bool)Call(player, "EnterBody", body), Is.True);

        private void Damage(float amount) => Assert.That((bool)Call(player, "TakeDamage", amount), Is.True);

        private float Hp(string property) => (float)player.GetType().GetProperty(property).GetValue(player);

        private static object LeaveReason(string name) => Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), name);

        private static object Call(Component target, string method, params object[] args)
        {
            foreach (var candidate in target.GetType().GetMethods())
                if (candidate.Name == method && candidate.GetParameters().Length == args.Length)
                    return candidate.Invoke(target, args);
            throw new MissingMethodException(target.GetType().Name, method);
        }

        private static Type GameType(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(name);
                if (type != null) return type;
            }
            throw new InvalidOperationException("Missing gameplay type: " + name);
        }
    }
}
#endif
