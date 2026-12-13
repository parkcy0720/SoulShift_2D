using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.AssassinTests
{
    public sealed class RemainingAssassinSource : AutoSkillSource
    {
        public bool Playing = true;
        public bool External;
        public int Level = 1;
        public bool Bounded;
        public Rect Area = new Rect(-10, -10, 20, 20);
        public override bool CanSimulate => Playing;
        public override bool UsesExternalSkillLevel => External;
        public override bool TryGetSkillLevel(out int level) { level = Level; return level >= 1 && level <= 3; }
        public override bool TryGetPlayableArea(out Rect area) { area = Area; return Bounded; }
    }

    public sealed class MarkTestTarget : MonoBehaviour, IDamageable, ISkillDeathNotifier
    {
        public float Health = 1000;
        public int Hits;
        public float Damage;
        public Action Damaged;
        public bool IsAlive => Health > 0;
        public float CurrentHealth => Health;
        public float MaxHealth => 1000;
        public event Action<Vector2> SkillDied;
        public event Action SkillDeathInvalidated;
        public void InvalidateLifetime() => SkillDeathInvalidated?.Invoke();
        private void OnDisable() => InvalidateLifetime();
        public bool TryTakeDamage(DamageInfo info)
        {
            if (!IsAlive || !info.IsValid) return false;
            Hits++; Damage += info.Amount; Health = Mathf.Max(0, Health - info.Amount);
            if (Health <= 0) SkillDied?.Invoke(transform.position);
            Damaged?.Invoke();
            return true;
        }
        public void Die() { Health = 0; SkillDied?.Invoke(transform.position); }
    }

    public sealed class RemainingAssassinSkillTests
    {
        private const string Root = "Assets/_Project/Scripts/Skills/Automatic/Characters/Assassin/";
        private readonly List<Object> created = new List<Object>();
        private SkillInventory inventory;
        private RemainingAssassinSource source;
        private GameObject owner;
        [SetUp] public void SetUp()
        {
            // EditMode does not guarantee the runtime OnDisable/OnDestroy callbacks.
            // Start each isolated fixture with the same static lifecycle reset as Play.
            ResetStaticMarks();
            owner = NewObject("Remaining Assassin owner");
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<RemainingAssassinSource>();
        }
        [TearDown] public void TearDown()
        {
            foreach (var item in created)
                if (item is GameObject go && go != null)
                    foreach (var skill in go.GetComponents<AutoSkillBehaviour>()) skill.ResetRuntime();
            for (var i = created.Count - 1; i >= 0; i--) if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear(); SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Cleanup();
            ResetStaticMarks();
        }
        private static void ResetStaticMarks() => typeof(DeathMarkSkill)
            .GetMethod("ResetReservations",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static)
            .Invoke(null,null);
        [TestCase(1, 40f, 3, 1)] [TestCase(2, 46f, 4, 1)]
        [TestCase(3, 52f, 5, 2)] [TestCase(4, 58f, 6, 2)] [TestCase(5, 64f, 7, 3)]
        public void ShadowLegacyFixtureMatchesSpec(int level, float damage, int targets, int clones)
        {
            var definition = Load("ShadowPursuit");
            Assert.That(definition.IsValid, Is.True);
            Assert.That(Value(definition, level, "damage"), Is.EqualTo(damage));
            Assert.That(Value(definition, level, "targets"), Is.EqualTo(targets));
            Assert.That(Value(definition, level, "clones"), Is.EqualTo(clones));
            Assert.That(Value(definition, level, "range"), Is.EqualTo(4));
            Assert.That(Value(definition, level, "interval"), Is.EqualTo(5));
        }
        [TestCase(1, 30f, 2, 3)] [TestCase(2, 34.5f, 2, 4)]
        [TestCase(3, 39f, 3, 5)] [TestCase(4, 43.5f, 3, 6)] [TestCase(5, 48f, 4, 7)]
        public void MarkLegacyFixtureMatchesSpec(int level, float damage, int marks, int shards)
        {
            var definition = Load("DeathMark");
            Assert.That(definition.IsValid, Is.True);
            Assert.That(Value(definition, level, "damage"), Is.EqualTo(damage));
            Assert.That(Value(definition, level, "marks"), Is.EqualTo(marks));
            Assert.That(Value(definition, level, "shards"), Is.EqualTo(shards));
            Assert.That(Value(definition, level, "range"), Is.EqualTo(2));
            Assert.That(Value(definition, level, "duration"), Is.EqualTo(5));
            Assert.That(Value(definition, level, "interval"), Is.EqualTo(6));
        }
        [TestCase(1, 3)] [TestCase(3, 5)] [TestCase(5, 7)]
        public void SharedShadowBudgetHitsUniqueTargetsOnce(int level, int expected)
        {
            var targets = Targets(9);
            var child = NewObject("Additional collider");
            child.transform.SetParent(targets[0].transform, false);
            child.AddComponent<CircleCollider2D>().radius = .02f;
            var skill = Shadow(level);
            Physics2D.SyncTransforms();
            skill.Step(5);
            skill.Step(1);
            for (var i = 0; i < targets.Count; i++)
                Assert.That(targets[i].Hits, Is.EqualTo(i < expected ? 1 : 0), "target " + i);
            Assert.That(skill.PendingStrikes, Is.Zero);
            Assert.That(source.transform.position, Is.EqualTo(Vector3.zero), "Shadows never teleport actor.");
        }
        [TestCase(1, 3, 1)] [TestCase(3, 5, 2)] [TestCase(5, 7, 3)]
        public void DefaultShadowPolicyGivesEachCloneItsOwnTargetBudget(int level, int targetsPerClone, int clones)
        {
            var targets = Targets(9);
            var skill = owner.AddComponent<ShadowPursuitSkill>();
            var definition = Load("ShadowPursuit");
            inventory.TryStore(definition, level, out _);
            skill.Configure(inventory, source, definition); skill.SetTargetLayers(1);
            Physics2D.SyncTransforms(); skill.Step(5); skill.Step(1);
            for (var i = 0; i < targets.Count; i++)
                Assert.That(targets[i].Hits, Is.EqualTo(i < targetsPerClone ? clones : 0), "target " + i);
        }
        [Test] public void ShadowPauseFreezesSequenceAndResetFromFirstHitAbortsIt()
        {
            var targets = Targets(5);
            var skill = Shadow(1);
            Physics2D.SyncTransforms();
            skill.Step(5);
            Assert.That(targets[0].Hits, Is.EqualTo(1));
            source.Playing = false;
            skill.Step(100);
            Assert.That(targets[1].Hits, Is.Zero);
            source.Playing = true;
            targets[1].Damaged = source.RequestReset;
            skill.Step(1);
            Assert.That(targets[1].Hits, Is.EqualTo(1));
            Assert.That(targets[2].Hits, Is.Zero);
            Assert.That(skill.PendingStrikes, Is.Zero);
        }
        [Test] public void ShadowRechecksBoundaryAndSkipsDeadTarget()
        {
            var targets = Targets(4);
            var skill = Shadow(1);
            source.Bounded = true;
            source.Area = new Rect(-1, -1, 3, 2);
            Physics2D.SyncTransforms();
            skill.Step(5);
            targets[1].transform.position = new Vector3(8, 0);
            targets[2].Die();
            skill.Step(1);
            Assert.That(targets[0].Hits, Is.EqualTo(1));
            Assert.That(targets[1].Hits, Is.Zero);
            Assert.That(targets[2].Hits, Is.Zero);
        }
        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void ExternalShadowWorksWithoutInventory(int level)
        {
            var targets = Targets(8);
            var skill = owner.AddComponent<ShadowPursuitSkill>();
            skill.SetTargetBudget(ShadowTargetBudget.SharedByClones);
            source.External = true; source.Level = level;
            skill.Configure(null, source, Load("ShadowPursuit"));
            skill.SetTargetLayers(1);
            Physics2D.SyncTransforms();
            skill.Step(5); skill.Step(1);
            var hits = 0; foreach (var target in targets) hits += target.Hits;
            Assert.That(hits, Is.EqualTo(level + 2));
        }
        [Test] public void MarksRequireConfirmedDeathAndNeverDamageOnApplication()
        {
            var targets = Targets(3);
            var skill = Mark(1);
            Physics2D.SyncTransforms();
            skill.Step(6);
            Assert.That(skill.MarkCount, Is.EqualTo(2));
            Assert.That(targets[0].Hits, Is.Zero);
            targets[0].Die();
            skill.Step(.01f);
            Assert.That(skill.MarkCount, Is.EqualTo(1));
            Assert.That(skill.ActiveShardCount, Is.EqualTo(3));
            skill.Step(.1f);
            Assert.That(targets[1].Damage, Is.EqualTo(30).Within(.001));
        }
        [Test] public void MarkExpiryUnsubscribesBeforeLaterDeath()
        {
            var targets = Targets(1);
            var skill = Mark(1);
            Physics2D.SyncTransforms();
            skill.Step(6); skill.Step(5);
            Assert.That(skill.MarkCount, Is.Zero);
            targets[0].Die(); skill.Step(.01f);
            Assert.That(skill.ActiveShardCount, Is.Zero);
        }
        [Test] public void MarkDespawnAndMissingNotifierNeverEmitShards()
        {
            var targets = Targets(1);
            var noNotifier = NewObject("No notifier");
            noNotifier.transform.position = Vector3.right;
            noNotifier.AddComponent<CircleCollider2D>().radius = .02f;
            noNotifier.AddComponent<DaggerTestTarget>();
            var skill = Mark(1);
            Physics2D.SyncTransforms();
            skill.Step(6);
            Assert.That(skill.MarkCount, Is.EqualTo(1));
            targets[0].gameObject.SetActive(false);
            skill.Step(.01f);
            Assert.That(skill.MarkCount, Is.Zero);
            Assert.That(skill.ActiveShardCount, Is.Zero);
        }
        [Test] public void MarkPauseRetainsDeathUntilResumeAndLossClearsSubscriptions()
        {
            var targets = Targets(1);
            var skill = Mark(1);
            Physics2D.SyncTransforms(); skill.Step(6);
            source.Playing = false;
            targets[0].Die(); skill.Step(20);
            Assert.That(skill.ActiveShardCount, Is.Zero);
            Assert.That(skill.MarkCount, Is.EqualTo(1));
            source.Playing = true; skill.Step(.01f);
            Assert.That(skill.ActiveShardCount, Is.EqualTo(3));
            inventory.ResetInventory();
            Assert.That(skill.MarkCount, Is.Zero);
            Assert.That(skill.ActiveShardCount, Is.Zero);
        }
        [Test] public void ResetBeforeQueuedDeathDiscardsOldShards()
        {
            var targets = Targets(1); var skill = Mark(1);
            Physics2D.SyncTransforms(); skill.Step(6);
            targets[0].Die(); source.RequestReset(); skill.Step(.01f);
            Assert.That(skill.MarkCount, Is.Zero);
            Assert.That(skill.ActiveShardCount, Is.Zero);
        }
        [Test] public void BoundaryExcludesCandidateAndDeathOutsideMap()
        {
            var targets = Targets(2); var skill = Mark(1);
            source.Bounded = true; source.Area = new Rect(-1, -1, 1.6f, 2);
            Physics2D.SyncTransforms(); skill.Step(6);
            Assert.That(skill.MarkCount, Is.EqualTo(1));
            targets[0].transform.position = new Vector3(3, 0); targets[0].Die(); skill.Step(.01f);
            Assert.That(skill.ActiveShardCount, Is.Zero);
        }
        [TestCase(1)] [TestCase(2)] [TestCase(3)]
        public void ExternalMarkUsesSharedLevelWithoutInventory(int level)
        {
            var targets = Targets(4);
            var skill = owner.AddComponent<DeathMarkSkill>();
            skill.SetRefreshPolicy(DeathMarkRefreshPolicy.KeepExisting);
            source.External = true; source.Level = level;
            skill.Configure(null, source, Load("DeathMark")); skill.SetTargetLayers(1);
            Physics2D.SyncTransforms(); skill.Step(6);
            Assert.That(skill.MarkCount, Is.EqualTo(level == 3 ? 3 : 2));
            targets[0].Die(); skill.Step(.01f);
            Assert.That(skill.ActiveShardCount, Is.EqualTo(level + 2));
        }
        [Test] public void DuplicateDeathNotificationsEmitOneSnapshotVolley()
        {
            var targets = Targets(1); var skill = Mark(1);
            var child=NewObject("Second marked collider"); child.transform.SetParent(targets[0].transform,false);
            child.AddComponent<CircleCollider2D>().radius=.02f;
            Physics2D.SyncTransforms(); skill.Step(6);
            Assert.That(skill.MarkCount, Is.EqualTo(1));
            var definition = Load("DeathMark");
            for (var i=0;i<4;i++) inventory.Acquire(definition,out _);
            targets[0].Die(); targets[0].Die(); skill.Step(.01f);
            Assert.That(skill.ActiveShardCount, Is.EqualTo(3), "Already applied mark keeps its cast-time level.");
            Assert.That(skill.MarkCount, Is.Zero);
        }
        [Test] public void DifferentCastersCannotStackMarksOnSameTarget()
        {
            var targets=Targets(1); var first=Mark(1);
            var secondOwner=NewObject("Second assassin");
            var secondSource=secondOwner.AddComponent<RemainingAssassinSource>();
            var second=secondOwner.AddComponent<DeathMarkSkill>();
            secondSource.External=true;
            second.Configure(null,secondSource,Load("DeathMark")); second.SetTargetLayers(1);
            second.SetRefreshPolicy(DeathMarkRefreshPolicy.KeepExisting);
            Physics2D.SyncTransforms(); first.Step(6); second.Step(6);
            targets[0].Die(); first.Step(.01f); second.Step(.01f);
            Assert.That(first.ActiveShardCount,Is.EqualTo(3));
            Assert.That(second.ActiveShardCount,Is.Zero);
            Assert.That(second.MarkCount,Is.Zero);
        }
        [Test] public void CompetingCasterSkipsReservedTargetsWithoutSpendingBudget()
        {
            var targets=Targets(4); var first=Mark(1);
            var other=NewObject("Competing caster"); var otherSource=other.AddComponent<RemainingAssassinSource>();
            otherSource.External=true;
            var second=other.AddComponent<DeathMarkSkill>();
            second.Configure(null,otherSource,Load("DeathMark")); second.SetTargetLayers(1);
            Physics2D.SyncTransforms(); first.Step(6); second.Step(6);
            Assert.That(first.MarkCount,Is.EqualTo(2)); Assert.That(second.MarkCount,Is.EqualTo(2));
            targets[2].Die(); second.Step(.01f);
            Assert.That(second.ActiveShardCount,Is.EqualTo(3));
            Assert.That(first.ActiveShardCount,Is.Zero);
        }
        [Test] public void ClearedCasterReleasesReservationForAnotherCaster()
        {
            Targets(1); var first=Mark(1);
            var other=NewObject("Next caster"); var otherSource=other.AddComponent<RemainingAssassinSource>();
            otherSource.External=true;
            var second=other.AddComponent<DeathMarkSkill>(); second.Configure(null,otherSource,Load("DeathMark")); second.SetTargetLayers(1);
            Physics2D.SyncTransforms(); first.Step(6); second.Step(6);
            Assert.That(second.MarkCount,Is.Zero);
            first.ResetRuntime(); second.Step(6);
            Assert.That(second.MarkCount,Is.EqualTo(1));
        }
        [Test] public void LifecycleInvalidationImmediatelyReleasesMarkBeforeAnyCasterStep()
        {
            var targets=Targets(1); var first=Mark(1);
            Physics2D.SyncTransforms(); first.Step(6);
            targets[0].InvalidateLifetime();
            Assert.That(first.MarkCount,Is.Zero);
            targets[0].Health=1000;
            var other=NewObject("Reused target caster"); var otherSource=other.AddComponent<RemainingAssassinSource>(); otherSource.External=true;
            var second=other.AddComponent<DeathMarkSkill>(); second.Configure(null,otherSource,Load("DeathMark")); second.SetTargetLayers(1);
            second.Step(6); Assert.That(second.MarkCount,Is.EqualTo(1));
            targets[0].Die(); first.Step(.01f); second.Step(.01f);
            Assert.That(first.ActiveShardCount,Is.Zero);
            Assert.That(second.ActiveShardCount,Is.EqualTo(3));
        }
        [Test] public void ConfirmedDeathSurvivesLaterLifecycleInvalidationAndDestroy()
        {
            var targets=Targets(1); var skill=Mark(1);
            Physics2D.SyncTransforms(); skill.Step(6);
            targets[0].Die(); targets[0].InvalidateLifetime(); Object.DestroyImmediate(targets[0].gameObject);
            skill.Step(.01f); Assert.That(skill.ActiveShardCount,Is.EqualTo(3));
        }
        [Test] public void SameCasterRecastDoesNotRefreshExistingMarkLifetime()
        {
            var targets=Targets(1); var skill=owner.AddComponent<DeathMarkSkill>(); var definition=Load("DeathMark");
            var serialized=new SerializedObject(definition);
            var effects=serialized.FindProperty("levels").GetArrayElementAtIndex(0).FindPropertyRelative("effects");
            for(var i=0;i<effects.arraySize;i++)
                if(effects.GetArrayElementAtIndex(i).FindPropertyRelative("effectId").stringValue=="interval")
                    effects.GetArrayElementAtIndex(i).FindPropertyRelative("value").floatValue=1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            inventory.TryStore(definition,1,out _); skill.Configure(inventory,source,definition); skill.SetTargetLayers(1);
            Physics2D.SyncTransforms(); skill.Step(1); skill.Step(1);
            Assert.That(skill.MarkCount,Is.EqualTo(1));
            targets[0].transform.position=new Vector3(20,0); Physics2D.SyncTransforms(); skill.Step(4.1f);
            Assert.That(skill.MarkCount,Is.Zero);
            targets[0].Die(); skill.Step(.01f); Assert.That(skill.ActiveShardCount,Is.Zero);
        }
        [Test] public void OldOwnerCleanupCannotReleaseNewReservationAfterStaticReset()
        {
            Targets(1); var first=Mark(1);
            Physics2D.SyncTransforms(); first.Step(6);
            typeof(DeathMarkSkill).GetMethod("ResetReservations",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).Invoke(null,null);
            var other=NewObject("New session caster"); var otherSource=other.AddComponent<RemainingAssassinSource>(); otherSource.External=true;
            var second=other.AddComponent<DeathMarkSkill>(); second.Configure(null,otherSource,Load("DeathMark")); second.SetTargetLayers(1);
            second.Step(6); Assert.That(second.MarkCount,Is.EqualTo(1));
            first.ResetRuntime();
            var thirdObject=NewObject("Third caster"); var thirdSource=thirdObject.AddComponent<RemainingAssassinSource>(); thirdSource.External=true;
            var third=thirdObject.AddComponent<DeathMarkSkill>(); third.Configure(null,thirdSource,Load("DeathMark")); third.SetTargetLayers(1);
            third.Step(6); Assert.That(third.MarkCount,Is.Zero);
        }
        [Test] public void StaticPlayResetDiscardsPendingDeathAndOldCleanupPreservesNewMark()
        {
            var targets=Targets(1); var first=Mark(1);
            Physics2D.SyncTransforms(); first.Step(6); targets[0].Die();
            Assert.That(first.MarkCount,Is.EqualTo(1));
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
            var marksField=typeof(DeathMarkSkill).GetField("allMarks",flags);
            Assert.That(marksField.GetValue(null).GetType().GetProperty("Count").GetValue(marksField.GetValue(null)),Is.EqualTo(1));
            typeof(DeathMarkSkill).GetMethod("ResetReservations",flags).Invoke(null,null);
            Assert.That(marksField.GetValue(null).GetType().GetProperty("Count").GetValue(marksField.GetValue(null)),Is.EqualTo(0));
            targets[0].Health=1000;
            var nextOwner=NewObject("Reload-free new session owner"); var nextSource=nextOwner.AddComponent<RemainingAssassinSource>(); nextSource.External=true;
            var second=nextOwner.AddComponent<DeathMarkSkill>(); second.Configure(null,nextSource,Load("DeathMark")); second.SetTargetLayers(1);
            second.Step(6); Assert.That(second.MarkCount,Is.EqualTo(1));
            first.Step(.01f); Assert.That(first.ActiveShardCount,Is.Zero); Assert.That(first.MarkCount,Is.Zero);
            first.ResetRuntime();
            var thirdOwner=NewObject("Competing reload-free caster"); var thirdSource=thirdOwner.AddComponent<RemainingAssassinSource>(); thirdSource.External=true;
            var third=thirdOwner.AddComponent<DeathMarkSkill>(); third.Configure(null,thirdSource,Load("DeathMark")); third.SetTargetLayers(1);
            third.Step(6); Assert.That(third.MarkCount,Is.Zero,"Old owner cleanup cannot release new target reservation.");
            targets[0].Die(); second.Step(.01f); Assert.That(second.ActiveShardCount,Is.EqualTo(3));
            second.ResetRuntime();
            Assert.That(marksField.GetValue(null).GetType().GetProperty("Count").GetValue(marksField.GetValue(null)),Is.EqualTo(0));
        }
        [Test] public void DestroyedMarkedTargetDoesNotCountAsConfirmedDeath()
        {
            var targets=Targets(1); var skill=Mark(1);
            Physics2D.SyncTransforms(); skill.Step(6);
            Object.DestroyImmediate(targets[0].gameObject); skill.Step(.01f);
            Assert.That(skill.MarkCount,Is.Zero);
            Assert.That(skill.ActiveShardCount,Is.Zero);
        }
        private ShadowPursuitSkill Shadow(int level)
        {
            var skill = owner.AddComponent<ShadowPursuitSkill>(); var definition = Load("ShadowPursuit");
            inventory.TryStore(definition, level, out _);
            skill.Configure(inventory, source, definition); skill.SetTargetLayers(1);
            skill.SetTargetBudget(ShadowTargetBudget.SharedByClones); return skill;
        }
        private DeathMarkSkill Mark(int level)
        {
            var skill = owner.AddComponent<DeathMarkSkill>(); var definition = Load("DeathMark");
            inventory.TryStore(definition, level, out _);
            skill.Configure(inventory, source, definition); skill.SetTargetLayers(1);
            skill.SetRefreshPolicy(DeathMarkRefreshPolicy.KeepExisting); return skill;
        }
        private SkillDefinition Load(string name)
        {
            var definition = Object.Instantiate(SoulShift.Skills.Automatic.Tests.SkillMechanicsFixture.Load(Root + "Skill_Assassin_" + name + ".asset"));
            Assert.That(definition, Is.Not.Null); created.Add(definition); return definition;
        }
        private static float Value(SkillDefinition definition, int level, string key)
        {
            Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
            foreach (var effect in data.Effects) if (effect.EffectId == key) return effect.Value;
            Assert.Fail("Missing " + key); return 0;
        }
        private List<MarkTestTarget> Targets(int count)
        {
            var result = new List<MarkTestTarget>();
            for (var i = 0; i < count; i++)
            {
                var go = NewObject("Target " + i); go.transform.position = new Vector3(.5f + .3f * i, 0);
                go.AddComponent<CircleCollider2D>().radius = .02f;
                result.Add(go.AddComponent<MarkTestTarget>());
            }
            return result;
        }
        private GameObject NewObject(string name) { var go = new GameObject(name); created.Add(go); return go; }
    }
}
