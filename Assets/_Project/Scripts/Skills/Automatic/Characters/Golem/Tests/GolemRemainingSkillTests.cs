using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class GolemRemainingSkillTests
    {
        private const string Root = "Assets/_Project/Scripts/Skills/Automatic/Characters/Golem/";
        private readonly List<GameObject> objects = new List<GameObject>();
        private static readonly Vector2 Origin = new Vector2(1600f, 1600f);
        private SkillInventory inventory;
        private GolemRemainingSource source;
        private BoulderThrowSkill boulder;
        private SeismicDiveSkill dive;
        private GolemLeapTestReceiver movement;
        private SkillDefinition boulderDefinition, diveDefinition;

        [SetUp] public void SetUp()
        {
            var owner = Create("GolemRemainingOwner");
            owner.transform.position = Origin;
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<GolemRemainingSource>();
            boulder = owner.AddComponent<BoulderThrowSkill>();
            dive = owner.AddComponent<SeismicDiveSkill>();
            movement = owner.AddComponent<GolemLeapTestReceiver>();
            boulderDefinition = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(Root + "Skill_GolemBoulderThrow.asset");
            diveDefinition = SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(Root + "Skill_GolemSeismicDive.asset");
            Assert.That(boulderDefinition, Is.Not.Null);
            Assert.That(diveDefinition, Is.Not.Null);
            Assert.That(boulderDefinition.IsValid && diveDefinition.IsValid, Is.True);
            boulder.Configure(inventory, source, boulderDefinition);
            dive.Configure(inventory, source, diveDefinition);
            boulder.SetTargetLayers(1 << 30);
            dive.SetTargetLayers(1 << 30);
            dive.SetLeapReceiver(movement);
        }

        [TearDown] public void TearDown()
        {
            for (var i = objects.Count - 1; i >= 0; i--)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear(); SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Cleanup();
        }

        [TestCase(1, 45f, 1.2f, 1)]
        [TestCase(2, 51.75f, 1.35f, 1)]
        [TestCase(3, 58.5f, 1.5f, 2)]
        [TestCase(4, 65.25f, 1.65f, 2)]
        [TestCase(5, 72f, 1.8f, 3)]
        public void BoulderFiveLevels_CapturesCentersAndDamagesLandingArea(int level, float damage, float radius, int count)
        {
            Own(boulderDefinition, level);
            var center = Target(Vector2.right * 2);
            if (count >= 2) Target(Vector2.left * 4);
            if (count >= 3) Target(Vector2.up * 4);
            Physics2D.SyncTransforms();
            boulder.Step(4);
            Assert.That(boulder.ActiveBoulderCount, Is.EqualTo(count));
            Assert.That(center.Hits, Is.Empty);
            // Move the original recipient away: the boulders still land at the captured location.
            center.transform.position = Origin + Vector2.right * 20;
            var inside = Target(Vector2.right * 2 + Vector2.up * (radius - .1f));
            var outside = Target(Vector2.right * 2 + Vector2.down * (radius + .1f));
            Physics2D.SyncTransforms();
            boulder.Step(.4f);
            Assert.That(inside.Hits.Count, Is.EqualTo(1));
            Assert.That(outside.Hits, Is.Empty);
            Assert.That(center.Hits, Is.Empty);
            Assert.That(boulder.ActiveBoulderCount, Is.Zero);
            foreach (var hit in inside.Hits) Assert.That(hit.Amount, Is.EqualTo(damage).Within(.001f));
        }

        [TestCase(1, 50f, 2f, 1f)]
        [TestCase(2, 57.5f, 2.25f, 1.25f)]
        [TestCase(3, 65f, 2.5f, 1.5f)]
        [TestCase(4, 72.5f, 2.75f, 1.75f)]
        [TestCase(5, 80f, 3f, 2f)]
        public void DiveFiveLevels_WaitsForActualLandingThenRequestsStun(int level, float damage, float radius, float stun)
        {
            Own(diveDefinition, level);
            var chosen = Target(Vector2.right * 2);
            Physics2D.SyncTransforms();
            dive.Step(8);
            Assert.That(dive.IsLeaping, Is.True);
            Assert.That(movement.Destination, Is.EqualTo(Origin + Vector2.right * 2));
            Assert.That(chosen.Hits, Is.Empty);
            var inside = Target(Vector2.right * 2 + Vector2.up * (radius - .1f));
            var outside = Target(Vector2.right * 2 + Vector2.down * (radius + .1f));
            Physics2D.SyncTransforms();
            movement.Operation.Progress = SkillLeapProgress.Landed;
            movement.Operation.Landing = movement.Destination;
            dive.Step(.1f);
            Assert.That(inside.Hits.Count, Is.EqualTo(1));
            Assert.That(inside.Hits[0].Amount, Is.EqualTo(damage).Within(.001f));
            Assert.That(inside.Stuns, Is.EqualTo(1));
            Assert.That(inside.LastStun, Is.EqualTo(stun));
            Assert.That(inside.StunSource, Is.SameAs(source.gameObject));
            Assert.That(outside.Hits, Is.Empty);
            Assert.That(dive.IsLeaping, Is.False);
        }

        [TestCase(1, 45f, 50f)]
        [TestCase(2, 51.75f, 57.5f)]
        [TestCase(3, 58.5f, 65f)]
        public void ExternalLevels_ExecuteBothSkillsWithoutInventory(int level, float rockDamage, float diveDamage)
        {
            source.External = true;
            source.Level = level;
            boulder.Configure(null, source, boulderDefinition);
            dive.Configure(null, source, diveDefinition);
            var target = Target(Vector2.right);
            Physics2D.SyncTransforms();
            boulder.Step(4);
            boulder.Step(.4f);
            Assert.That(target.Hits[0].Amount, Is.EqualTo(rockDamage).Within(.001f));
            dive.Step(8);
            movement.Operation.Progress = SkillLeapProgress.Landed;
            movement.Operation.Landing = target.transform.position;
            dive.Step(.1f);
            Assert.That(target.Hits[target.Hits.Count - 1].Amount, Is.EqualTo(diveDamage).Within(.001f));
        }

        [Test] public void AcceptedLeapAdvancesAndLandsWithCastGateClosed()
        {
            inventory.Acquire(diveDefinition, out _);
            var target = Target(Vector2.right);
            Physics2D.SyncTransforms();
            dive.Step(8f);
            Assert.That(dive.IsLeaping, Is.True);
            source.Casting = false;
            dive.Step(0.1f);
            Assert.That(movement.Operation.Advances, Is.EqualTo(1));
            Assert.That(target.Hits.Count, Is.Zero);
            movement.Operation.Landing = target.transform.position;
            movement.Operation.Progress = SkillLeapProgress.Landed;
            dive.Step(0.1f);
            Assert.That(dive.IsLeaping, Is.False);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            Assert.That(target.Stuns, Is.EqualTo(1));
            dive.Step(8f);
            Assert.That(dive.IsLeaping, Is.False);
        }

        [Test] public void PauseFreezesFlightAndMovementOperation()
        {
            Own(boulderDefinition, 1); Own(diveDefinition, 1);
            var target = Target(Vector2.right); Physics2D.SyncTransforms();
            boulder.Step(4); dive.Step(8);
            source.Running = false;
            boulder.Step(100); dive.Step(100);
            Assert.That(target.Hits, Is.Empty);
            Assert.That(movement.Operation.Advances, Is.Zero);
            source.Running = true;
            boulder.Step(.4f); dive.Step(.1f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            Assert.That(movement.Operation.Advances, Is.EqualTo(1));
        }

        [Test] public void ResetClearsFlightAndCancelsLeapWithoutDamage()
        {
            Own(boulderDefinition, 1); Own(diveDefinition, 1);
            var target = Target(Vector2.right); Physics2D.SyncTransforms();
            boulder.Step(4); dive.Step(8);
            var operation = movement.Operation;
            source.RequestReset();
            Assert.That(operation.Cancels, Is.EqualTo(1));
            Assert.That(dive.IsLeaping, Is.False);
            Assert.That(boulder.ActiveBoulderCount, Is.Zero);
            boulder.Step(.4f); dive.Step(.4f);
            Assert.That(target.Hits, Is.Empty);
        }

        [Test] public void InventoryLossCancelsLeapAndFlightImmediately()
        {
            Own(boulderDefinition, 1); Own(diveDefinition, 1);
            Target(Vector2.right); Physics2D.SyncTransforms();
            boulder.Step(4); dive.Step(8);
            var operation = movement.Operation;
            inventory.ResetInventory();
            Assert.That(operation.Cancels, Is.EqualTo(1));
            Assert.That(boulder.ActiveBoulderCount, Is.Zero);
            Assert.That(dive.IsLeaping, Is.False);
        }

        [TestCase(false)] [TestCase(true)]
        public void MissingOrRefusedMovementDoesNotCreateImpact(bool missing)
        {
            Own(diveDefinition, 1);
            var target = Target(Vector2.right); Physics2D.SyncTransforms();
            if (missing) dive.SetLeapReceiver(null); else movement.Accepts = false;
            dive.Step(8); dive.Step(1);
            Assert.That(target.Hits, Is.Empty);
            Assert.That(dive.IsLeaping, Is.False);
        }

        [Test] public void CancelledLeapNeverProducesLandingDamage()
        {
            Own(diveDefinition, 1);
            var target = Target(Vector2.right); Physics2D.SyncTransforms();
            dive.Step(8);
            movement.Operation.Progress = SkillLeapProgress.Cancelled;
            dive.Step(.1f);
            Assert.That(target.Hits, Is.Empty);
            Assert.That(movement.Operation.Cancels, Is.EqualTo(1));
        }

        [Test] public void ResetDuringBeginCancelsReturnedOperation()
        {
            Own(diveDefinition, 1); Target(Vector2.right); Physics2D.SyncTransforms();
            movement.OnBegin = source.RequestReset;
            dive.Step(8);
            Assert.That(movement.Operation.Cancels, Is.EqualTo(1));
            Assert.That(dive.IsLeaping, Is.False);
        }

        [Test] public void ResetDuringOperationAdvanceSuppressesLanding()
        {
            Own(diveDefinition, 1);
            var target = Target(Vector2.right); Physics2D.SyncTransforms();
            dive.Step(8);
            movement.Operation.OnAdvance = source.RequestReset;
            movement.Operation.Progress = SkillLeapProgress.Landed;
            movement.Operation.Landing = target.transform.position;
            dive.Step(.1f);
            Assert.That(target.Hits, Is.Empty);
        }

        [Test] public void ResetDuringLandingDamageAbortsOtherRecipientsAndStun()
        {
            Own(diveDefinition, 1);
            var first = Target(Vector2.right);
            var second = Target(Vector2.right * 1.5f);
            first.OnHit = source.RequestReset;
            Physics2D.SyncTransforms(); dive.Step(8);
            movement.Operation.Progress = SkillLeapProgress.Landed;
            movement.Operation.Landing = first.transform.position;
            dive.Step(.1f);
            Assert.That(first.Hits.Count, Is.EqualTo(1));
            Assert.That(first.Stuns, Is.Zero);
            Assert.That(second.Hits, Is.Empty);
        }

        [Test] public void MapOutsideTargetIsNeverSelectedAndOutsideLandingIsRejected()
        {
            Own(diveDefinition, 1); Own(boulderDefinition, 1);
            source.Area = new Rect(Origin - Vector2.one * 2, Vector2.one * 4);
            var outside = Target(Vector2.right * 2.2f);
            outside.GetComponent<CircleCollider2D>().radius = .5f;
            Physics2D.SyncTransforms();
            dive.Step(8); boulder.Step(4);
            Assert.That(dive.IsLeaping, Is.False);
            Assert.That(boulder.ActiveBoulderCount, Is.Zero);
            var inside = Target(Vector2.right);
            Physics2D.SyncTransforms(); dive.Step(8);
            movement.Operation.Progress = SkillLeapProgress.Landed;
            movement.Operation.Landing = Origin + Vector2.right * 2.2f;
            dive.Step(.1f);
            Assert.That(inside.Hits, Is.Empty);
            Assert.That(outside.Hits, Is.Empty);
        }

        [Test] public void LandingFiltersOutsideCentersAndDeduplicatesMultipleColliders()
        {
            Own(diveDefinition, 1);
            source.Area = new Rect(Origin - Vector2.one * 2, Vector2.one * 4);
            var target = Target(Vector2.right);
            var child = Create("ExtraCollider"); child.layer = 30;
            child.transform.SetParent(target.transform, false);
            child.AddComponent<CircleCollider2D>().radius = .05f;
            var outside = Target(Vector2.right * 2.2f);
            Physics2D.SyncTransforms(); dive.Step(8);
            movement.Operation.Progress = SkillLeapProgress.Landed;
            movement.Operation.Landing = target.transform.position;
            dive.Step(.1f);
            Assert.That(target.Hits.Count, Is.EqualTo(1));
            Assert.That(target.Stuns, Is.EqualTo(1));
            Assert.That(outside.Hits, Is.Empty);
        }

        [Test] public void LevelUpInFlightDoesNotChangeCapturedDamage()
        {
            Own(boulderDefinition, 1);
            var target = Target(Vector2.right); Physics2D.SyncTransforms();
            boulder.Step(4);
            inventory.Acquire(boulderDefinition, out _);
            boulder.Step(.4f);
            Assert.That(target.Hits[0].Amount, Is.EqualTo(45f));
        }

        [Test] public void TargetKilledByLandingDamageReceivesNoStun()
        {
            Own(diveDefinition, 1);
            var target = Target(Vector2.right); Physics2D.SyncTransforms(); dive.Step(8);
            target.OnHit = () => target.Alive = false;
            movement.Operation.Progress = SkillLeapProgress.Landed;
            movement.Operation.Landing = target.transform.position;
            dive.Step(.1f);
            Assert.That(target.Stuns, Is.Zero);
        }

        [Test] public void BoulderShortageThrowsOncePerExistingTargetAndOverlappingAreasEachDamage()
        {
            Own(boulderDefinition, 5);
            var first = Target(Vector2.right);
            var second = Target(Vector2.right * 2);
            Physics2D.SyncTransforms(); boulder.Step(4);
            Assert.That(boulder.ActiveBoulderCount, Is.EqualTo(2), "three boulders, only two distinct targets");
            boulder.Step(.4f);
            Assert.That(first.Hits.Count, Is.EqualTo(2));
            Assert.That(second.Hits.Count, Is.EqualTo(2));
        }

        [Test] public void RejectedDamageDoesNotRequestStun()
        {
            Own(diveDefinition, 1);
            var target = Target(Vector2.right); Physics2D.SyncTransforms(); dive.Step(8);
            target.AcceptDamage = false;
            movement.Operation.Progress = SkillLeapProgress.Landed;
            movement.Operation.Landing = target.transform.position;
            dive.Step(.1f);
            Assert.That(target.Hits, Is.Empty);
            Assert.That(target.Stuns, Is.Zero);
        }

        [Test] public void BoulderPathAcrossMapBoundaryIsRemovedWithoutImpact()
        {
            Own(boulderDefinition, 1);
            var target = Target(Vector2.right);
            var wall = Create("BoulderMapBoundary");
            wall.layer = LayerMask.NameToLayer("MapBoundary");
            Assert.That(wall.layer, Is.GreaterThanOrEqualTo(0));
            wall.transform.position = Origin + Vector2.right * .5f;
            wall.AddComponent<BoxCollider2D>().size = new Vector2(.1f, 3);
            Physics2D.SyncTransforms(); boulder.Step(4); boulder.Step(.4f);
            Assert.That(boulder.ActiveBoulderCount, Is.Zero);
            Assert.That(target.Hits, Is.Empty);
        }

        private void Own(SkillDefinition definition, int level)
            => Assert.That(inventory.TryStore(definition, level, out _), Is.True);
        private GameObject Create(string name)
        {
            var obj = new GameObject(name); objects.Add(obj); return obj;
        }
        private GolemRemainingTarget Target(Vector2 offset)
        {
            var obj = Create("GolemRemainingTarget"); obj.layer = 30;
            obj.transform.position = Origin + offset;
            obj.AddComponent<CircleCollider2D>().radius = .02f;
            return obj.AddComponent<GolemRemainingTarget>();
        }
    }

    public sealed class GolemRemainingSource : AutoSkillSource
    {
        public bool Running = true, External;
        public bool Casting = true;
        public override bool CanStartNewCast => Running && Casting;
        public int Level = 1;
        public Rect? Area;
        public override bool CanSimulate => Running;
        public override bool UsesExternalSkillLevel => External;
        public override bool TryGetSkillLevel(out int level) { level = Level; return Level >= 1 && Level <= 3; }
        public override bool TryGetPlayableArea(out Rect area) { area = Area ?? default; return Area.HasValue; }
    }
    public sealed class GolemRemainingTarget : MonoBehaviour, IDamageable, ISkillStunReceiver
    {
        public bool Alive = true, AcceptDamage = true;
        public Action OnHit;
        public readonly List<DamageInfo> Hits = new List<DamageInfo>();
        public int Stuns;
        public float LastStun;
        public GameObject StunSource;
        public bool IsAlive => Alive;
        public float CurrentHealth => Alive ? 1000 : 0;
        public float MaxHealth => 1000;
        public bool TryTakeDamage(DamageInfo damage)
        {
            if (!Alive || !AcceptDamage || !damage.IsValid) return false;
            Hits.Add(damage); OnHit?.Invoke(); return true;
        }
        public bool TryStun(float seconds, GameObject source)
        { Stuns++; LastStun = seconds; StunSource = source; return true; }
    }
    public sealed class GolemLeapTestReceiver : MonoBehaviour, ISkillLeapReceiver
    {
        public bool Accepts = true;
        public Vector2 Destination;
        public Action OnBegin;
        public GolemLeapTestOperation Operation;
        public bool TryBeginLeap(Vector2 destination, out ISkillLeapOperation operation)
        {
            Destination = destination;
            Operation = new GolemLeapTestOperation();
            operation = Operation;
            OnBegin?.Invoke();
            return Accepts;
        }
    }
    public sealed class GolemLeapTestOperation : ISkillLeapOperation
    {
        public SkillLeapProgress Progress = SkillLeapProgress.Pending;
        public Vector2 Landing;
        public int Advances, Cancels;
        public Action OnAdvance;
        public SkillLeapProgress Advance(float deltaTime, out Vector2 landingPosition)
        { Advances++; landingPosition = Landing; OnAdvance?.Invoke(); return Progress; }
        public void Cancel() { Cancels++; }
    }
}
