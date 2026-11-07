using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class KnightWaveSkillTests
    {
        private readonly List<Object> created = new List<Object>();
        private Transform owner;

        [SetUp]
        public void SetUp() => owner = Make("Owner", Vector2.zero).transform;

        [TearDown]
        public void TearDown()
        {
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear(); SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Cleanup();
        }

        [Test]
        public void FiredWaveContinuesWhileNewCastsAreBlocked()
        {
            var source = owner.gameObject.AddComponent<KnightTestSource>();
            var inventory = owner.gameObject.AddComponent<SkillInventory>();
            var definition = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_SwordWave.asset");
            Assert.That(definition, Is.Not.Null);
            inventory.Acquire(definition, out _);
            var skill = owner.gameObject.AddComponent<KnightWaveSkill>();
            skill.Configure(inventory, source, definition);
            var target = Target(new Vector2(3, 0));
            Physics2D.SyncTransforms();
            skill.Step(3);
            Assert.That(skill.ActiveProjectileCount, Is.EqualTo(1));
            source.Casting = false;
            source.Playing = false;
            skill.Step(1);
            Assert.That(target.Hits, Is.Zero, "Common pause still freezes the projectile.");
            source.Playing = true;
            skill.Step(0.5f);
            Assert.That(target.Hits, Is.EqualTo(1));
            skill.Step(10);
            Assert.That(skill.ActiveProjectileCount, Is.Zero, "No new cast during the action block.");
        }

        [Test]
        public void Sweep_PiercesAllTargets_AndDeduplicatesMultipleCollidersAcrossFrames()
        {
            var first = Target(new Vector2(1f, 0f));
            first.gameObject.AddComponent<BoxCollider2D>();
            var second = Target(new Vector2(2f, 0f));
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(owner, ~0))
            {
                runner.Launch(Vector2.zero, Vector2.right, 30f, 2f, 6f, 0.6f, 0);
                runner.Step(0.5f);
                runner.Step(0.5f);
                runner.Step(0.5f);
                Assert.That(first.Hits, Is.EqualTo(1));
                Assert.That(second.Hits, Is.EqualTo(1));
            }
        }

        [Test]
        public void Sweep_TargetLimitStopsAtNearest_AndDoesNotHitOwner()
        {
            var self = owner.gameObject.AddComponent<KnightDamageTarget>();
            owner.gameObject.AddComponent<CircleCollider2D>();
            var far = Target(new Vector2(3f, 0f));
            var near = Target(new Vector2(1f, 0f));
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(owner, ~0))
            {
                runner.Launch(Vector2.zero, Vector2.right, 30f, 100f, 6f, 0.6f, 1);
                runner.Step(1f);
                Assert.That(self.Hits, Is.Zero);
                Assert.That(near.Hits, Is.EqualTo(1));
                Assert.That(far.Hits, Is.Zero);
                Assert.That(runner.ActiveCount, Is.Zero);
            }
        }

        [Test]
        public void Sweep_ClipsTravelAtRange_EvenForLongFrame()
        {
            var inside = Target(new Vector2(5f, 0f));
            var outside = Target(new Vector2(7f, 0f));
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(owner, ~0))
            {
                runner.Launch(Vector2.zero, Vector2.right, 30f, 100f, 6f, 0.6f, 0);
                runner.Step(10f);
                Assert.That(inside.Hits, Is.EqualTo(1));
                Assert.That(outside.Hits, Is.Zero);
                Assert.That(runner.ActiveCount, Is.Zero);
            }
        }

        [Test]
        public void ResetInsideDamageCallback_StopsOldBatch_AndCanLaunchNewFlight()
        {
            var first = Target(new Vector2(1f, 0f));
            var second = Target(new Vector2(2f, 0f));
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(owner, ~0))
            {
                first.Damaged = () =>
                {
                    runner.Clear();
                    runner.Launch(Vector2.zero, Vector2.up, 10f, 1f, 1f, 0.1f, 0);
                };
                runner.Launch(Vector2.zero, Vector2.right, 30f, 10f, 6f, 0.6f, 0);
                Assert.DoesNotThrow(() => runner.Step(1f));
                Assert.That(first.Hits, Is.EqualTo(1));
                Assert.That(second.Hits, Is.Zero);
                Assert.That(runner.ActiveCount, Is.EqualTo(1));
                Assert.That(runner.GetPosition(0), Is.EqualTo(Vector2.zero));
            }
        }

        [Test]
        public void ReentrantStepInsideDamage_DoesNotDoubleAdvance()
        {
            var target = Target(new Vector2(1f, 0f));
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(owner, ~0))
            {
                target.Damaged = () => runner.Step(1f);
                runner.Launch(Vector2.zero, Vector2.right, 30f, 1f, 6f, 0.6f, 0);
                runner.Step(1f);
                Assert.That(target.Hits, Is.EqualTo(1));
                Assert.That(runner.GetPosition(0).x, Is.EqualTo(1f).Within(0.001f));
            }
        }

        [Test]
        public void DisabledRecipientAfterFirstHit_IsNotDamagedFromOldSnapshot()
        {
            var first = Target(new Vector2(1f, 0f));
            var second = Target(new Vector2(2f, 0f));
            first.Damaged = () => second.enabled = false;
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(owner, ~0))
            {
                runner.Launch(Vector2.zero, Vector2.right, 30f, 10f, 6f, 0.6f, 0);
                runner.Step(1f);
                Assert.That(first.Hits, Is.EqualTo(1));
                Assert.That(second.Hits, Is.Zero);
            }
        }

        [Test]
        public void PauseInsideDamage_StopsRemainingTargetsUntilResume()
        {
            var first = Target(new Vector2(1f, 0f));
            var second = Target(new Vector2(2f, 0f));
            var allowed = true;
            first.Damaged = () => allowed = false;
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(owner, ~0, canContinue: () => allowed))
            {
                runner.Launch(Vector2.zero, Vector2.right, 30f, 10f, 6f, 0.6f, 0);
                runner.Step(1f);
                Assert.That(first.Hits, Is.EqualTo(1));
                Assert.That(second.Hits, Is.Zero);
                runner.Step(1f);
                Assert.That(second.Hits, Is.Zero);
                allowed = true;
                runner.Step(1f);
                Assert.That(first.Hits, Is.EqualTo(1));
                Assert.That(second.Hits, Is.EqualTo(1));
            }
        }

        [TestCase(1, 1, 30f, 0.6f)]
        [TestCase(2, 1, 34.5f, 0.7f)]
        [TestCase(3, 2, 39f, 0.8f)]
        [TestCase(4, 2, 43.5f, 0.9f)]
        [TestCase(5, 3, 48f, 1f)]
        public void LegacyFixture_HasFiveRegressionLevels_AndCastsExpectedCount(
            int level, int expectedCount, float damage, float width)
        {
            var definition = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_SwordWave.asset");
            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.IsValid, Is.True);
            Assert.That(definition.Id, Is.EqualTo("knight.sword_wave"));
            Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
            Assert.That(Read(data, "damage"), Is.EqualTo(damage).Within(0.001f));
            Assert.That(Read(data, "width"), Is.EqualTo(width).Within(0.001f));
            Assert.That(Read(data, "range"), Is.EqualTo(6f));
            var inventory = owner.gameObject.AddComponent<SkillInventory>();
            var source = owner.gameObject.AddComponent<KnightTestSource>();
            var skill = owner.gameObject.AddComponent<KnightWaveSkill>();
            inventory.TryStore(definition, level, out _);
            skill.Configure(inventory, source, definition);
            Target(new Vector2(2f, 0f));
            Physics2D.SyncTransforms();
            skill.Step(3f);
            Assert.That(skill.ActiveProjectileCount, Is.EqualTo(expectedCount));
            source.RequestReset();
            Assert.That(skill.ActiveProjectileCount, Is.Zero);
        }

        [TestCase(1, 30f)]
        [TestCase(3, 39f)]
        [TestCase(5, 48f)]
        public void LevelUpPreservesDirectAimAtDistantSelectedTarget(int level, float expectedDamage)
        {
            var definition = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_SwordWave.asset");
            var inventory = owner.gameObject.AddComponent<SkillInventory>();
            var source = owner.gameObject.AddComponent<KnightTestSource>();
            var skill = owner.gameObject.AddComponent<KnightWaveSkill>();
            inventory.TryStore(definition, level, out _);
            skill.Configure(inventory, source, definition);
            var target = Target(new Vector2(5f, 0f));
            Physics2D.SyncTransforms();
            skill.Step(3f);
            skill.Step(0.75f);
            Assert.That(target.Hits, Is.EqualTo(1));
            Assert.That(target.Damage, Is.EqualTo(expectedDamage).Within(0.001f));
        }

        [Test]
        public void AuthoredSkill_NoTargetDoesNotLaunch_AndLossClearsFlights()
        {
            var definition = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_SwordWave.asset");
            var inventory = owner.gameObject.AddComponent<SkillInventory>();
            var source = owner.gameObject.AddComponent<KnightTestSource>();
            var skill = owner.gameObject.AddComponent<KnightWaveSkill>();
            inventory.TryStore(definition, 1, out _);
            skill.Configure(inventory, source, definition);
            skill.Step(3f);
            Assert.That(skill.ActiveProjectileCount, Is.Zero);
            Target(new Vector2(2f, 0f));
            Physics2D.SyncTransforms();
            skill.Step(3f);
            Assert.That(skill.ActiveProjectileCount, Is.EqualTo(1));
            inventory.ResetInventory();
            Assert.That(skill.ActiveProjectileCount, Is.Zero);
        }

        private static float Read(SkillLevelData data, string id)
        {
            foreach (var effect in data.Effects) if (effect.EffectId == id) return effect.Value;
            Assert.Fail("Missing effect: " + id);
            return 0f;
        }

        private GameObject Make(string name, Vector2 position)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            created.Add(go);
            return go;
        }

        private KnightDamageTarget Target(Vector2 position)
        {
            var go = Make("Knight target", position);
            var collider = go.AddComponent<CircleCollider2D>();
            collider.radius = 0.1f;
            return go.AddComponent<KnightDamageTarget>();
        }
    }

    public sealed class KnightTestSource : AutoSkillSource
    {
        public bool Playing = true;
        public bool Casting = true;
        public override bool CanSimulate => Playing;
        public override bool CanStartNewCast => Playing && Casting;
    }

    public sealed class KnightDamageTarget : MonoBehaviour, IDamageable
    {
        public int Hits;
        public float Damage;
        public Action Damaged;
        public bool IsAlive => true;
        public float CurrentHealth => 1000f;
        public float MaxHealth => 1000f;
        public bool TryTakeDamage(DamageInfo damage)
        {
            Hits++;
            Damage += damage.Amount;
            Damaged?.Invoke();
            return true;
        }
    }
}
