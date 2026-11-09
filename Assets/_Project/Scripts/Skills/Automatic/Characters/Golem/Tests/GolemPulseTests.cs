using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class GolemPulseTests
    {
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Golem/Skill_GolemEarthPulse.asset";
        private readonly List<GameObject> objects = new List<GameObject>();
        private SkillInventory inventory;
        private GolemPulseTestSource source;
        private GolemPulseSkill skill;
        private SkillDefinition definition;
        private static readonly Vector2 Origin = new Vector2(1500f, 1500f);

        [SetUp]
        public void SetUp()
        {
            var owner = Create("Golem");
            owner.transform.position = Origin;
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<GolemPulseTestSource>();
            skill = owner.AddComponent<GolemPulseSkill>();
            definition = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(AssetPath);
            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.IsValid, Is.True);
            skill.Configure(inventory, source, definition);
            skill.SetTargetLayers(1 << 30);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = objects.Count - 1; i >= 0; i--)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear(); SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Cleanup();
        }

        [TestCase(1, 35f, 2.5f, 1)]
        [TestCase(2, 40.25f, 2.75f, 1)]
        [TestCase(3, 45.5f, 3f, 2)]
        [TestCase(4, 50.75f, 3.25f, 2)]
        [TestCase(5, 56f, 3.5f, 3)]
        public void FiveLevelProfile_AppliesDamageRadiusAndPulseCount(int level, float damage, float radius, int count)
        {
            Own(level);
            var inside = Target(Vector2.right * (radius - 0.25f));
            var outside = Target(Vector2.right * (radius + 0.25f));
            Physics2D.SyncTransforms();
            skill.Step(5f);
            Assert.That(inside.Hits.Count, Is.EqualTo(1), "new repetitions must not consume the initial frame's dt");
            skill.Step(0.4f);
            skill.Step(0.4f);
            Assert.That(inside.Hits.Count, Is.EqualTo(count));
            foreach (var hit in inside.Hits)
            {
                Assert.That(hit.Amount, Is.EqualTo(damage).Within(0.001f));
                Assert.That(hit.Source, Is.SameAs(source.gameObject));
            }
            Assert.That(outside.Hits, Is.Empty);
        }

        [Test]
        public void MultiColliderRecipientIsHitOncePerPulse()
        {
            Own(5);
            var target = Target(Vector2.right);
            var child = Create("ExtraCollider");
            child.layer = 30;
            child.transform.SetParent(target.transform, false);
            child.AddComponent<CircleCollider2D>().radius = 0.05f;
            Physics2D.SyncTransforms();
            skill.Step(5f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            skill.Step(0.4f);
            Assert.That(target.Hits.Count, Is.EqualTo(2));
        }

        [Test]
        public void RepetitionWaitsFullPointFourSeconds()
        {
            Own(3);
            var target = Target(Vector2.right);
            Physics2D.SyncTransforms();
            skill.Step(5f);
            skill.Step(0.2f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            skill.Step(0.2f);
            Assert.That(target.Hits.Count, Is.EqualTo(2));
        }

        [Test]
        public void PauseFreezesRepeatedPulses()
        {
            Own(5);
            var target = Target(Vector2.right);
            Physics2D.SyncTransforms();
            skill.Step(5f);
            source.Running = false;
            skill.Step(100f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            source.Running = true;
            skill.Step(0.4f);
            Assert.That(target.Hits.Count, Is.EqualTo(2));
        }

        [Test]
        public void LongFrameEmitsOnlyOneRepetition()
        {
            Own(5);
            var target = Target(Vector2.right);
            Physics2D.SyncTransforms();
            skill.Step(5f);
            skill.Step(1f);
            Assert.That(target.Hits.Count, Is.EqualTo(2));
            skill.Step(0.4f);
            Assert.That(target.Hits.Count, Is.EqualTo(3));
        }

        [Test]
        public void LossBetweenPulsesRemovesWholeSequence()
        {
            Own(5);
            var target = Target(Vector2.right);
            Physics2D.SyncTransforms();
            skill.Step(5f);
            inventory.ResetInventory();
            skill.Step(10f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
        }

        [Test]
        public void ResetDuringDamageAbortsRemainingRecipientsAndRepetitions()
        {
            Own(5);
            var first = Target(Vector2.right * 0.5f);
            var second = Target(Vector2.right);
            first.OnHit = source.RequestReset;
            Physics2D.SyncTransforms();
            skill.Step(5f);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            Assert.That(second.Hits, Is.Empty);
            skill.Step(0.4f);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            Assert.That(second.Hits, Is.Empty);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void KnockbackReceiverIsRequestedDistanceOneWithoutChangingDamage(bool accepts)
        {
            Own(1);
            var target = Target(Vector2.right);
            var receiver = target.gameObject.AddComponent<GolemKnockbackTestReceiver>();
            receiver.Accepts = accepts;
            Physics2D.SyncTransforms();
            skill.Step(5f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            Assert.That(receiver.Requests, Is.EqualTo(1));
            Assert.That(receiver.Distance, Is.EqualTo(1f));
            Assert.That(receiver.Direction, Is.EqualTo(Vector2.right));
            Assert.That((Vector2)target.transform.position, Is.EqualTo(Origin + Vector2.right));
        }

        [Test]
        public void KnockbackCallbackResetAbortsRemainingRecipients()
        {
            Own(5);
            var first = Target(Vector2.right * 0.5f);
            var receiver = first.gameObject.AddComponent<GolemKnockbackTestReceiver>();
            receiver.OnRequest = source.RequestReset;
            var second = Target(Vector2.right);
            Physics2D.SyncTransforms();
            skill.Step(5f);
            Assert.That(receiver.Requests, Is.EqualTo(1));
            Assert.That(second.Hits, Is.Empty);
            skill.Step(0.4f);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
        }

        [Test]
        public void DeadTargetReceivesNoKnockbackRequest()
        {
            Own(1);
            var target = Target(Vector2.right);
            var receiver = target.gameObject.AddComponent<GolemKnockbackTestReceiver>();
            target.OnHit = () => target.Alive = false;
            Physics2D.SyncTransforms();
            skill.Step(5f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            Assert.That(receiver.Requests, Is.Zero);
        }

        [Test]
        public void LevelUpBetweenRepetitionsDoesNotChangeCapturedDamage()
        {
            Own(3);
            var target = Target(Vector2.right);
            Physics2D.SyncTransforms();
            skill.Step(5f);
            Assert.That(inventory.Acquire(definition, out _), Is.EqualTo(SkillAcquisitionResult.LeveledUp));
            skill.Step(0.4f);
            Assert.That(target.Hits.Count, Is.EqualTo(2));
            Assert.That(target.Hits[1].Amount, Is.EqualTo(45.5f).Within(0.001f));
        }

        [Test]
        public void RepetitionUsesCurrentCasterPosition()
        {
            Own(3);
            var oldTarget = Target(Vector2.right);
            var newTarget = Target(Vector2.right * 11f);
            Physics2D.SyncTransforms();
            skill.Step(5f);
            source.transform.position = Origin + Vector2.right * 10f;
            Physics2D.SyncTransforms();
            skill.Step(0.4f);
            Assert.That(oldTarget.Hits.Count, Is.EqualTo(1));
            Assert.That(newTarget.Hits.Count, Is.EqualTo(1));
        }

        [Test]
        public void OptionalRingPausesAndClearsImmediatelyOnReset()
        {
            Own(1);
            var line = Create("PulseRing").AddComponent<LineRenderer>();
            typeof(GolemPulseSkill).GetField("pulseRing", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(skill, line);
            skill.Step(5f);
            Assert.That(line.enabled, Is.True);
            Assert.That(line.loop, Is.True);
            Assert.That(line.positionCount, Is.EqualTo(32));
            source.Running = false;
            skill.Step(100f);
            Assert.That(line.enabled, Is.True);
            source.RequestReset();
            Assert.That(line.enabled, Is.False);
            Assert.That(line.positionCount, Is.Zero);
        }

        [Test]
        public void IncompleteProfileDoesNotApplyPartialPulse()
        {
            var incomplete = Object.Instantiate(definition);
            try
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(incomplete)
                    .Replace("pulse_count", "unconfigured_count"), incomplete);
                Assert.That(inventory.TryStore(incomplete, 1, out _), Is.True);
                skill.Configure(inventory, source, incomplete);
                var target = Target(Vector2.right);
                Physics2D.SyncTransforms();
                skill.Step(5f);
                Assert.That(target.Hits, Is.Empty);
            }
            finally { Object.DestroyImmediate(incomplete); }
        }

        [Test]
        public void ExcludesOwnerDeadDisabledAndWrongLayerTargets()
        {
            Own(1);
            source.gameObject.layer = 30;
            var self = source.gameObject.AddComponent<GolemPulseTestTarget>();
            source.gameObject.AddComponent<CircleCollider2D>().radius = 0.05f;
            var dead = Target(Vector2.right * 0.5f);
            dead.Alive = false;
            var disabled = Target(Vector2.right * 0.75f);
            disabled.enabled = false;
            var wrongLayer = Target(Vector2.left);
            wrongLayer.gameObject.layer = 29;
            var valid = Target(Vector2.right);
            Physics2D.SyncTransforms();
            skill.Step(5f);
            Assert.That(self.Hits, Is.Empty);
            Assert.That(dead.Hits, Is.Empty);
            Assert.That(disabled.Hits, Is.Empty);
            Assert.That(wrongLayer.Hits, Is.Empty);
            Assert.That(valid.Hits.Count, Is.EqualTo(1));
        }

        [TestCase(1f, 0f)]
        [TestCase(-1f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(0f, -1f)]
        public void MapArea_AllPulsesExcludeOutsideDamageAndKnockback(float x, float y)
        {
            Own(5);
            source.PlayableArea = new Rect(Origin - Vector2.one, Vector2.one * 2);
            var direction = new Vector2(x, y);
            var inside = Target(direction * 0.5f);
            var outside = Target(direction * 1.2f);
            outside.GetComponent<CircleCollider2D>().radius = 0.5f;
            var insideReceiver = inside.gameObject.AddComponent<GolemKnockbackTestReceiver>();
            var outsideReceiver = outside.gameObject.AddComponent<GolemKnockbackTestReceiver>();
            Physics2D.SyncTransforms();
            skill.Step(5);
            skill.Step(0.4f);
            skill.Step(0.4f);
            Assert.That(inside.Hits.Count, Is.EqualTo(3));
            Assert.That(insideReceiver.Requests, Is.EqualTo(3));
            Assert.That(outside.Hits, Is.Empty);
            Assert.That(outsideReceiver.Requests, Is.Zero);
        }

        [Test] public void MapArea_RechecksTargetPositionForEachPulse()
        {
            Own(5);
            source.PlayableArea = new Rect(Origin - Vector2.one, Vector2.one * 2);
            var target = Target(Vector2.right * 0.5f);
            Physics2D.SyncTransforms();
            skill.Step(5);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            target.transform.position = Origin + Vector2.right * 1.2f;
            Physics2D.SyncTransforms();
            skill.Step(0.4f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            target.transform.position = Origin + Vector2.right * 0.5f;
            Physics2D.SyncTransforms();
            skill.Step(0.4f);
            Assert.That(target.Hits.Count, Is.EqualTo(2));
        }

        private void Own(int level) => Assert.That(inventory.TryStore(definition, level, out _), Is.True);
        private GameObject Create(string name)
        {
            var obj = new GameObject(name);
            objects.Add(obj);
            return obj;
        }
        private GolemPulseTestTarget Target(Vector2 offset)
        {
            var obj = Create("PulseTarget");
            obj.layer = 30;
            obj.transform.position = Origin + offset;
            obj.AddComponent<CircleCollider2D>().radius = 0.05f;
            return obj.AddComponent<GolemPulseTestTarget>();
        }
    }

    public sealed class GolemPulseTestSource : AutoSkillSource
    {
        public bool Running = true;
        public Rect? PlayableArea;
        public override bool CanSimulate => Running;
        public override bool TryGetPlayableArea(out Rect area)
        {
            area = PlayableArea ?? default;
            return PlayableArea.HasValue;
        }
    }

    public sealed class GolemPulseTestTarget : MonoBehaviour, IDamageable
    {
        public bool Alive = true;
        public Action OnHit;
        public readonly List<DamageInfo> Hits = new List<DamageInfo>();
        public bool IsAlive => Alive;
        public float CurrentHealth => Alive ? 1000f : 0f;
        public float MaxHealth => 1000f;
        public bool TryTakeDamage(DamageInfo damage)
        {
            if (!Alive || !damage.IsValid) return false;
            Hits.Add(damage);
            OnHit?.Invoke();
            return true;
        }
    }

    public sealed class GolemKnockbackTestReceiver : MonoBehaviour, ISkillKnockbackReceiver
    {
        public bool Accepts = true;
        public int Requests;
        public Vector2 Direction;
        public float Distance;
        public Action OnRequest;
        public bool TryKnockback(Vector2 direction, float distance)
        {
            Requests++;
            Direction = direction;
            Distance = distance;
            OnRequest?.Invoke();
            return Accepts;
        }
    }
}
