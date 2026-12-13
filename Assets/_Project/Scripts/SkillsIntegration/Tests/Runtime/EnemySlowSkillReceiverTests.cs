using System;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills.Automatic;
using UnityEngine;
namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class EnemySlowSkillReceiverTests
    {
        private GameObject enemy; private Component status; private IDamageable health;
        private ScriptableObject definition; private ISkillSlowReceiver receiver;
        [SetUp] public void Setup()
        {
            enemy=new GameObject("Enemy Slow bridge");
            receiver=(ISkillSlowReceiver)enemy.AddComponent(TypeOf("SoulShift.SkillsIntegration.EnemySlowSkillReceiver"));
            status=enemy.GetComponent(TypeOf("SoulShift.Enemies.EnemyStatusEffects"));
            var component=enemy.GetComponent(TypeOf("SoulShift.Enemies.EnemyHealth"));health=(IDamageable)component;
            definition=ScriptableObject.CreateInstance(TypeOf("SoulShift.Enemies.EnemyDefinition"));
            component.GetType().GetMethod("Initialize").Invoke(component,new object[]{definition});
        }
        [TearDown] public void Cleanup(){UnityEngine.Object.DestroyImmediate(enemy);UnityEngine.Object.DestroyImmediate(definition);}
        [Test] public void AliveEnemyReceivesActualBStatus()
        {Assert.That(receiver.TryApplySkillSlow(0.7f,2f,enemy),Is.True);Assert.That((bool)status.GetType().GetProperty("IsSlowed").GetValue(status),Is.True);}
        [Test] public void SkillSlowIsMarkedAsFrostSlowButPlainSlowIsNot()
        {
            bool Frost()=>(bool)status.GetType().GetProperty("IsFrostSlowed").GetValue(status);
            var plain=status.GetType().GetMethod("ApplySlow");
            Assert.That((bool)plain.Invoke(status,new object[]{0.7f,2f}),Is.True);
            Assert.That(Frost(),Is.False,"일반 둔화는 눈송이 대상이 아니다");
            Assert.That(receiver.TryApplySkillSlow(0.7f,2f,enemy),Is.True);
            Assert.That(Frost(),Is.True,"서리 지대(스킬 둔화)는 눈송이 대상이다");
            status.GetType().GetMethod("ClearAll").Invoke(status,null);
            Assert.That(Frost(),Is.False,"초기화하면 사라진다");
        }
        [Test] public void DeadEnemyAndDisabledAdapterReject()
        {
            ((Behaviour)receiver).enabled=false;Assert.That(receiver.TryApplySkillSlow(0.7f,2f,enemy),Is.False);
            ((Behaviour)receiver).enabled=true;health.TryTakeDamage(new DamageInfo(1000));Assert.That(receiver.TryApplySkillSlow(0.7f,2f,enemy),Is.False);
        }
        private static Type TypeOf(string name)
        {foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){var type=assembly.GetType(name);if(type!=null)return type;}throw new Exception(name);}
    }
}
