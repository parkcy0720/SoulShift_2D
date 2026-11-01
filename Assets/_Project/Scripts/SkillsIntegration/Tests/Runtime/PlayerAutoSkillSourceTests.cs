using System;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills.Automatic;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.SkillsIntegration.Tests
{
    // Gameplay lives in Assembly-CSharp; a test asmdef cannot directly reference it.
    // Resolve the production components without introducing references into A/D assemblies.
    public sealed class PlayerAutoSkillSourceTests
    {
        private GameObject owner;
        private GameObject flowObject;
        private Component flow;
        private AutoSkillSource source;

        [SetUp] public void Setup()
        {
            flowObject = new GameObject("SkillSourceTestFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            owner = new GameObject("SkillSourceTestPlayer");
            LogAssert.Expect(LogType.Error, "SkillSourceTestPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            source = (AutoSkillSource)owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            source.GetType().GetMethod("Configure").Invoke(source, new object[] { flow });
        }

        [TearDown] public void Teardown()
        {
            UnityEngine.Object.DestroyImmediate(owner);
            UnityEngine.Object.DestroyImmediate(flowObject);
            Time.timeScale = 1f;
        }

        [Test] public void SoulCanCastOnlyDuringPlayAndPositiveTimeScale()
        {
            Assert.IsFalse(source.CanSimulate);
            InvokeFlow("StartGame");
            Assert.IsTrue(source.CanSimulate, "Soul is a valid casting form.");
            Time.timeScale = 0f;
            Assert.IsFalse(source.CanSimulate);
            Time.timeScale = 1f;
            InvokeFlow("GameOver");
            Assert.IsFalse(source.CanSimulate);
        }

        [Test] public void DisabledSourceStillReceivesNewRunResetExactlyOnce()
        {
            var resets = 0;
            source.ResetRequested += () => resets++;
            source.enabled = false;
            InvokeFlow("StartGame");
            Assert.AreEqual(1, resets);
            source.enabled = true;
            Assert.AreEqual(1, resets);
            InvokeFlow("GameOver");
            InvokeFlow("StartGame");
            Assert.AreEqual(2, resets);
        }

        [Test] public void PauseResumeDoesNotResetRuntime()
        {
            InvokeFlow("StartGame");
            var resets = 0;
            source.ResetRequested += () => resets++;
            InvokeFlow("Pause");
            Assert.IsFalse(source.CanSimulate);
            InvokeFlow("Resume");
            Assert.IsTrue(source.CanSimulate);
            Assert.AreEqual(0, resets);
        }

        [Test] public void UnwiredOrDisabledPlayerCannotSimulate()
        {
            InvokeFlow("StartGame");
            var player = (Behaviour)owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            player.enabled = false;
            Assert.IsFalse(source.CanSimulate);
            player.enabled = true;
            source.GetType().GetMethod("Configure").Invoke(source, new object[] { null });
            Assert.IsFalse(source.CanSimulate);
        }

        private static Type GameType(string name)
        {
            var type = Type.GetType(name + ", Assembly-CSharp");
            Assert.IsNotNull(type, name);
            return type;
        }
        private void InvokeFlow(string method)
        {
            var target = flow.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public,
                null, Type.EmptyTypes, null);
            Assert.IsNotNull(target);
            Assert.IsTrue((bool)target.Invoke(flow, null));
        }
    }
}
