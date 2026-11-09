using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.AssassinTests
{
    public sealed class RemainingAssassinRuntimeSource : AutoSkillSource
    {
        public bool Playing;
        public override bool CanSimulate => Playing;
    }
    public sealed class MarkRuntimeTarget : MonoBehaviour, IDamageable, ISkillDeathNotifier
    {
        private Action<Vector2> died;
        public int Subscribers => died?.GetInvocationList().Length ?? 0;
        public event Action<Vector2> SkillDied { add { died += value; } remove { died -= value; } }
        public event Action SkillDeathInvalidated;
        private void OnDisable() => SkillDeathInvalidated?.Invoke();
        public bool IsAlive => true;
        public float CurrentHealth => 1000;
        public float MaxHealth => 1000;
        public bool TryTakeDamage(DamageInfo damage) => true;
        public void Notify() => died?.Invoke(transform.position);
    }
    public sealed class RemainingAssassinLifecycleTests
    {
        private readonly List<Object> created = new List<Object>();
        private GameObject owner;
        private SkillInventory inventory;
        private RemainingAssassinRuntimeSource source;
        [SetUp] public void SetUp()
        {
            owner = NewObject("Remaining Assassin lifecycle");
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<RemainingAssassinRuntimeSource>();
        }
        [UnityTearDown] public IEnumerator TearDown()
        {
            foreach (var item in created) if (item != null) Object.Destroy(item);
            created.Clear(); yield return null;
        }
        [UnityTest] public IEnumerator DisableMarkUnsubscribesAndClearsQueuedDeath()
        {
            var target = Target(); var skill = Mark();
            yield return null;
            source.Playing = true; Physics2D.SyncTransforms(); skill.Step(6);
            Assert.That(target.Subscribers, Is.EqualTo(1));
            target.Notify(); source.Playing = false;
            skill.enabled = false;
            Assert.That(target.Subscribers, Is.Zero);
            Assert.That(skill.MarkCount, Is.Zero);
            skill.enabled = true; yield return null;
            source.Playing = true; skill.Step(.01f);
            Assert.That(skill.ActiveShardCount, Is.Zero);
        }
        [UnityTest] public IEnumerator OwnerDeactivationUnsubscribesAndReactivationWaitsFullInterval()
        {
            var target = Target(); var skill = Mark();
            yield return null;
            source.Playing = true; Physics2D.SyncTransforms(); skill.Step(6);
            owner.SetActive(false);
            Assert.That(target.Subscribers, Is.Zero);
            source.Playing = false; owner.SetActive(true); yield return null;
            source.Playing = true; skill.Step(5.9f);
            Assert.That(skill.MarkCount, Is.Zero);
            skill.Step(.11f);
            Assert.That(skill.MarkCount, Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator DestroyedSkillReleasesDeathSubscription()
        {
            var target = Target(); var skill = Mark();
            yield return null;
            source.Playing = true; Physics2D.SyncTransforms(); skill.Step(6);
            Object.Destroy(skill); yield return null;
            Assert.That(target.Subscribers, Is.Zero);
            target.Notify();
        }
        [UnityTest] public IEnumerator DestroyingCasterWithPendingDeathClearsStaticTracking()
        {
            var target=Target(); var skill=Mark();
            yield return null;
            source.Playing=true; Physics2D.SyncTransforms(); skill.Step(6);
            target.Notify(); source.Playing=false;
            Assert.That(skill.MarkCount,Is.EqualTo(1));
            Object.Destroy(owner); yield return null;
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
            var set=typeof(DeathMarkSkill).GetField("allMarks",flags).GetValue(null);
            Assert.That(set.GetType().GetProperty("Count").GetValue(set),Is.EqualTo(0),"Real runtime destruction releases pending-death tracking.");
        }
        [UnityTest] public IEnumerator DestroyedSeparateSourceReleasesDeathSubscription()
        {
            var target=Target(); var skill=Mark();
            var separate=NewObject("Separate skill source");
            var separateSource=separate.AddComponent<RemainingAssassinRuntimeSource>();
            var definition=Definition("separate.mark",6,new Dictionary<string,float>{{"duration",5},{"range",2},{"marks",2},{"shards",3}});
            inventory.TryStore(definition,1,out _); skill.Configure(inventory,separateSource,definition);
            yield return null;
            separateSource.Playing=true; Physics2D.SyncTransforms(); skill.Step(6);
            Assert.That(target.Subscribers,Is.EqualTo(1));
            Object.Destroy(separate); yield return null;
            skill.Step(0);
            Assert.That(target.Subscribers,Is.Zero);
            Assert.That(skill.MarkCount,Is.Zero);
        }
        [UnityTest] public IEnumerator TargetDisableAndReenableInvalidatesBeforeNextCasterStep()
        {
            var target=Target(); var skill=Mark();
            yield return null;
            source.Playing=true; Physics2D.SyncTransforms(); skill.Step(6);
            Assert.That(target.Subscribers,Is.EqualTo(1));
            target.gameObject.SetActive(false); target.gameObject.SetActive(true);
            Assert.That(skill.MarkCount,Is.Zero);
            Assert.That(target.Subscribers,Is.Zero);
            target.Notify(); skill.Step(.01f);
            Assert.That(skill.ActiveShardCount,Is.Zero);
            skill.Step(6); Assert.That(skill.MarkCount,Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator DisableShadowClearsPendingSequence()
        {
            Target();
            var target2 = Target(); target2.transform.position = new Vector3(1, 0);
            var skill = owner.AddComponent<ShadowPursuitSkill>();
            var definition = Definition("shadow.runtime", 5, new Dictionary<string, float>
                { {"range",4}, {"targets",3}, {"clones",1} });
            inventory.TryStore(definition,1,out _); skill.Configure(inventory,source,definition); skill.SetTargetLayers(1);
            yield return null;
            source.Playing = true; Physics2D.SyncTransforms(); skill.Step(5);
            Assert.That(skill.PendingStrikes, Is.GreaterThan(0));
            source.Playing = false; skill.enabled = false;
            Assert.That(skill.PendingStrikes, Is.Zero);
            skill.enabled = true; yield return null;
            source.Playing = true; skill.Step(4.9f);
            Assert.That(skill.PendingStrikes, Is.Zero);
        }
        private DeathMarkSkill Mark()
        {
            var skill = owner.AddComponent<DeathMarkSkill>();
            skill.SetRefreshPolicy(DeathMarkRefreshPolicy.KeepExisting);
            var definition = Definition("mark.runtime", 6, new Dictionary<string, float>
                { {"duration",5}, {"range",2}, {"marks",2}, {"shards",3} });
            inventory.TryStore(definition,1,out _); skill.Configure(inventory,source,definition); skill.SetTargetLayers(1); return skill;
        }
        private SkillDefinition Definition(string id, float interval, Dictionary<string,float> effects)
        {
            var definition = ScriptableObject.CreateInstance<SkillDefinition>(); created.Add(definition);
            var fields = new List<string> { "{\"effectId\":\"damage\",\"value\":30}", "{\"effectId\":\"interval\",\"value\":"+interval.ToString(System.Globalization.CultureInfo.InvariantCulture)+"}" };
            foreach (var effect in effects) fields.Add("{\"effectId\":\""+effect.Key+"\",\"value\":"+effect.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)+"}");
            var level="{\"description\":\"fixture\",\"effects\":["+string.Join(",",fields)+"]}";
            JsonUtility.FromJsonOverwrite("{\"id\":\""+id+"\",\"levels\":["+string.Join(",",System.Linq.Enumerable.Repeat(level, SkillDefinition.MaxLevel))+"]}",definition);
            Assert.That(definition.IsValid, Is.True); return definition;
        }
        private MarkRuntimeTarget Target()
        {
            var go=NewObject("Marked runtime target"); go.transform.position=new Vector3(.5f,0);
            go.AddComponent<CircleCollider2D>().radius=.02f; return go.AddComponent<MarkRuntimeTarget>();
        }
        private GameObject NewObject(string name) { var go=new GameObject(name); created.Add(go); return go; }
    }
}
