using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class RemainingKnightSkillTests
    {
        private readonly List<GameObject> created = new List<GameObject>();
        private GameObject owner;
        private RemainingKnightSource source;
        private SkillInventory inventory;
        [SetUp] public void Setup()
        {
            owner = Make(Vector2.zero); source = owner.AddComponent<RemainingKnightSource>();
            inventory = owner.AddComponent<SkillInventory>();
        }
        [TearDown] public void Cleanup()
        { for (var i=created.Count-1;i>=0;i--) if(created[i]!=null) Object.DestroyImmediate(created[i]); created.Clear(); SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Cleanup(); }

        [TestCase(1,35f,2)] [TestCase(2,40.25f,2)] [TestCase(3,45.5f,3)]
        [TestCase(4,50.75f,3)] [TestCase(5,56f,4)]
        public void Falling_ConfirmedLevelsDistinctCentersAndDamage(int level,float damage,int count)
        {
            var skill = Configure<FallingSwordsSkill>("FallingSwords",level);
            var targets = new List<RemainingKnightTarget>();
            for(var i=0;i<5;i++) {var a=i*72f*Mathf.Deg2Rad;targets.Add(Target(new Vector2(Mathf.Cos(a),Mathf.Sin(a))*3.5f));}
            Physics2D.SyncTransforms(); skill.Step(4f);
            var hit=0;
            foreach(var t in targets) if(t.Hits>0) {hit++; Assert.That(t.Damage,Is.EqualTo(damage).Within(.001f));}
            Assert.That(hit,Is.EqualTo(count));
        }
        [TestCase(1,20f)] [TestCase(2,23f)] [TestCase(3,26f)] [TestCase(4,29f)] [TestCase(5,32f)]
        public void Orbit_ConfirmedLevelsAndPerRecipientCooldown(int level,float damage)
        {
            var skill=Configure<OrbitingSwordsSkill>("OrbitingSwords",level);
            var radius=1.5f+(level-1)*.25f;
            var target=Target(new Vector2(radius,0)); target.gameObject.AddComponent<BoxCollider2D>();
            Physics2D.SyncTransforms(); skill.Step(.01f);
            Assert.That(target.Hits,Is.EqualTo(1)); Assert.That(target.Damage,Is.EqualTo(damage).Within(.001f));
            skill.Step(.1f); Assert.That(target.Hits,Is.EqualTo(1));
            skill.Step(2f); Assert.That(target.Hits,Is.EqualTo(2));
        }
        [Test] public void Orbit_DoesNotReplayContactFromBeforeRecipientCooldownExpired()
        {
            var skill=Configure<OrbitingSwordsSkill>("OrbitingSwords",1);
            var target=Target(new Vector2(1.5f,0));Physics2D.SyncTransforms();
            skill.Step(.01f);Assert.That(target.Hits,Is.EqualTo(1));
            skill.Step(.8f);Assert.That(target.Hits,Is.EqualTo(1));
            skill.Step(1.2f);Assert.That(target.Hits,Is.EqualTo(2));
        }
        [Test] public void Orbit_SweepsArcRatherThanOnlyEndpoint_AndDoesNotHitInsideRing()
        {
            var skill=Configure<OrbitingSwordsSkill>("OrbitingSwords",1);
            var arc=Target(new Vector2(0,1.5f)); var center=Target(Vector2.zero);
            Physics2D.SyncTransforms(); skill.Step(1f);
            Assert.That(arc.Hits,Is.EqualTo(1)); Assert.That(center.Hits,Is.Zero);
        }
        [Test] public void Falling_OverlappingSwordsHitPerSword_AndDeduplicateColliders()
        {
            var skill=Configure<FallingSwordsSkill>("FallingSwords",1);
            var a=Target(new Vector2(2,0)); a.gameObject.AddComponent<BoxCollider2D>();
            var b=Target(new Vector2(2.2f,0));
            Physics2D.SyncTransforms(); skill.Step(4);
            Assert.That(a.Hits,Is.EqualTo(2)); Assert.That(b.Hits,Is.EqualTo(2));
        }
        [Test] public void Falling_BoundariesFilterCentersAndDamage()
        {
            var skill=Configure<FallingSwordsSkill>("FallingSwords",1);
            source.Bounded=true; source.Area=new Rect(-2,-2,4,4);
            var inside=Target(new Vector2(2,0)); var outside=Target(new Vector2(2.1f,0));
            Physics2D.SyncTransforms(); skill.Step(4);
            Assert.That(inside.Hits,Is.EqualTo(1)); Assert.That(outside.Hits,Is.Zero);
        }
        [Test] public void Falling_ResetDuringFirstDamageStopsOldBatch()
        {
            var skill=Configure<FallingSwordsSkill>("FallingSwords",1);
            var a=Target(new Vector2(1,0)); var b=Target(new Vector2(3,0));
            a.Damaged=source.RequestReset;
            Physics2D.SyncTransforms(); Assert.DoesNotThrow(()=>skill.Step(4));
            Assert.That(a.Hits,Is.EqualTo(1)); Assert.That(b.Hits,Is.Zero);
        }
        [Test] public void Falling_ReentrantStepDoesNotDoubleCast()
        {
            var skill=Configure<FallingSwordsSkill>("FallingSwords",1);
            var a=Target(new Vector2(1,0)); a.Damaged=()=>skill.Step(4);
            Physics2D.SyncTransforms(); skill.Step(4); Assert.That(a.Hits,Is.EqualTo(1));
        }
        [Test] public void Orbit_PauseFreezesAngle_ResetClearsCooldown_LossStops()
        {
            var skill=Configure<OrbitingSwordsSkill>("OrbitingSwords",1);
            var a=Target(new Vector2(1.5f,0)); Physics2D.SyncTransforms();
            skill.Step(.01f); var angle=skill.OrbitAngle; source.Allowed=false; skill.Step(10);
            Assert.That(skill.OrbitAngle,Is.EqualTo(angle)); Assert.That(a.Hits,Is.EqualTo(1));
            source.Allowed=true; source.RequestReset(); skill.Step(.01f); Assert.That(a.Hits,Is.EqualTo(2));
            inventory.ResetInventory(); skill.Step(2); Assert.That(a.Hits,Is.EqualTo(2));
        }
        [TestCase(1,35f)] [TestCase(2,40.25f)] [TestCase(3,45.5f)]
        public void Falling_ExternalEnemyLevelNeedsNoInventory(int level,float damage)
        {
            source.External=true; source.Level=level;
            var skill=owner.AddComponent<FallingSwordsSkill>();
            skill.Configure(null,source,Definition("FallingSwords"));
            var a=Target(new Vector2(1,0)); Physics2D.SyncTransforms(); skill.Step(4);
            Assert.That(a.Damage,Is.EqualTo(damage).Within(.001f));
        }
        [Test] public void Orbit_ResetDuringDamageStopsOtherRecipients()
        {
            var skill=Configure<OrbitingSwordsSkill>("OrbitingSwords",1);
            var a=Target(new Vector2(1.49f,0)); var b=Target(new Vector2(0,1.5f));
            a.Damaged=source.RequestReset; Physics2D.SyncTransforms();
            Assert.DoesNotThrow(()=>skill.Step(2)); Assert.That(a.Hits+b.Hits,Is.EqualTo(1));
        }
        private T Configure<T>(string name,int level) where T:AutoSkillBehaviour
        {var d=Definition(name); Assert.That(d.IsValid,Is.True);inventory.TryStore(d,level,out _);var s=owner.AddComponent<T>();s.Configure(inventory,source,d);return s;}
        private static SkillDefinition Definition(string name)=>SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(
            "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_"+name+".asset");
        private GameObject Make(Vector2 p){var g=new GameObject("Knight fixture");g.transform.position=p;created.Add(g);return g;}
        private RemainingKnightTarget Target(Vector2 p){var g=Make(p);g.AddComponent<CircleCollider2D>().radius=.05f;return g.AddComponent<RemainingKnightTarget>();}
    }
    public sealed class RemainingKnightSource:AutoSkillSource
    {
        public bool Allowed=true,External,Bounded; public int Level=1;public Rect Area;
        public override bool CanSimulate=>Allowed;
        public override bool UsesExternalSkillLevel=>External;
        public override bool TryGetSkillLevel(out int level){level=Level;return Level>=1 && Level<=3;}
        public override bool TryGetPlayableArea(out Rect area){area=Area;return Bounded;}
    }
    public sealed class RemainingKnightTarget:MonoBehaviour,IDamageable
    {
        public int Hits;public float Damage;public Action Damaged;
        public bool IsAlive=>true;public float CurrentHealth=>1000;public float MaxHealth=>1000;
        public bool TryTakeDamage(DamageInfo info){Hits++;Damage+=info.Amount;Damaged?.Invoke();return true;}
    }
}
