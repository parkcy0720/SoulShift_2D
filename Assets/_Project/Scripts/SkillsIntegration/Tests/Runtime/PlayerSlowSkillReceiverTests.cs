using System;
using NUnit.Framework;
using SoulShift.Skills.Automatic;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class PlayerSlowSkillReceiverTests
    {
        private GameObject owner;
        private Component player,status;
        private ISkillSlowReceiver receiver;
        [SetUp] public void Setup()
        {
            owner=new GameObject("SlowAdapterPlayer");
            LogAssert.Expect(LogType.Error,"SlowAdapterPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            receiver=(ISkillSlowReceiver)owner.AddComponent(TypeOf("SoulShift.SkillsIntegration.PlayerSlowSkillReceiver"));
            player=owner.GetComponent(TypeOf("SoulShift.Player.PlayerStateController"));
            status=owner.GetComponent(TypeOf("SoulShift.Player.PlayerStatusEffects"));
        }
        [TearDown] public void Cleanup() {UnityEngine.Object.DestroyImmediate(owner);}
        [Test] public void SoulRejectsStatusThroughActualAOwner()
        {Assert.That(receiver.TryApplySkillSlow(0.7f, 2f, owner),Is.False);Assert.That((bool)status.GetType().GetProperty("IsSlowed").GetValue(status),Is.False);}
        [Test] public void BodyForwardsStatusAndDisabledAdapterRejects()
        {
            var body=ScriptableObject.CreateInstance(TypeOf("SoulShift.Player.BodyDefinition"));
            try
            {
                Assert.That((bool)player.GetType().GetMethod("EnterBody").Invoke(player,new object[]{body}),Is.True);
                Assert.That(receiver.TryApplySkillSlow(0.7f, 2f, owner),Is.True);
                Assert.That((bool)status.GetType().GetProperty("IsSlowed").GetValue(status),Is.True);
                ((Behaviour)receiver).enabled=false;Assert.That(receiver.TryApplySkillSlow(0.7f, 2f, owner),Is.False);
            }
            finally{UnityEngine.Object.DestroyImmediate(body);}
        }
        private static Type TypeOf(string name)
        {foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){var type=assembly.GetType(name);if(type!=null)return type;}throw new Exception(name);}
    }
}
