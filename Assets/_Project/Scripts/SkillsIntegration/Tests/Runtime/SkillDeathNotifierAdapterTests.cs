using System;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEngine;

namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class AdapterLifetimeTestSource : AutoSkillSource
    {
        public override bool CanSimulate => true;
        public override bool UsesExternalSkillLevel => true;
        public override bool TryGetSkillLevel(out int level) { level=1; return true; }
    }
    public sealed class SkillDeathNotifierAdapterTests
    {
        private GameObject enemy;
        private ScriptableObject definition;
        private Component health;
        private ISkillDeathNotifier notifier;
        [SetUp] public void Setup()
        {
            enemy=new GameObject("Confirmed death fixture");enemy.transform.position=new Vector2(11,12);
            health=enemy.AddComponent(TypeOf("SoulShift.Enemies.EnemyHealth"));
            definition=ScriptableObject.CreateInstance(TypeOf("SoulShift.Enemies.EnemyDefinition"));
            health.GetType().GetMethod("Initialize").Invoke(health,new object[]{definition});
            notifier=(ISkillDeathNotifier)enemy.AddComponent(TypeOf("SoulShift.SkillsIntegration.SkillDeathNotifierAdapter"));
        }
        [TearDown] public void Cleanup(){UnityEngine.Object.DestroyImmediate(enemy);UnityEngine.Object.DestroyImmediate(definition);}
        [Test] public void ActualEnemyHpDeathEmitsOnceAtDeathPosition()
        {
            var count=0;var position=Vector2.zero;notifier.SkillDied+=p=>{count++;position=p;};
            ((IDamageable)health).TryTakeDamage(new DamageInfo(1000));
            ((IDamageable)health).TryTakeDamage(new DamageInfo(1000));
            Assert.That(count,Is.EqualTo(1));Assert.That(position,Is.EqualTo(new Vector2(11,12)));
        }
        [Test] public void DisableAndReinitializeDoNotEmitDeaths()
        {
            var count=0;notifier.SkillDied+=_=>count++;
            enemy.SetActive(false);enemy.SetActive(true);
            health.GetType().GetMethod("Initialize").Invoke(health,new object[]{definition});
            Assert.That(count,Is.Zero);
            ((IDamageable)health).TryTakeDamage(new DamageInfo(1000));Assert.That(count,Is.EqualTo(1));
        }
        [Test] public void DisabledAdapterDoesNotObserveDamageDeath()
        {
            var count=0;notifier.SkillDied+=_=>count++;((Behaviour)notifier).enabled=false;
            ((IDamageable)health).TryTakeDamage(new DamageInfo(1000));Assert.That(count,Is.Zero);
        }
        [Test] public void ActualPoolDisableReenableInvalidatesOldMarkAndReleasesTargetBeforeCasterStep()
        {
            var firstOwner=new GameObject("Old mark caster");
            var secondOwner=new GameObject("New mark caster");
            var skillDefinition=ScriptableObject.CreateInstance<SkillDefinition>();
            try
            {
                const string level="{\"effects\":[{\"effectId\":\"interval\",\"value\":6},{\"effectId\":\"damage\",\"value\":30},{\"effectId\":\"duration\",\"value\":5},{\"effectId\":\"range\",\"value\":2},{\"effectId\":\"marks\",\"value\":2},{\"effectId\":\"shards\",\"value\":3}]}";
                JsonUtility.FromJsonOverwrite("{\"id\":\"adapter.mark.lifecycle\",\"levels\":["+string.Join(",",System.Linq.Enumerable.Repeat(level, SkillDefinition.MaxLevel))+"]}",skillDefinition);
                Assert.That(skillDefinition.IsValid,Is.True);
                enemy.AddComponent<CircleCollider2D>().radius=.05f;
                firstOwner.transform.position=secondOwner.transform.position=new Vector2(10,12);
                var first=firstOwner.AddComponent<DeathMarkSkill>();
                first.Configure(null,firstOwner.AddComponent<AdapterLifetimeTestSource>(),skillDefinition); first.SetTargetLayers(1);
                var second=secondOwner.AddComponent<DeathMarkSkill>();
                second.Configure(null,secondOwner.AddComponent<AdapterLifetimeTestSource>(),skillDefinition); second.SetTargetLayers(1);
                Physics2D.SyncTransforms(); first.Step(6);
                Assert.That(first.MarkCount,Is.EqualTo(1));
                enemy.SetActive(false); enemy.SetActive(true);
                health.GetType().GetMethod("Initialize").Invoke(health,new object[]{definition});
                Assert.That(first.MarkCount,Is.Zero,"Target lifetime invalidates immediately, before caster advances.");
                Physics2D.SyncTransforms(); second.Step(6);
                Assert.That(second.MarkCount,Is.EqualTo(1),"New lifetime is immediately available to another caster.");
                ((IDamageable)health).TryTakeDamage(new DamageInfo(1000));
                first.Step(.01f); second.Step(.01f);
                Assert.That(first.ActiveShardCount,Is.Zero);
                Assert.That(second.ActiveShardCount,Is.EqualTo(3));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(firstOwner); UnityEngine.Object.DestroyImmediate(secondOwner);
                UnityEngine.Object.DestroyImmediate(skillDefinition);
            }
        }
        [Test] public void ExplicitInPlaceResetInvalidatesWithoutDeath()
        {
            var invalidations=0; var deaths=0;
            notifier.SkillDeathInvalidated+=()=>invalidations++;
            notifier.SkillDied+=_=>deaths++;
            notifier.GetType().GetMethod("InvalidateLifetime").Invoke(notifier,null);
            Assert.That(invalidations,Is.EqualTo(1)); Assert.That(deaths,Is.Zero);
        }
        private static Type TypeOf(string name)
        {foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){var type=assembly.GetType(name);if(type!=null)return type;}throw new Exception(name);}
    }
}
