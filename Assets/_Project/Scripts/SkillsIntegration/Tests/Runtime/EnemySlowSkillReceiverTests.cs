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
        [Test] public void DeadEnemyAndDisabledAdapterReject()
        {
            ((Behaviour)receiver).enabled=false;Assert.That(receiver.TryApplySkillSlow(0.7f,2f,enemy),Is.False);
            ((Behaviour)receiver).enabled=true;health.TryTakeDamage(new DamageInfo(1000));Assert.That(receiver.TryApplySkillSlow(0.7f,2f,enemy),Is.False);
        }
        private static Type TypeOf(string name)
        {foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){var type=assembly.GetType(name);if(type!=null)return type;}throw new Exception(name);}
    }
}
