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
    public sealed class MageChainLightningTests
    {
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Mage/Skill_MageChainLightning.asset";
        private readonly List<GameObject> objects = new List<GameObject>();
        private SkillInventory inventory;
        private MageChainTestSource source;
        private MageChainLightningSkill skill;
        private SkillDefinition definition;
        private static readonly Vector2 Origin = new Vector2(1000f, 1000f);

        [SetUp]
        public void SetUp()
        {
            var owner = Create("Mage");
            owner.transform.position = Origin;
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<MageChainTestSource>();
            skill = owner.AddComponent<MageChainLightningSkill>();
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

        [TestCase(1, 20f, 3)]
        [TestCase(2, 23f, 4)]
        [TestCase(3, 26f, 5)]
        [TestCase(4, 29f, 6)]
        [TestCase(5, 32f, 7)]
        public void ProfileLevels_UseDamageGrowthAndInitialStrikePlusTransfers(int level, float damage, int count)
        {
            Own(level);
            var targets = new List<MageChainTestTarget>();
            for (var i = 0; i < 8; i++) targets.Add(Target(new Vector2(1f + i * 2f, 0f)));
            Physics2D.SyncTransforms();
            skill.Step(3f);
            for (var i = 0; i < targets.Count; i++)
            {
                Assert.That(targets[i].Hits.Count, Is.EqualTo(i < count ? 1 : 0), $"target {i}");
                if (i < count)
                {
                    Assert.That(targets[i].Hits[0].Amount, Is.EqualTo(damage * Mathf.Pow(0.9f, i)).Within(0.001f));
                    Assert.That(targets[i].Hits[0].Source, Is.SameAs(source.gameObject));
                }
            }
        }

        [Test]
        public void EachHopChoosesNearestUnvisitedTarget_AndDoesNotHitMultiColliderTwice()
        {
            Own(1);
            var nearest = Target(new Vector2(1f, 0f));
            var child = Create("ExtraCollider");
            child.transform.SetParent(nearest.transform, false);
            child.AddComponent<CircleCollider2D>().radius = 0.05f;
            var second = Target(new Vector2(2f, 0f));
            var third = Target(new Vector2(3f, 0f));
            Physics2D.SyncTransforms();
            skill.Step(3f);
            Assert.That(nearest.Hits.Count, Is.EqualTo(1));
            Assert.That(second.Hits[0].Amount, Is.EqualTo(18f).Within(0.001f));
            Assert.That(third.Hits[0].Amount, Is.EqualTo(16.2f).Within(0.001f));
        }

        [Test]
        public void DoesNotJumpAcrossGapBeyondTransferDistance()
        {
            Own(1);
            var first = Target(new Vector2(1f, 0f));
            var distant = Target(new Vector2(4.5f, 0f));
            Physics2D.SyncTransforms();
            skill.Step(3f);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            Assert.That(distant.Hits, Is.Empty);
        }

        [Test]
        public void RequiresInitialTargetWithinSearchRadius()
        {
            Own(5);
            var target = Target(new Vector2(4.5f, 0f));
            Physics2D.SyncTransforms();
            skill.Step(3f);
            Assert.That(target.Hits, Is.Empty);
        }

        [Test]
        public void ExcludesOwnerDeadDisabledAndWrongLayerRecipients()
        {
            Own(1);
            var self = source.gameObject.AddComponent<MageChainTestTarget>();
            source.gameObject.layer = 30;
            source.gameObject.AddComponent<CircleCollider2D>().radius = 0.05f;
            var dead = Target(new Vector2(0.5f, 0f));
            dead.Alive = false;
            var disabled = Target(new Vector2(0.75f, 0f));
            disabled.enabled = false;
            var wrongLayer = Target(new Vector2(0.8f, 0f));
            wrongLayer.gameObject.layer = 29;
            var valid = Target(new Vector2(1f, 0f));
            Physics2D.SyncTransforms();
            skill.Step(3f);
            Assert.That(self.Hits, Is.Empty);
            Assert.That(dead.Hits, Is.Empty);
            Assert.That(disabled.Hits, Is.Empty);
            Assert.That(wrongLayer.Hits, Is.Empty);
            Assert.That(valid.Hits.Count, Is.EqualTo(1));
        }

        [Test]
        public void PauseRetainsCooldownWithoutFiring()
        {
            Own(1);
            var target = Target(Vector2.right);
            Physics2D.SyncTransforms();
            skill.Step(2f);
            source.Running = false;
            skill.Step(100f);
            Assert.That(target.Hits, Is.Empty);
            source.Running = true;
            skill.Step(1f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
        }

        [Test]
        public void CastRestrictionDuringFirstDamageStopsUnissuedTransfers()
        {
            Own(1);
            var first = Target(Vector2.right);
            var second = Target(Vector2.right * 2f);
            first.OnHit = () => source.Casting = false;
            Physics2D.SyncTransforms();
            skill.Step(3);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            Assert.That(second.Hits, Is.Empty);
            skill.Step(30);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            source.Casting = true;
            first.OnHit = null;
            skill.Step(3);
            Assert.That(second.Hits.Count, Is.EqualTo(1));
        }

        [Test]
        public void ResetDuringFirstDamageAbortsRemainingTransfers_AndRestartsFullCooldown()
        {
            Own(1);
            var first = Target(Vector2.right);
            var second = Target(Vector2.right * 2f);
            first.OnHit = () => source.RequestReset();
            Physics2D.SyncTransforms();
            skill.Step(3f);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            Assert.That(second.Hits, Is.Empty);
            first.OnHit = null;
            skill.Step(2f);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            skill.Step(1f);
            Assert.That(second.Hits.Count, Is.EqualTo(1));
        }

        [Test]
        public void InventoryLossDuringFirstDamageAbortsRemainingTransfers()
        {
            Own(1);
            var first = Target(Vector2.right);
            var second = Target(Vector2.right * 2f);
            first.OnHit = inventory.ResetInventory;
            Physics2D.SyncTransforms();
            skill.Step(3f);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            Assert.That(second.Hits, Is.Empty);
            skill.Step(30f);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
        }

        [Test]
        public void DeadTargetAfterFirstStrikeStillUsesCapturedPositionForTransfer()
        {
            Own(1);
            var first = Target(Vector2.right);
            var second = Target(Vector2.right * 2f);
            first.OnHit = () => Object.DestroyImmediate(first.gameObject);
            Physics2D.SyncTransforms();
            Assert.DoesNotThrow(() => skill.Step(3f));
            Assert.That(second.Hits.Count, Is.EqualTo(1));
        }

        [Test]
        public void OptionalLinePausesAndIsClearedByExplicitRunReset()
        {
            Own(1);
            var line = Create("LightningLine").AddComponent<LineRenderer>();
            typeof(MageChainLightningSkill).GetField("lightningLine", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(skill, line);
            Target(Vector2.right);
            Physics2D.SyncTransforms();
            skill.Step(3f);
            Assert.That(line.enabled, Is.True);
            Assert.That(line.positionCount, Is.EqualTo(2));
            source.Running = false;
            skill.Step(100f);
            Assert.That(line.enabled, Is.True);
            source.RequestReset();
            Assert.That(line.enabled, Is.False);
            Assert.That(line.positionCount, Is.Zero);
        }

        [Test]
        public void IncompleteSkillDataDoesNotApplyPartialDamage()
        {
            var incomplete = Object.Instantiate(definition);
            try
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(incomplete)
                    .Replace("jump_count", "unconfigured_jump"), incomplete);
                Assert.That(inventory.TryStore(incomplete, 1, out _), Is.True);
                skill.Configure(inventory, source, incomplete);
                var target = Target(Vector2.right);
                Physics2D.SyncTransforms();
                skill.Step(3f);
                Assert.That(target.Hits, Is.Empty);
            }
            finally { Object.DestroyImmediate(incomplete); }
        }

        [Test] public void MapArea_InitialStrikeSkipsCloserOutsideTarget()
        {
            Own(1);
            source.PlayableArea = new Rect(Origin + new Vector2(-3, -3), new Vector2(3, 6));
            var outside = Target(Vector2.right * 0.25f);
            outside.GetComponent<CircleCollider2D>().radius = 0.5f;
            var inside = Target(Vector2.left);
            Physics2D.SyncTransforms();
            skill.Step(3);
            Assert.That(outside.Hits, Is.Empty);
            Assert.That(inside.Hits.Count, Is.EqualTo(1));
            Assert.That(inside.Hits[0].Amount, Is.EqualTo(20));
        }

        [Test] public void MapArea_TransfersSkipOutsideWithoutConsumingHop()
        {
            Own(1);
            source.PlayableArea = new Rect(Origin - Vector2.one, Vector2.one * 2);
            var first = Target(new Vector2(0.8f, 0));
            var outside = Target(new Vector2(1.2f, 0));
            var next = Target(new Vector2(0.8f, 1));
            Physics2D.SyncTransforms();
            skill.Step(3);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            Assert.That(outside.Hits, Is.Empty);
            Assert.That(next.Hits.Count, Is.EqualTo(1));
            Assert.That(next.Hits[0].Amount, Is.EqualTo(18).Within(0.001f));
        }

        private void Own(int level) => Assert.That(inventory.TryStore(definition, level, out _), Is.True);

        private GameObject Create(string name)
        {
            var obj = new GameObject(name);
            objects.Add(obj);
            return obj;
        }

        private MageChainTestTarget Target(Vector2 offset)
        {
            var obj = Create("ChainTarget");
            obj.layer = 30;
            obj.transform.position = Origin + offset;
            obj.AddComponent<CircleCollider2D>().radius = 0.05f;
            return obj.AddComponent<MageChainTestTarget>();
        }
    }

    public sealed class MageChainTestSource : AutoSkillSource
    {
        public bool Running = true;
        public bool Casting = true;
        public override bool CanStartNewCast => Casting;
        public Rect? PlayableArea;
        public override bool CanSimulate => Running;
        public override bool TryGetPlayableArea(out Rect area)
        {
            area = PlayableArea ?? default;
            return PlayableArea.HasValue;
        }
    }

    public sealed class MageChainTestTarget : MonoBehaviour, IDamageable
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
}
