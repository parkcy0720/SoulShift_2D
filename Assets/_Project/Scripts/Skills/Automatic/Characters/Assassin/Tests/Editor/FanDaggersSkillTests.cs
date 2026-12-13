using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.AssassinTests
{
    public sealed class DaggerTestSource : AutoSkillSource
    {
        public bool Playing = true;
        public override bool CanSimulate => Playing;
    }

    public sealed class DaggerTestTarget : MonoBehaviour, IDamageable
    {
        public int Hits;
        public float Damage;
        public Action Damaged;
        public bool IsAlive => true;
        public float CurrentHealth => 1000;
        public float MaxHealth => 1000;
        public bool TryTakeDamage(DamageInfo damage)
        {
            if (!damage.IsValid) return false;
            Hits++;
            Damage += damage.Amount;
            Damaged?.Invoke();
            return true;
        }
    }

    public sealed class FanDaggersSkillTests
    {
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Assassin/Skill_Assassin_FanDaggers.asset";
        private readonly List<Object> created = new List<Object>();
        private SkillInventory inventory;
        private DaggerTestSource source;
        private FanDaggersSkill skill;
        private SkillDefinition definition;

        [SetUp]
        public void SetUp()
        {
            var owner = NewObject("Assassin skill owner");
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<DaggerTestSource>();
            skill = owner.AddComponent<FanDaggersSkill>();
            definition = Object.Instantiate(SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(AssetPath));
            Assert.That(definition, Is.Not.Null);
            created.Add(definition);
            skill.Configure(inventory, source, definition);
            skill.SetTargetLayers(1);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear(); SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Cleanup();
        }

        [Test] public void PositionQuery_BeforeCastAndAfterResetIsSafe()
        {
            Assert.That(skill.TryGetPosition(0, out _), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => skill.GetPosition(0));
            inventory.Acquire(definition, out _);
            skill.Step(2.5f);
            Assert.That(skill.TryGetPosition(0, out var position), Is.True);
            Assert.That(position, Is.EqualTo((Vector2)source.transform.position));
            Assert.That(skill.TryGetPosition(-1, out _), Is.False);
            Assert.That(skill.TryGetPosition(skill.ActiveCount, out _), Is.False);
            source.RequestReset();
            Assert.That(skill.TryGetPosition(0, out _), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => skill.GetPosition(0));
        }

        [TestCase(1, 4, 1, 30f)]
        [TestCase(2, 5, 1, 34.5f)]
        [TestCase(3, 6, 2, 39f)]
        [TestCase(4, 7, 2, 43.5f)]
        [TestCase(5, 8, 3, 48f)]
        public void LegacyFixtureContainsSpecGrowth(int level, int count, int pierce, float damage)
        {
            Assert.That(definition.IsValid, Is.True);
            Assert.That(definition.Id, Is.EqualTo("assassin.fan_daggers"));
            Assert.That(Value(level, "damage"), Is.EqualTo(damage).Within(0.0001));
            Assert.That(Value(level, "count"), Is.EqualTo(count));
            Assert.That(Value(level, "pierce"), Is.EqualTo(pierce));
            Assert.That(Value(level, "interval"), Is.EqualTo(2.5));
            Assert.That(Value(level, "range"), Is.EqualTo(5));
        }

        [TestCase(1, 4)]
        [TestCase(3, 6)]
        [TestCase(5, 8)]
        public void EmitsEvenRadialDirectionsWithoutTargets(int level, int count)
        {
            inventory.TryStore(definition, level, out _);
            skill.Step(2.49f);
            Assert.That(skill.ActiveCount, Is.Zero);
            skill.Step(0.02f);
            Assert.That(skill.ActiveCount, Is.EqualTo(count));
            skill.Step(0.1f);
            for (var i = 0; i < count; i++)
            {
                var radians = (360f * i / count) * Mathf.Deg2Rad;
                var expected = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * 0.8f;
                Assert.That(Vector2.Distance(skill.GetPosition(i), expected), Is.LessThan(0.0001));
            }
        }

        [TestCase(1, 1, 30f)]
        [TestCase(3, 2, 39f)]
        [TestCase(5, 3, 48f)]
        public void PierceLimitsDistinctTargetsPerDagger(int level, int maxTargets, float damage)
        {
            var targets = new List<DaggerTestTarget>();
            for (var i = 0; i < 4; i++) targets.Add(Target("Target " + i, new Vector2(0.75f + 0.5f * i, 0)));
            var child = NewObject("Second collider on first target");
            child.transform.SetParent(targets[0].transform, false);
            child.AddComponent<CircleCollider2D>().radius = 0.05f;
            Physics2D.SyncTransforms();
            inventory.TryStore(definition, level, out _);
            skill.Step(2.5f);
            skill.Step(0.4f);
            for (var i = 0; i < targets.Count; i++)
            {
                Assert.That(targets[i].Hits, Is.EqualTo(i < maxTargets ? 1 : 0), "target " + i);
                Assert.That(targets[i].Damage, Is.EqualTo(i < maxTargets ? damage : 0).Within(0.0001));
            }
        }

        [Test]
        public void RangeStopsBeforeDistantTargetAndRemovesAllDaggers()
        {
            var distant = Target("Outside range", new Vector2(6, 0));
            Physics2D.SyncTransforms();
            inventory.Acquire(definition, out _);
            skill.Step(2.5f);
            skill.Step(1);
            Assert.That(distant.Hits, Is.Zero);
            Assert.That(skill.ActiveCount, Is.Zero);
        }

        [Test]
        public void PauseRetainsPositionsAndCooldown()
        {
            inventory.Acquire(definition, out _);
            skill.Step(2.5f);
            source.Playing = false;
            skill.Step(100);
            Assert.That(skill.ActiveCount, Is.EqualTo(4));
            Assert.That(skill.GetPosition(0), Is.EqualTo(Vector2.zero));
            source.Playing = true;
            skill.Step(0.1f);
            Assert.That(skill.GetPosition(0).x, Is.EqualTo(0.8f).Within(0.0001));
        }

        [Test]
        public void ResetAndSkillLossImmediatelyRemoveExistingDaggers()
        {
            inventory.Acquire(definition, out _);
            skill.Step(2.5f);
            source.RequestReset();
            Assert.That(skill.ActiveCount, Is.Zero);
            skill.Step(2.5f);
            Assert.That(skill.ActiveCount, Is.EqualTo(4));
            inventory.ResetInventory();
            Assert.That(skill.ActiveCount, Is.Zero);
            skill.Step(10);
            Assert.That(skill.ActiveCount, Is.Zero);
        }

        [Test]
        public void ResetFromDamageCallbackAbortsRemainingOldVolley()
        {
            var first = Target("First target", new Vector2(0.75f, 0));
            var second = Target("Second target", new Vector2(1.5f, 0));
            first.Damaged = source.RequestReset;
            Physics2D.SyncTransforms();
            inventory.TryStore(definition, 5, out _);
            skill.Step(2.5f);
            skill.Step(0.3f);
            Assert.That(first.Hits, Is.EqualTo(1));
            Assert.That(second.Hits, Is.Zero);
            Assert.That(skill.ActiveCount, Is.Zero);
        }

        [Test]
        public void InvalidSkillSpecificDataDoesNotLaunchPartialVolley()
        {
            inventory.Acquire(definition, out _);
            var serialized = new SerializedObject(definition);
            var effects = serialized.FindProperty("levels").GetArrayElementAtIndex(0).FindPropertyRelative("effects");
            for (var i = 0; i < effects.arraySize; i++)
                if (effects.GetArrayElementAtIndex(i).FindPropertyRelative("effectId").stringValue == "count")
                    effects.GetArrayElementAtIndex(i).FindPropertyRelative("value").floatValue = 4.5f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            skill.Step(2.5f);
            Assert.That(skill.ActiveCount, Is.Zero);
        }

        [Test]
        public void ReconfigureUsesNewSourceOriginAndOwner()
        {
            inventory.Acquire(definition, out _);
            skill.Step(2.5f);
            var other = NewObject("New source");
            other.transform.position = new Vector3(10, 10, 0);
            var newSource = other.AddComponent<DaggerTestSource>();
            skill.Configure(inventory, newSource, definition);
            Assert.That(skill.ActiveCount, Is.Zero);
            skill.Step(2.5f);
            Assert.That(skill.GetPosition(0), Is.EqualTo(new Vector2(10, 10)));
        }

        private float Value(int level, string key)
        {
            Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
            foreach (var effect in data.Effects) if (effect.EffectId == key) return effect.Value;
            Assert.Fail("Missing effect " + key);
            return 0;
        }

        private DaggerTestTarget Target(string name, Vector2 position)
        {
            var go = NewObject(name);
            go.transform.position = position;
            go.AddComponent<CircleCollider2D>().radius = 0.05f;
            return go.AddComponent<DaggerTestTarget>();
        }

        private GameObject NewObject(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }
    }
}
