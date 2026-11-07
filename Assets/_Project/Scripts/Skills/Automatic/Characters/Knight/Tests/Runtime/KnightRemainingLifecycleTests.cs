using System.Collections;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class KnightRemainingLifecycleTests
    {
        [UnityTest] public IEnumerator Orbit_DisableImmediatelyDropsOldRecipientCooldown()
        {
            var root=new GameObject("Orbit lifecycle");var target=new GameObject("Recipient");
            var definition=Definition();
            try
            {
                var inventory=root.AddComponent<SkillInventory>();inventory.TryStore(definition,1,out _);
                var source=root.AddComponent<KnightLifecycleSource>();
                var skill=root.AddComponent<OrbitingSwordsSkill>();skill.Configure(inventory,source,definition);
                target.transform.position=new Vector2(1.5f,0);
                target.AddComponent<CircleCollider2D>().radius=.05f;var recipient=target.AddComponent<KnightLifecycleTarget>();
                Physics2D.SyncTransforms();skill.Step(.01f);Assert.That(recipient.Hits,Is.EqualTo(1));
                skill.enabled=false;Assert.That(skill.OrbitAngle,Is.Zero);
                skill.enabled=true;skill.Step(.01f);Assert.That(recipient.Hits,Is.EqualTo(2));
                source.Allowed=false;var angle=skill.OrbitAngle;yield return null;
                Assert.That(skill.OrbitAngle,Is.EqualTo(angle));
            }
            finally{Object.DestroyImmediate(root);Object.DestroyImmediate(target);Object.DestroyImmediate(definition);}
        }
        [UnityTest] public IEnumerator Orbit_DestroyedSeparateSourceClearsEvenWithZeroDelta()
        {
            var root=new GameObject("Orbit lifecycle");var sourceRoot=new GameObject("Separate source");var definition=Definition();
            try
            {
                var inventory=root.AddComponent<SkillInventory>();inventory.TryStore(definition,1,out _);
                var source=sourceRoot.AddComponent<KnightLifecycleSource>();
                var skill=root.AddComponent<OrbitingSwordsSkill>();skill.Configure(inventory,source,definition);
                skill.Step(.1f);Assert.That(skill.OrbitAngle,Is.GreaterThan(0));
                Object.Destroy(sourceRoot);yield return null;
                skill.Step(0);Assert.That(skill.OrbitAngle,Is.Zero);
            }
            finally{Object.DestroyImmediate(root);if(sourceRoot!=null)Object.DestroyImmediate(sourceRoot);Object.DestroyImmediate(definition);}
        }
        private static SkillDefinition Definition()
        {
            var definition=ScriptableObject.CreateInstance<SkillDefinition>();
            var level="{\"effects\":[{\"effectId\":\"interval\",\"value\":0.8},{\"effectId\":\"damage\",\"value\":20},{\"effectId\":\"radius\",\"value\":1.5},{\"effectId\":\"rehit_interval\",\"value\":0.8},{\"effectId\":\"angular_speed\",\"value\":180},{\"effectId\":\"count\",\"value\":1}]}";
            JsonUtility.FromJsonOverwrite("{\"id\":\"orbit.lifecycle\",\"levels\":["+string.Join(",",System.Linq.Enumerable.Repeat(level, SkillDefinition.MaxLevel))+"]}",definition);
            return definition;
        }
    }
    public sealed class KnightLifecycleSource:AutoSkillSource {public bool Allowed=true;public override bool CanSimulate=>Allowed;}
    public sealed class KnightLifecycleTarget:MonoBehaviour,IDamageable
    {
        public int Hits;public bool IsAlive=>true;public float CurrentHealth=>1000;public float MaxHealth=>1000;
        public bool TryTakeDamage(DamageInfo info){Hits++;return true;}
    }
}
