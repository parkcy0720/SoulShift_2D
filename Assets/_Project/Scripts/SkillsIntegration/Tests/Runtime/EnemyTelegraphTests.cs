#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class WarningTestSource : AutoSkillSource
    {
        public bool Casting = true, Effects = true, Valid = true, Enemy = true, InRange = true;
        public int Level = 1;
        public override bool CanStartNewCast => Casting && Effects && InRange;
        public override bool CanMaintainWarning => Casting && Effects;
        public override bool CanSimulate => Effects;
        public override bool IsTerminal => !Valid;
        public override bool IsEnemyCaster => Enemy;
        public override bool UsesExternalSkillLevel => true;
        public override bool TryGetSkillLevel(out int level) { level = Level; return true; }
    }
    public sealed class WarningTarget : MonoBehaviour, IDamageable
    {
        public int Hits;
        public float LastDamage;
        public bool IsAlive => true;
        public float CurrentHealth => 10000;
        public float MaxHealth => 10000;
        public bool TryTakeDamage(DamageInfo damage) { Hits++; LastDamage = damage.Amount; return true; }
    }
    public sealed class WarningLeap : MonoBehaviour, ISkillLeapReceiver, ISkillLeapOperation
    {
        public int Requests;
        public Vector2 Destination;
        public bool Landed;
        public bool TryBeginLeap(Vector2 destination, out ISkillLeapOperation operation)
        { Requests++; Destination = destination; operation = this; return true; }
        public SkillLeapProgress Advance(float dt, out Vector2 position)
        { position = Destination; return Landed ? SkillLeapProgress.Landed : SkillLeapProgress.Pending; }
        public void Cancel() { }
    }
    public sealed class EnemyTelegraphTests
    {
        private GameObject owner, target;
        private WarningTestSource source;
        private WarningTarget health;
        private readonly List<GameObject> extraTargets = new List<GameObject>();
        [SetUp] public void Setup()
        {
            Time.timeScale = 1;
            owner = new GameObject("Warning owner"); source = owner.AddComponent<WarningTestSource>();
            target = new GameObject("Warning target"); target.transform.position = Vector2.right;
            health = target.AddComponent<WarningTarget>(); target.AddComponent<CircleCollider2D>().radius = .1f;
            Physics2D.SyncTransforms();
        }
        [TearDown] public void Cleanup()
        { Object.DestroyImmediate(owner); Object.DestroyImmediate(target); foreach (var extra in extraTargets) Object.DestroyImmediate(extra); extraTargets.Clear(); Time.timeScale = 1; }
        private T Skill<T>(string path) where T : AutoSkillBehaviour
        {
            var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>("Assets/_Project/Scripts/Skills/Automatic/Characters/" + path + ".asset");
            Assert.That(definition, Is.Not.Null);
            var skill = owner.AddComponent<T>(); skill.Configure(null, source, definition); skill.SetTargetLayers(1);
            return skill;
        }
        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void FallingSwordWaitsAndKeepsCapturedCenter(int level)
        {
            source.Level = level;
            var skill = Skill<FallingSwordsSkill>("Knight/Skill_Knight_FallingSwords");
            skill.Step(4); Assert.That(skill.PendingAttackCount, Is.EqualTo(1)); Assert.That(health.Hits, Is.Zero);
            var warning = GameObject.Find("Enemy Skill Warning"); Assert.That(warning, Is.Not.Null);
            var radius = .8f + .1f * (level - 1);
            Assert.That(warning.transform.localScale.x, Is.EqualTo(radius / 1.25f).Within(.001));
            target.transform.position = Vector2.right * 4; Physics2D.SyncTransforms();
            skill.Step(.79f); Assert.That(health.Hits, Is.Zero);
            skill.Step(.02f); Assert.That(skill.PendingAttackCount, Is.Zero); Assert.That(health.Hits, Is.Zero, "Target escaped captured area");
        }
        [TestCase(1, "sword", 2)] [TestCase(2, "sword", 2)] [TestCase(3, "sword", 3)]
        [TestCase(1, "frost", 1)] [TestCase(2, "frost", 1)] [TestCase(3, "frost", 2)]
        [TestCase(1, "boulder", 1)] [TestCase(2, "boulder", 1)] [TestCase(3, "boulder", 2)]
        public void EachDistinctTargetGetsOneLevelScaledWarning(int level, string kind, int expected)
        {
            source.Level = level;
            for (var i = 2; i <= 3; i++)
            {
                var extra = new GameObject("Additional warning target"); extraTargets.Add(extra);
                extra.transform.position = Vector2.right * i; extra.AddComponent<WarningTarget>(); extra.AddComponent<CircleCollider2D>().radius = .1f;
            }
            Physics2D.SyncTransforms();
            AutoSkillBehaviour skill;
            float interval;
            if (kind == "sword") { skill = Skill<FallingSwordsSkill>("Knight/Skill_Knight_FallingSwords"); interval = 4; }
            else if (kind == "frost") { skill = Skill<MageFrostFieldSkill>("Mage/Skill_MageFrostField"); interval = 6; }
            else { skill = Skill<BoulderThrowSkill>("Golem/Skill_GolemBoulderThrow"); interval = 4; }
            skill.Step(interval); Assert.That(skill.PendingAttackCount, Is.EqualTo(expected)); Assert.That(health.Hits, Is.Zero);
        }
        [Test] public void LeavingNewCastRangeDoesNotCancelAlreadyAnnouncedAttack()
        {
            var skill = Skill<FallingSwordsSkill>("Knight/Skill_Knight_FallingSwords"); skill.Step(4);
            source.InRange = false; skill.Step(.8f);
            Assert.That(health.Hits, Is.EqualTo(1)); Assert.That(skill.PendingAttackCount, Is.Zero);
        }
        [Test] public void PlayerSwordRemainsImmediateAndHasNoWarning()
        {
            source.Enemy = false;
            var skill = Skill<FallingSwordsSkill>("Knight/Skill_Knight_FallingSwords"); skill.Step(5);
            Assert.That(health.Hits, Is.EqualTo(1)); Assert.That(skill.PendingAttackCount, Is.Zero);
        }
        [TestCase(1, false, 1, 20f)]
        [TestCase(2, false, 1, 25f)]
        [TestCase(3, false, 1, 30f)]
        [TestCase(3, true, 0, 0f)]
        public void EnemyShadowPursuitOnlyHitsOnceInsideCapturedWarning(int level, bool dodge, int expectedHits, float expectedDamage)
        {
            source.Level = level;
            var skill = Skill<ShadowPursuitSkill>("Assassin/Skill_Assassin_ShadowPursuit");
            skill.Step(5f);
            Assert.That(skill.PendingAttackCount, Is.EqualTo(1));
            var warning = GameObject.Find("Enemy Skill Warning");
            Assert.That(warning, Is.Not.Null);
            Assert.That((Vector2)warning.transform.position, Is.EqualTo(Vector2.right));
            if (dodge) target.transform.position = Vector2.right * 2f;
            skill.Step(.39f);
            Assert.That(health.Hits, Is.Zero);
            skill.Step(.02f);
            Assert.That(skill.PendingAttackCount, Is.Zero);
            Assert.That(health.Hits, Is.EqualTo(expectedHits));
            Assert.That(health.LastDamage, Is.EqualTo(expectedDamage));
        }
        [TestCase("pause")] [TestCase("stun")] [TestCase("death")] [TestCase("reset")] [TestCase("disable")]
        public void InterruptedWarningNeverHitsAfterResume(string reason)
        {
            var skill = Skill<FallingSwordsSkill>("Knight/Skill_Knight_FallingSwords"); skill.Step(4);
            if (reason == "pause") source.Effects = false;
            if (reason == "stun") source.Casting = false;
            if (reason == "death") source.Valid = false;
            if (reason == "reset") source.RequestReset();
            if (reason == "disable") skill.enabled = false;
            skill.Step(0); Assert.That(skill.PendingAttackCount, Is.Zero);
            source.Effects = source.Casting = source.Valid = true; skill.enabled = true;
            skill.Step(.9f); Assert.That(health.Hits, Is.Zero);
        }
        [Test] public void FrostFieldBeginsAfterWarningWithoutHistoricalTick()
        {
            var skill = Skill<MageFrostFieldSkill>("Mage/Skill_MageFrostField"); skill.Step(6);
            Assert.That(skill.ActiveFieldCount, Is.Zero);
            skill.Step(.8f); Assert.That(skill.ActiveFieldCount, Is.EqualTo(1)); Assert.That(health.Hits, Is.Zero);
            skill.Step(.5f); Assert.That(health.Hits, Is.EqualTo(1));
            source.Casting = false; skill.Step(.5f); Assert.That(health.Hits, Is.EqualTo(2));
        }
        [Test] public void BoulderWarnsBeforeImpact()
        {
            var skill = Skill<BoulderThrowSkill>("Golem/Skill_GolemBoulderThrow"); skill.Step(4);
            Assert.That(health.Hits, Is.Zero); skill.Step(.8f); Assert.That(health.Hits, Is.EqualTo(1));
        }
        [Test] public void PulseWarnsAtCapturedCasterPosition()
        {
            var skill = Skill<GolemPulseSkill>("Golem/Skill_GolemEarthPulse"); skill.Step(5);
            Assert.That(health.Hits, Is.Zero); owner.transform.position = Vector2.left * 10;
            skill.Step(.8f); Assert.That(health.Hits, Is.EqualTo(1));
        }
        [Test] public void EmberContactStartsWarningThenExplodes()
        {
            var skill = Skill<MageWanderingEmbersSkill>("Mage/Skill_MageWanderingEmbers"); skill.Step(5); skill.Step(.4f);
            Assert.That(skill.PendingAttackCount, Is.EqualTo(1)); Assert.That(health.Hits, Is.Zero);
            skill.Step(.8f); Assert.That(health.Hits, Is.EqualTo(1));
        }
        [Test] public void DiveWaitsBeforeRequestAndOnlyDamagesOnActualLanding()
        {
            var skill = Skill<SeismicDiveSkill>("Golem/Skill_GolemSeismicDive"); var receiver = owner.AddComponent<WarningLeap>();
            skill.SetLeapReceiver(receiver); skill.Step(8); Assert.That(receiver.Requests, Is.Zero);
            skill.Step(.8f); Assert.That(receiver.Requests, Is.EqualTo(1)); Assert.That(health.Hits, Is.Zero);
            skill.Step(.1f); Assert.That(health.Hits, Is.Zero);
            receiver.Landed = true; skill.Step(.1f); Assert.That(health.Hits, Is.EqualTo(1));
        }
        [Test] public void ExistingWaveContinuesWhileCastingAndCooldownAreBlocked()
        {
            var skill = Skill<KnightWaveSkill>("Knight/Skill_Knight_SwordWave");
            skill.Step(3); Assert.That(skill.ActiveProjectileCount, Is.EqualTo(1));
            source.Casting = false; skill.Step(1); Assert.That(skill.ActiveProjectileCount, Is.Zero);
            source.Casting = true; skill.Step(2.9f); Assert.That(skill.ActiveProjectileCount, Is.Zero);
            skill.Step(.11f); Assert.That(skill.ActiveProjectileCount, Is.EqualTo(1));
        }
    }
}
#endif
