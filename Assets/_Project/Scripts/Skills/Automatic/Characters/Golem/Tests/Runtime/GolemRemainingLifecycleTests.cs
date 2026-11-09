using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class GolemRemainingLifecycleTests
    {
        private readonly List<Object> cleanup = new List<Object>();
        private SkillInventory inventory;
        private GolemLifecycleSource source;
        private BoulderThrowSkill boulder;
        private SeismicDiveSkill dive;
        private GolemLifecycleLeapReceiver receiver;

        [SetUp] public void SetUp()
        {
            var owner = Create("GolemLifecycleOwner");
            var sourceObject = Create("GolemLifecycleSource");
            sourceObject.transform.position = new Vector3(1700, 1700);
            inventory = owner.AddComponent<SkillInventory>();
            source = sourceObject.AddComponent<GolemLifecycleSource>();
            boulder = owner.AddComponent<BoulderThrowSkill>();
            dive = owner.AddComponent<SeismicDiveSkill>();
            receiver = owner.AddComponent<GolemLifecycleLeapReceiver>();
            var target = Create("GolemLifecycleTarget");
            target.layer = 30;
            target.transform.position = source.transform.position + Vector3.right;
            target.AddComponent<CircleCollider2D>().radius = .05f;
            target.AddComponent<GolemLifecycleTarget>();
            var rockDefinition = Definition("lifecycle.rock", "boulder_count", 4);
            var diveDefinition = Definition("lifecycle.dive", "stun_duration", 8);
            inventory.TryStore(rockDefinition, 1, out _);
            inventory.TryStore(diveDefinition, 1, out _);
            boulder.Configure(inventory, source, rockDefinition);
            dive.Configure(inventory, source, diveDefinition);
            boulder.SetTargetLayers(1 << 30); dive.SetTargetLayers(1 << 30);
            dive.SetLeapReceiver(receiver);
            Physics2D.SyncTransforms();
            boulder.Step(4); dive.Step(8);
            Assert.That(boulder.ActiveBoulderCount, Is.EqualTo(1));
            Assert.That(dive.IsLeaping, Is.True);
            source.Running = false;
        }

        [TearDown] public void TearDown()
        {
            for (var i = cleanup.Count - 1; i >= 0; i--)
                if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
            cleanup.Clear();
        }

        [UnityTest] public IEnumerator DisablingSkillsImmediatelyClearsFlightsAndCancelsMovement()
        {
            boulder.enabled = false; dive.enabled = false;
            Assert.That(boulder.ActiveBoulderCount, Is.Zero);
            Assert.That(dive.IsLeaping, Is.False);
            Assert.That(receiver.Operation.Cancels, Is.EqualTo(1));
            yield return null;
        }

        [UnityTest] public IEnumerator DestroyingSourceCleansBothSkillsEvenAtZeroDelta()
        {
            Object.Destroy(source.gameObject);
            yield return null;
            boulder.Step(0); dive.Step(0);
            Assert.That(boulder.ActiveBoulderCount, Is.Zero);
            Assert.That(dive.IsLeaping, Is.False);
            Assert.That(receiver.Operation.Cancels, Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator DestroyingSkillCancelsMovementExactlyOnce()
        {
            Object.Destroy(dive);
            yield return null;
            Assert.That(receiver.Operation.Cancels, Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator DisabledMovementAdapterCancelsWithoutWaitingForLanding()
        {
            receiver.enabled = false;
            source.Running = true;
            dive.Step(.1f);
            Assert.That(receiver.Operation.Cancels, Is.EqualTo(1));
            Assert.That(dive.IsLeaping, Is.False);
            yield return null;
        }

        private GameObject Create(string name) { var obj = new GameObject(name); cleanup.Add(obj); return obj; }
        private SkillDefinition Definition(string id, string extra, float interval)
        {
            var definition = ScriptableObject.CreateInstance<SkillDefinition>(); cleanup.Add(definition);
            var level = "{\"effects\":[{\"effectId\":\"damage\",\"value\":50},{\"effectId\":\"interval\",\"value\":"
                + interval + "},{\"effectId\":\"range\",\"value\":5},{\"effectId\":\"radius\",\"value\":2},{\"effectId\":\""
                + extra + "\",\"value\":1}]}";
            JsonUtility.FromJsonOverwrite("{\"id\":\"" + id + "\",\"levels\":[" + string.Join(",", System.Linq.Enumerable.Repeat(level, SkillDefinition.MaxLevel)) + "]}", definition);
            return definition;
        }
    }

    public sealed class GolemLifecycleSource : AutoSkillSource
    { public bool Running = true; public override bool CanSimulate => Running; }
    public sealed class GolemLifecycleTarget : MonoBehaviour, SoulShift.Combat.IDamageable
    {
        public bool IsAlive => true;
        public float CurrentHealth => 1000;
        public float MaxHealth => 1000;
        public bool TryTakeDamage(SoulShift.Combat.DamageInfo damage) => damage.IsValid;
    }
    public sealed class GolemLifecycleLeapReceiver : MonoBehaviour, ISkillLeapReceiver
    {
        public GolemLifecycleLeapOperation Operation;
        public bool TryBeginLeap(Vector2 destination, out ISkillLeapOperation operation)
        { Operation = new GolemLifecycleLeapOperation(); operation = Operation; return true; }
    }
    public sealed class GolemLifecycleLeapOperation : ISkillLeapOperation
    {
        public int Cancels;
        public SkillLeapProgress Advance(float deltaTime, out Vector2 landingPosition)
        { landingPosition = default; return SkillLeapProgress.Pending; }
        public void Cancel() { Cancels++; }
    }
}
