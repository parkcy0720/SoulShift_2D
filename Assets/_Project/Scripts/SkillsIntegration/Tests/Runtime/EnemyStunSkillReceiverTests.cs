using System;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills.Automatic;
using UnityEngine;
namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class EnemyStunSkillReceiverTests
    {
        private GameObject enemy; private Component status; private IDamageable health;
        private ScriptableObject definition; private ISkillStunReceiver receiver;
        [SetUp] public void Setup()
        {
            enemy=new GameObject("Enemy Stun bridge");
            receiver=(ISkillStunReceiver)enemy.AddComponent(TypeOf("SoulShift.SkillsIntegration.EnemyStunSkillReceiver"));
            status=enemy.GetComponent(TypeOf("SoulShift.Enemies.EnemyStatusEffects"));
            var component=enemy.GetComponent(TypeOf("SoulShift.Enemies.EnemyHealth"));health=(IDamageable)component;
            definition=ScriptableObject.CreateInstance(TypeOf("SoulShift.Enemies.EnemyDefinition"));
            component.GetType().GetMethod("Initialize").Invoke(component,new object[]{definition});
        }
        [TearDown] public void Cleanup(){UnityEngine.Object.DestroyImmediate(enemy);UnityEngine.Object.DestroyImmediate(definition);}
        [Test] public void AliveEnemyReceivesActualBStatus()
        {Assert.That(receiver.TryStun(2f,enemy),Is.True);Assert.That((bool)status.GetType().GetProperty("IsStunned").GetValue(status),Is.True);}
        [Test] public void DeadEnemyAndDisabledAdapterReject()
        {
            ((Behaviour)receiver).enabled=false;Assert.That(receiver.TryStun(2f,enemy),Is.False);
            ((Behaviour)receiver).enabled=true;health.TryTakeDamage(new DamageInfo(1000));Assert.That(receiver.TryStun(2f,enemy),Is.False);
        }
        private static Type TypeOf(string name)
        {foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){var type=assembly.GetType(name);if(type!=null)return type;}throw new Exception(name);}
    }
}
