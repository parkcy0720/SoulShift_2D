using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class FoundationSource : AutoSkillSource
    {
        public bool Playing = true;
        public bool Casting = true;
        public bool Terminal;
        public override bool IsTerminal => Terminal;
        public override bool CanStartNewCast => Playing && Casting;
        public bool External;
        public int ExternalLevel = 1;
        public bool HasLevel = true;
        public override bool UsesExternalSkillLevel => External;
        public override bool TryGetSkillLevel(out int level)
        {
            level = ExternalLevel;
            return HasLevel;
        }
        public float CooldownMultiplier = 1f;
        public override float GetSkillCooldownMultiplier(SkillDefinition definition) => CooldownMultiplier;
        public Rect? PlayableArea;
        public int AreaReadCount;
        public override bool TryGetPlayableArea(out Rect area)
        {
            AreaReadCount++;
            area = PlayableArea ?? default;
            return PlayableArea.HasValue;
        }
        public override bool CanSimulate => Playing;
    }

    public sealed class FoundationSkill : AutoSkillBehaviour
    {
        public int CastCount;
        public int ClearCount;
        public int AdvanceCount;
        public int LastLevel;
        public float LastDamage;
        public bool HasEffects;
        public Action OnCast;
        public Action OnAdvance;
        protected override void Cast(int level)
        {
            CastCount++;
            HasEffects = true;
            LastLevel = level;
            TryRead(level, "damage", out LastDamage);
            OnCast?.Invoke();
        }
        protected override void AdvanceEffects(float deltaTime)
        {
            AdvanceCount++;
            OnAdvance?.Invoke();
        }
        protected override void ClearEffects()
        {
            ClearCount++;
            HasEffects = false;
        }
    }

    public sealed class FoundationTarget : MonoBehaviour, IDamageable
    {
        public bool Alive = true;
        public int Hits;
        public Action OnAlive;
        public bool IsAlive { get { OnAlive?.Invoke(); return Alive; } }
        public float CurrentHealth => 100;
        public float MaxHealth => 100;
        public bool TryTakeDamage(DamageInfo damage)
        {
            if (!IsAlive || !damage.IsValid) return false;
            Hits++;
            return true;
        }
    }

    public sealed class AutoSkillFoundationTests
    {
        private readonly List<Object> created = new List<Object>();
        private SkillInventory inventory;
        private FoundationSource source;
        private FoundationSkill skill;
        private SkillDefinition definition;

        [SetUp]
        public void SetUp()
        {
            var owner = NewObject("Owner");
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<FoundationSource>();
            skill = owner.AddComponent<FoundationSkill>();
            definition = CreateDefinition("owned");
            skill.Configure(inventory, source, definition);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void UnownedSkill_NeverCastsOrAdvances()
        {
            skill.Step(10);
            Assert.That(skill.CastCount, Is.Zero);
            Assert.That(skill.AdvanceCount, Is.Zero);
        }

        [Test]
        public void FirstCastWaitsFullInterval_AndLongFrameDoesNotBurst()
        {
            inventory.Acquire(definition, out _);
            skill.Step(0.75f);
            Assert.That(skill.CastCount, Is.Zero);
            skill.Step(1.25f);
            Assert.That(skill.CastCount, Is.EqualTo(1));
            skill.Step(100f);
            Assert.That(skill.CastCount, Is.EqualTo(2));
            skill.Step(1);
            Assert.That(skill.CastCount, Is.EqualTo(2));
        }

        [Test]
        public void CooldownRead_TracksRemainingTime_ResetsOnCast_AndHoldsWhilePaused()
        {
            Assert.That(skill.TryGetCooldown(out _, out _), Is.False, "Unowned skill has no HUD cooldown.");
            inventory.Acquire(definition, out _);
            Assert.That(skill.TryGetCooldown(out var remaining, out var interval), Is.True);
            Assert.That(interval, Is.EqualTo(2f));
            Assert.That(remaining, Is.EqualTo(2f), "The first cast waits a full interval.");
            skill.Step(0.75f);
            skill.TryGetCooldown(out remaining, out _);
            Assert.That(remaining, Is.EqualTo(1.25f).Within(0.0001f));
            source.Playing = false;
            skill.Step(1f);
            skill.TryGetCooldown(out remaining, out _);
            Assert.That(remaining, Is.EqualTo(1.25f).Within(0.0001f), "Pause holds the cooldown.");
            source.Playing = true;
            skill.Step(1.25f);
            Assert.That(skill.CastCount, Is.EqualTo(1));
            skill.TryGetCooldown(out remaining, out _);
            Assert.That(remaining, Is.EqualTo(2f), "A cast restarts the full cooldown.");
            source.Terminal = true;
            Assert.That(skill.TryGetCooldown(out _, out _), Is.False);
        }

        [Test]
        public void OwnerCooldownMultiplier_ShortensCooldownAndHudInterval()
        {
            source.CooldownMultiplier = 0.9f;
            inventory.Acquire(definition, out _);
            Assert.That(skill.TryGetCooldown(out var remaining, out var interval), Is.True);
            Assert.That(interval, Is.EqualTo(1.8f).Within(0.0001f), "HUD interval shows the reduced cooldown.");
            Assert.That(remaining, Is.EqualTo(1.8f).Within(0.0001f));
            skill.Step(1.7f);
            Assert.That(skill.CastCount, Is.Zero);
            skill.Step(0.2f);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void OwnerCooldownMultiplier_ChangeKeepsRunningCooldown_AndAppliesFromNextCooldown()
        {
            inventory.Acquire(definition, out _);
            skill.Step(1f);
            source.CooldownMultiplier = 0.9f;
            skill.TryGetCooldown(out var remaining, out var interval);
            Assert.That(interval, Is.EqualTo(2f), "A running cooldown ignores the new multiplier.");
            Assert.That(remaining, Is.EqualTo(1f).Within(0.0001f));
            skill.Step(0.9f);
            Assert.That(skill.CastCount, Is.Zero, "Still 2s total, not 1.8s.");
            skill.Step(0.2f);
            Assert.That(skill.CastCount, Is.EqualTo(1));

            skill.TryGetCooldown(out remaining, out interval);
            Assert.That(interval, Is.EqualTo(1.8f).Within(0.0001f), "The next cooldown starts with the new multiplier.");
            skill.Step(1.85f);
            Assert.That(skill.CastCount, Is.EqualTo(2));
        }

        [Test]
        public void OwnerCooldownMultiplier_RemovedMidCooldownRestoresFullCooldownFromNextOne()
        {
            source.CooldownMultiplier = 0.9f;
            inventory.Acquire(definition, out _);
            skill.Step(1f);
            source.CooldownMultiplier = 1f;
            skill.Step(0.85f);
            Assert.That(skill.CastCount, Is.EqualTo(1), "The cooldown started before the change stays reduced.");
            skill.Step(1.9f);
            Assert.That(skill.CastCount, Is.EqualTo(1), "The next cooldown is the full interval again.");
            skill.Step(0.2f);
            Assert.That(skill.CastCount, Is.EqualTo(2));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void OwnerCooldownMultiplier_InvalidValueMeansNoReduction(float invalid)
        {
            source.CooldownMultiplier = invalid;
            inventory.Acquire(definition, out _);
            skill.TryGetCooldown(out _, out var interval);
            Assert.That(interval, Is.EqualTo(2f));
            skill.Step(2f);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void OwnerCooldownMultiplier_ResetRelatchesForNewRun()
        {
            source.CooldownMultiplier = 0.9f;
            inventory.Acquire(definition, out _);
            skill.Step(1f);
            source.CooldownMultiplier = 1f;
            skill.ResetRuntime();
            skill.TryGetCooldown(out _, out var interval);
            Assert.That(interval, Is.EqualTo(2f), "A reset starts a new cooldown with the current multiplier.");
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(5)]
        public void ReadsCurrentOwnedLevelAndDamage(int level)
        {
            inventory.TryStore(definition, level, out _);
            skill.Step(2);
            Assert.That(skill.LastLevel, Is.EqualTo(level));
            Assert.That(skill.LastDamage, Is.EqualTo(level * 10));
        }

        [Test]
        public void EquivalentConfiguredAsset_DoesNotOverrideOwnedNumbers()
        {
            inventory.Acquire(definition, out _);
            var alias = CreateDefinition("owned", 999);
            skill.Configure(inventory, source, alias);
            skill.Step(2);
            Assert.That(skill.LastDamage, Is.EqualTo(10));
        }

        [Test]
        public void LevelUpKeepsCooldownAndUsesNewLevel()
        {
            inventory.Acquire(definition, out _);
            skill.Step(1);
            inventory.Acquire(definition, out _);
            skill.Step(1);
            Assert.That(skill.CastCount, Is.EqualTo(1));
            Assert.That(skill.LastLevel, Is.EqualTo(2));
        }

        [Test]
        public void PauseRetainsCooldownWithoutAdvancingEffects()
        {
            inventory.Acquire(definition, out _);
            skill.Step(1);
            source.Playing = false;
            skill.Step(100);
            Assert.That(skill.AdvanceCount, Is.EqualTo(1));
            source.Playing = true;
            skill.Step(1);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void CastGatePreservesCooldownButAdvancesEffects()
        {
            inventory.Acquire(definition, out _);
            skill.Step(1);
            source.Casting = false;
            skill.Step(100);
            Assert.That(skill.AdvanceCount, Is.EqualTo(2));
            Assert.That(skill.CastCount, Is.Zero);
            source.Casting = true;
            skill.Step(0.5f);
            Assert.That(skill.CastCount, Is.Zero);
            skill.Step(0.5f);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void CastGateChangedByEffectCallbackBlocksSameFrameCast()
        {
            inventory.Acquire(definition, out _);
            skill.OnAdvance = () => source.Casting = false;
            skill.Step(2);
            Assert.That(skill.CastCount, Is.Zero);
            skill.OnAdvance = null;
            source.Casting = true;
            skill.Step(1);
            Assert.That(skill.CastCount, Is.Zero);
            skill.Step(1);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void TerminalLifetimeClearsEffectsEvenAtZeroDeltaAndWhilePaused()
        {
            inventory.Acquire(definition, out _);
            skill.Step(2);
            Assert.That(skill.HasEffects, Is.True);
            source.Playing = false;
            source.Terminal = true;
            skill.Step(0);
            Assert.That(skill.HasEffects, Is.False);
            source.Terminal = false;
            source.Playing = true;
            skill.Step(1);
            Assert.That(skill.CastCount, Is.EqualTo(1));
            skill.Step(1);
            Assert.That(skill.CastCount, Is.EqualTo(2));
        }

        [Test]
        public void DisabledSourceOrInventory_DoNotAdvance()
        {
            inventory.Acquire(definition, out _);
            source.enabled = false;
            skill.Step(2);
            source.enabled = true;
            inventory.enabled = false;
            skill.Step(2);
            Assert.That(skill.CastCount, Is.Zero);
            Assert.That(skill.AdvanceCount, Is.Zero);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void InvalidDelta_DoesNotAdvance(float delta)
        {
            inventory.Acquire(definition, out _);
            skill.Step(delta);
            skill.Step(1);
            Assert.That(skill.CastCount, Is.Zero);
            Assert.That(skill.AdvanceCount, Is.EqualTo(1));
        }

        [Test]
        public void ResetImmediatelyClearsEffectsAndStartsFullCooldown()
        {
            inventory.Acquire(definition, out _);
            skill.Step(1.5f);
            var clears = skill.ClearCount;
            source.RequestReset();
            Assert.That(skill.ClearCount, Is.EqualTo(clears + 1));
            skill.Step(0.5f);
            Assert.That(skill.CastCount, Is.Zero);
            skill.Step(1.5f);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void LossImmediatelyClearsAndReacquisitionStartsNewCooldown()
        {
            inventory.Acquire(definition, out _);
            skill.Step(1.5f);
            var clears = skill.ClearCount;
            inventory.ResetInventory();
            Assert.That(skill.ClearCount, Is.EqualTo(clears + 1));
            inventory.Acquire(definition, out _);
            skill.Step(0.5f);
            Assert.That(skill.CastCount, Is.Zero);
        }

        [Test]
        public void DisableClearsAndKeepsNewRunSubscription()
        {
            inventory.Acquire(definition, out _);
            skill.enabled = false;
            var clears = skill.ClearCount;
            source.RequestReset();
            Assert.That(skill.ClearCount, Is.EqualTo(clears + 1));
            skill.Step(100);
            Assert.That(skill.CastCount, Is.Zero);
        }

        [Test]
        public void ResetDuringEffectAdvance_AbortsOldRunCast()
        {
            inventory.Acquire(definition, out _);
            skill.OnAdvance = source.RequestReset;
            skill.Step(2);
            Assert.That(skill.CastCount, Is.Zero);
        }

        [TestCase(0f)]
        [TestCase(0.1f)]
        public void DestroyedSeparateSource_ClearsEffectsEvenWithoutElapsedTime(float deltaTime)
        {
            var separate = NewObject("Separate source");
            var separateSource = separate.AddComponent<FoundationSource>();
            skill.Configure(inventory, separateSource, definition);
            inventory.Acquire(definition, out _);
            skill.Step(2);
            Assert.That(skill.HasEffects, Is.True);
            var clears = skill.ClearCount;
            Object.DestroyImmediate(separate);
            skill.Step(deltaTime);
            Assert.That(skill.HasEffects, Is.False);
            Assert.That(skill.ClearCount, Is.EqualTo(clears + 1));
        }

        [TestCase(0f)]
        [TestCase(0.1f)]
        public void DestroyedProjectileOwner_ClearsBeforeFalseSimulationGate(float deltaTime)
        {
            var separate = NewObject("Projectile owner");
            using (var runner = new SkillProjectileRunner(separate.transform, 1,
                canContinue: () => separate != null))
            {
                runner.Launch(Vector2.zero, Vector2.right, 10, 8, 5, 0.2f, 1);
                Assert.That(runner.ActiveCount, Is.EqualTo(1));
                Object.DestroyImmediate(separate);
                runner.Step(deltaTime);
                Assert.That(runner.ActiveCount, Is.Zero);
            }
        }

        [Test]
        public void ReentrantStepDuringCast_DoesNotCastTwice()
        {
            inventory.Acquire(definition, out _);
            skill.OnCast = () => skill.Step(2);
            skill.Step(2);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void ReconfigureUnsubscribesPreviousOwnerAndSource()
        {
            inventory.Acquire(definition, out _);
            var other = NewObject("Other");
            var otherInventory = other.AddComponent<SkillInventory>();
            var otherSource = other.AddComponent<FoundationSource>();
            otherInventory.Acquire(definition, out _);
            skill.Configure(otherInventory, otherSource, definition);
            var clears = skill.ClearCount;
            source.RequestReset();
            inventory.ResetInventory();
            Assert.That(skill.ClearCount, Is.EqualTo(clears));
            skill.Step(2);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void MissingIntervalOrNonPositiveDamage_DoesNotCast()
        {
            inventory.Acquire(definition, out _);
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("levels").GetArrayElementAtIndex(0)
                .FindPropertyRelative("effects").GetArrayElementAtIndex(1)
                .FindPropertyRelative("effectId").stringValue = "different";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            skill.Step(100);
            Assert.That(skill.CastCount, Is.Zero);
        }

        [Test]
        public void RadiusQuery_DeduplicatesParentCollidersAndExcludesOwnerDeadDisabledAndLayers()
        {
            var owner = NewObject("QueryOwner");
            owner.AddComponent<FoundationTarget>();
            owner.AddComponent<CircleCollider2D>();
            var first = Target("First", new Vector2(1, 0));
            var child = NewObject("ChildCollider");
            child.transform.SetParent(first.transform, false);
            child.AddComponent<CircleCollider2D>();
            var second = Target("Second", new Vector2(2, 0));
            Target("Dead", new Vector2(1, 1)).Alive = false;
            Target("Disabled", new Vector2(1, -1)).enabled = false;
            Target("LayerExcluded", new Vector2(0, 1)).gameObject.layer = 2;
            Physics2D.SyncTransforms();
            var result = new List<SkillTarget>();
            SkillTargetQuery.Collect(Vector2.zero, 4, 1, owner.transform, result);
            Assert.That(result.Count, Is.EqualTo(2));
            Assert.That(result[0].Component, Is.SameAs(first));
            Assert.That(result[1].Component, Is.SameAs(second));
        }

        [Test]
        public void SweepQuery_OrdersByContactAndClipsRange()
        {
            var near = Target("Near", new Vector2(1, 0));
            var far = Target("Far", new Vector2(3, 0));
            Target("Beyond", new Vector2(10, 0));
            Target("OffAxis", new Vector2(1, 3));
            Physics2D.SyncTransforms();
            var result = new List<SkillTarget>();
            SkillTargetQuery.CollectAlong(Vector2.zero, Vector2.right, 4, 0.1f, 1, source.transform, result);
            Assert.That(result.Count, Is.EqualTo(2));
            Assert.That(result[0].Component, Is.SameAs(near));
            Assert.That(result[1].Component, Is.SameAs(far));
        }

        [Test]
        public void DestroyedRecipientSnapshot_IsInvalid()
        {
            var target = Target("Temporary", Vector2.one);
            var snapshot = new SkillTarget(target, target);
            Object.DestroyImmediate(target.gameObject);
            Assert.That(snapshot.IsValid, Is.False);
        }

        [TestCase(1f, 0f)]
        [TestCase(-1f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(0f, -1f)]
        [TestCase(1f, 1f)]
        public void ProjectileBoundary_ClipsSweepHitsInsideAndRemoves(float x, float y)
        {
            var origin = new Vector2(15000, 15000);
            var direction = new Vector2(x, y).normalized;
            source.PlayableArea = new Rect(origin - Vector2.one, Vector2.one * 2);
            var inside = Target("Inside boundary", origin + direction * 0.5f);
            var outside = Target("Outside boundary", origin + direction * 3);
            // Even if a large outside collider overlaps the clipped sweep it must not be damaged.
            outside.GetComponent<CircleCollider2D>().radius = 2f;
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(source.transform, 1))
            {
                runner.Launch(origin, direction, 10, 5, 6, 0.2f, 0);
                runner.Step(0.4f);
                runner.Step(0.4f);
                Assert.That(inside.Hits, Is.EqualTo(1));
                Assert.That(outside.Hits, Is.Zero);
                Assert.That(runner.ActiveCount, Is.Zero);
            }
        }

        [TestCase(0f, 0f)]
        [TestCase(1f, 0f)]
        [TestCase(0f, 1f)]
        [TestCase(-1f, 0f)]
        public void ProjectileBoundary_OutsideOrOutwardEdgeOriginCannotDamage(float x, float y)
        {
            var origin = new Vector2(15000, 15000);
            source.PlayableArea = new Rect(origin + new Vector2(-2, -1), new Vector2(2, 2));
            var target = Target("Outside", origin + Vector2.right);
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(source.transform, 1))
            {
                runner.Launch(origin + new Vector2(x, y), Vector2.right, 10, 5, 6, 1, 0);
                runner.Step(1);
                Assert.That(target.Hits, Is.Zero);
                Assert.That(runner.ActiveCount, Is.Zero);
            }
        }

        [Test] public void ProjectileBoundary_RangeStillLimitsMovementBeforeEdge()
        {
            source.PlayableArea = new Rect(14990, 14990, 20, 20);
            using (var runner = new SkillProjectileRunner(source.transform, 1))
            {
                runner.Launch(new Vector2(15000, 15000), Vector2.right, 10, 1, 2, 0.2f, 0);
                runner.Step(1);
                Assert.That(runner.GetPosition(0).x, Is.EqualTo(15001));
                runner.Step(1);
                Assert.That(runner.ActiveCount, Is.Zero);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ProjectileBoundary_MapBoundaryColliderStopsButOrdinaryObstacleDoesNot(bool boundary)
        {
            var layer = LayerMask.NameToLayer(boundary ? "MapBoundary" : "Obstacle");
            Assert.That(layer, Is.GreaterThanOrEqualTo(0));
            var origin = new Vector2(15000, 15000);
            var wall = NewObject("Wall");
            wall.layer = layer;
            wall.transform.position = origin + Vector2.right;
            wall.AddComponent<BoxCollider2D>().size = new Vector2(0.1f, 10);
            var beyond = Target("Beyond wall", origin + Vector2.right * 3);
            Physics2D.SyncTransforms();
            using (var runner = new SkillProjectileRunner(source.transform, 1))
            {
                runner.Launch(origin, Vector2.right, 10, 5, 6, 0.2f, 0);
                runner.Step(1);
                Assert.That(beyond.Hits, Is.EqualTo(boundary ? 0 : 1));
                Assert.That(runner.ActiveCount, Is.EqualTo(boundary ? 0 : 1));
            }
        }

        [Test] public void ProjectileBoundary_PauseRetainsUntilResumedAtExactEdge()
        {
            source.PlayableArea = new Rect(14999, 14999, 2, 2);
            var simulate = false;
            using (var runner = new SkillProjectileRunner(source.transform, 1, canContinue: () => simulate))
            {
                runner.Launch(new Vector2(15000, 15000), Vector2.right, 10, 1, 6, 0.2f, 0);
                runner.Step(10);
                Assert.That(runner.ActiveCount, Is.EqualTo(1));
                simulate = true;
                runner.Step(1);
                Assert.That(runner.ActiveCount, Is.Zero);
            }
        }

        [Test] public void ProjectileMapLookup_OncePerStepIncludingMissingArea()
        {
            using (var runner = new SkillProjectileRunner(source.transform, 1))
            {
                runner.Step(0.1f);
                Assert.That(source.AreaReadCount, Is.Zero, "An empty runner must not search for a map.");
                for (var i = 0; i < 16; i++)
                    runner.Launch(new Vector2(15000, 15000), Vector2.right, 10, 1, 6, 0.2f, 0);
                runner.Step(0.1f);
                Assert.That(source.AreaReadCount, Is.EqualTo(1));
                runner.Step(0.1f);
                Assert.That(source.AreaReadCount, Is.EqualTo(2));
            }
        }

        [Test] public void ReusedQueries_NestedRecipientQueryDoesNotCorruptOuterQuery()
        {
            var origin = new Vector2(15000, 15000);
            var near = Target("Nested near", origin + Vector2.right);
            var far = Target("Nested far", origin + Vector2.right * 3);
            Physics2D.SyncTransforms();
            var nested = new List<SkillTarget>();
            var outer = new List<SkillTarget>();
            near.OnAlive = () =>
            {
                near.OnAlive = null;
                SkillTargetQuery.Collect(origin + Vector2.right * 3, 0.1f, 1, source.transform, nested);
            };
            SkillTargetQuery.Collect(origin, 4, 1, source.transform, outer);
            Assert.That(outer.Count, Is.EqualTo(2));
            Assert.That(outer[0].Component, Is.SameAs(near));
            Assert.That(outer[1].Component, Is.SameAs(far));
            Assert.That(nested.Count, Is.EqualTo(1));
            Assert.That(nested[0].Component, Is.SameAs(far));
            // A reused workspace must clear its deduplication set between query kinds.
            for (var i = 0; i < 8; i++)
            {
                SkillTargetQuery.CollectAlong(origin, Vector2.right, 4, 0.1f, 1, source.transform, outer);
                Assert.That(outer.Count, Is.EqualTo(2));
                SkillTargetQuery.Collect(origin, 4, 1, source.transform, outer);
                Assert.That(outer.Count, Is.EqualTo(2));
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void ExternalLevel_CastsWithoutInventory(int level)
        {
            source.External = true;
            source.ExternalLevel = level;
            skill.Configure(null, source, definition);
            skill.Step(2);
            Assert.That(skill.CastCount, Is.EqualTo(1));
            Assert.That(skill.LastLevel, Is.EqualTo(level));
            Assert.That(skill.LastDamage, Is.EqualTo(level * 10));
            Assert.That(skill.AdvanceCount, Is.EqualTo(1));
        }

        [Test]
        public void ExternalLevel_ChangesForNextCastWithoutResettingCooldown()
        {
            source.External = true;
            skill.Configure(null, source, definition);
            skill.Step(1);
            source.ExternalLevel = 3;
            skill.Step(1);
            Assert.That(skill.CastCount, Is.EqualTo(1));
            Assert.That(skill.LastDamage, Is.EqualTo(30));
        }

        [TestCase(0)]
        [TestCase(SkillDefinition.MaxLevel + 1)]
        public void InvalidExternalLevel_ClearsEffectsAndDoesNotFallback(int level)
        {
            inventory.Acquire(definition, out _);
            source.External = true;
            skill.Step(2);
            source.ExternalLevel = level;
            skill.Step(0);
            Assert.That(skill.HasEffects, Is.False);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void MissingExternalProvider_DoesNotFallbackToOwnedSlot()
        {
            inventory.Acquire(definition, out _);
            source.External = true;
            source.HasLevel = false;
            skill.Step(2);
            Assert.That(skill.CastCount, Is.Zero);
        }

        [Test]
        public void ExternalMode_IgnoresInventoryAndUsesConfiguredDefinition()
        {
            inventory.Acquire(definition, out _);
            var alias = CreateDefinition("owned", 999);
            source.External = true;
            skill.Configure(inventory, source, alias);
            inventory.enabled = false;
            skill.Step(2);
            Assert.That(skill.LastDamage, Is.EqualTo(999));
            var clears = skill.ClearCount;
            inventory.ResetInventory();
            Assert.That(skill.ClearCount, Is.EqualTo(clears));
            skill.Step(2);
            Assert.That(skill.CastCount, Is.EqualTo(2));
        }

        [Test]
        public void ExternalPauseAndReset_PreserveThenClearExecution()
        {
            source.External = true;
            skill.Configure(null, source, definition);
            skill.Step(1);
            source.Playing = false;
            skill.Step(100);
            Assert.That(skill.AdvanceCount, Is.EqualTo(1));
            source.Playing = true;
            skill.Step(1);
            Assert.That(skill.HasEffects, Is.True);
            source.RequestReset();
            Assert.That(skill.HasEffects, Is.False);
            skill.Step(1);
            Assert.That(skill.CastCount, Is.EqualTo(1));
        }

        [Test]
        public void ExternalResetDuringAdvance_AbortsCast()
        {
            source.External = true;
            skill.Configure(null, source, definition);
            skill.OnAdvance = source.RequestReset;
            skill.Step(2);
            Assert.That(skill.CastCount, Is.Zero);
        }

        [Test]
        public void ExternalToPlayerReconfigure_RestoresOwnershipRequirement()
        {
            source.External = true;
            skill.Configure(null, source, definition);
            skill.Step(2);
            source.External = false;
            skill.Configure(inventory, source, definition);
            skill.Step(2);
            Assert.That(skill.CastCount, Is.EqualTo(1));
            inventory.Acquire(definition, out _);
            skill.Step(2);
            Assert.That(skill.CastCount, Is.EqualTo(2));
        }

        private FoundationTarget Target(string name, Vector2 position)
        {
            var go = NewObject(name);
            go.transform.position = position;
            go.AddComponent<CircleCollider2D>();
            return go.AddComponent<FoundationTarget>();
        }

        private GameObject NewObject(string name)
        {
            var go = new GameObject(name);
            created.Add(go);
            return go;
        }

        private SkillDefinition CreateDefinition(string id, float? damage = null)
        {
            var asset = ScriptableObject.CreateInstance<SkillDefinition>();
            created.Add(asset);
            var serialized = new SerializedObject(asset);
            serialized.FindProperty("id").stringValue = id;
            for (var i = 0; i < SkillDefinition.MaxLevel; i++)
            {
                var effects = serialized.FindProperty("levels").GetArrayElementAtIndex(i)
                    .FindPropertyRelative("effects");
                effects.arraySize = 2;
                effects.GetArrayElementAtIndex(0).FindPropertyRelative("effectId").stringValue = "damage";
                effects.GetArrayElementAtIndex(0).FindPropertyRelative("value").floatValue = damage ?? (i + 1) * 10;
                effects.GetArrayElementAtIndex(1).FindPropertyRelative("effectId").stringValue = "interval";
                effects.GetArrayElementAtIndex(1).FindPropertyRelative("value").floatValue = 2;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }
    }
}
