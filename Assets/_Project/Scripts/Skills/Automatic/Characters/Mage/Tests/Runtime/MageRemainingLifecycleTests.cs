using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class MageRemainingLifecycleTests
    {
        private GameObject owner, target;
        private SkillDefinition definition;
        private SkillInventory inventory;
        private MageLifecycleSource source;
        private AutoSkillBehaviour skill;
        [TearDown] public void TearDown()
        {
            if(owner!=null)Object.DestroyImmediate(owner);
            if(target!=null)Object.DestroyImmediate(target);
            if(definition!=null)Object.DestroyImmediate(definition);
        }
        [UnityTest] public IEnumerator EmberDisableClearsVisualsAndReenableWaitsFullCooldown()
        {
            Create(false);yield return null;skill.Step(5);
            Assert.That(((MageWanderingEmbersSkill)skill).ActiveEmberCount,Is.EqualTo(1));
            skill.enabled=false;Assert.That(((MageWanderingEmbersSkill)skill).ActiveEmberCount,Is.Zero);
            skill.enabled=true;skill.Step(4);Assert.That(((MageWanderingEmbersSkill)skill).ActiveEmberCount,Is.Zero);
        }
        [UnityTest] public IEnumerator FrostDisableClearsFieldsAndReenableWaitsFullCooldown()
        {
            Create(true);yield return null;skill.Step(6);
            Assert.That(((MageFrostFieldSkill)skill).ActiveFieldCount,Is.EqualTo(1));
            owner.SetActive(false);Assert.That(((MageFrostFieldSkill)skill).ActiveFieldCount,Is.Zero);
            owner.SetActive(true);skill.Step(5);Assert.That(((MageFrostFieldSkill)skill).ActiveFieldCount,Is.Zero);
        }
        [UnityTest] public IEnumerator EmberDestroyedSourceIsCleanedEvenDuringPause()
        {
            Create(false);yield return null;skill.Step(5);Object.DestroyImmediate(source);
            Assert.DoesNotThrow(()=>skill.Step(0));Assert.That(((MageWanderingEmbersSkill)skill).ActiveEmberCount,Is.Zero);
        }
        [UnityTest] public IEnumerator FrostResetDuringPauseClearsImmediately()
        {
            Create(true);yield return null;skill.Step(6);source.Running=false;
            skill.Step(100);Assert.That(((MageFrostFieldSkill)skill).ActiveFieldCount,Is.EqualTo(1));
            source.RequestReset();Assert.That(((MageFrostFieldSkill)skill).ActiveFieldCount,Is.Zero);
        }
        private void Create(bool useFrost)
        {
            owner=new GameObject("Mage lifecycle owner");owner.transform.position=new Vector3(3300,3300);
            inventory=owner.AddComponent<SkillInventory>();source=owner.AddComponent<MageLifecycleSource>();
            skill=useFrost ? (AutoSkillBehaviour)owner.AddComponent<MageFrostFieldSkill>() : owner.AddComponent<MageWanderingEmbersSkill>();
            definition=ScriptableObject.CreateInstance<SkillDefinition>();
            var effects=useFrost
                ? "{\"effectId\":\"damage\",\"value\":10},{\"effectId\":\"interval\",\"value\":6},{\"effectId\":\"search_radius\",\"value\":5},{\"effectId\":\"field_count\",\"value\":1},{\"effectId\":\"radius\",\"value\":1.5},{\"effectId\":\"duration\",\"value\":3},{\"effectId\":\"tick_interval\",\"value\":0.5},{\"effectId\":\"slow_fraction\",\"value\":0.3}"
                : "{\"effectId\":\"damage\",\"value\":30},{\"effectId\":\"interval\",\"value\":5},{\"effectId\":\"ember_count\",\"value\":1},{\"effectId\":\"radius\",\"value\":1},{\"effectId\":\"lifetime\",\"value\":6}";
            var level="{\"description\":\"test\",\"effects\":["+effects+"]}";
            var levels = new string[SkillDefinition.MaxLevel];
            for (var i = 0; i < levels.Length; i++) levels[i] = level;
            JsonUtility.FromJsonOverwrite("{\"id\":\"mage.lifecycle\",\"levels\":["+string.Join(",",levels)+"]}",definition);
            Assert.That(definition.IsValid,Is.True,"Lifecycle fixture must define all five levels");
            Assert.That(inventory.TryStore(definition,1,out _),Is.True);skill.Configure(inventory,source,definition);skill.SetTargetLayers(1<<30);
            target=new GameObject("Target");target.layer=30;target.transform.position=owner.transform.position+Vector3.right;
            target.AddComponent<CircleCollider2D>().radius=.05f;target.AddComponent<MageLifecycleTarget>();Physics2D.SyncTransforms();
        }
    }
    public sealed class MageLifecycleSource : AutoSkillSource
    {
        public bool Running=true;public override bool CanSimulate=>Running;
    }
    public sealed class MageLifecycleTarget : MonoBehaviour, SoulShift.Combat.IDamageable
    {
        public bool IsAlive=>true;public float CurrentHealth=>1000;public float MaxHealth=>1000;
        public bool TryTakeDamage(SoulShift.Combat.DamageInfo damage)=>damage.IsValid;
    }
}
