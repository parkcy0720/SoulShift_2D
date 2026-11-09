using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    // #294 회복 장막: 플레이어 추적·장막 1개 갱신·영혼(회복 거부) 중 유지·보수안 Lv1~10 (2026-11-09 사용자 결정).
    public sealed class MageHealVeilTests
    {
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Mage/Skill_MageHealVeil.asset";
        private static readonly Vector2 Origin = new Vector2(2400f, 2400f);
        private readonly List<Object> objects = new List<Object>();
        private GameObject owner;
        private SkillInventory inventory;
        private HealVeilTestSource source;
        private MageHealVeilSkill veil;
        private SkillDefinition definition;

        [SetUp] public void SetUp()
        {
            owner = new GameObject("HealVeilOwner"); objects.Add(owner);
            owner.transform.position = Origin;
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<HealVeilTestSource>();
            veil = owner.AddComponent<MageHealVeilSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath);
            Assert.That(definition != null && definition.IsValid, Is.True);
            veil.Configure(inventory, source, definition);
        }

        [TearDown] public void TearDown()
        {
            for (var i = objects.Count - 1; i >= 0; i--) if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [TestCase(1, 15f, 4f, 2f)]
        [TestCase(5, 13.667f, 4.889f, 2.889f)]
        [TestCase(10, 12f, 6f, 4f)]
        public void AssetUsesConservativeTenLevelProfile(int level, float interval, float duration, float heal)
        {
            Assert.That(definition.Id, Is.EqualTo("mage.heal_veil"));
            Assert.That(definition.Icon, Is.Not.Null);
            Assert.That(Read(definition, level, "interval"), Is.EqualTo(interval).Within(.0001));
            Assert.That(Read(definition, level, "duration"), Is.EqualTo(duration).Within(.0001));
            Assert.That(Read(definition, level, "heal"), Is.EqualTo(heal).Within(.0001));
            Assert.That(Read(definition, level, "tick_interval"), Is.EqualTo(1f));
            Assert.That(Read(definition, level, "radius"), Is.EqualTo(1.5f));
            Assert.That(definition.TryGetLevelData(level, out var data) && data.Description.Contains("따라다님"), Is.True);
        }

        [Test] public void LevelsGrowMonotonicallyAndHaveNoDamage()
        {
            for (var level = 2; level <= SkillDefinition.MaxLevel; level++)
            {
                Assert.That(Read(definition, level, "interval"), Is.LessThan(Read(definition, level - 1, "interval")));
                Assert.That(Read(definition, level, "duration"), Is.GreaterThan(Read(definition, level - 1, "duration")));
                Assert.That(Read(definition, level, "heal"), Is.GreaterThan(Read(definition, level - 1, "heal")));
                Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
                foreach (var effect in data.Effects) Assert.That(effect.EffectId, Is.Not.EqualTo("damage"));
            }
        }

        [Test] public void FirstCastWaitsFullIntervalThenHealsEveryTickUntilExpiry()
        {
            Own(1);
            veil.Step(14.9f);
            Assert.That(veil.HasActiveVeil, Is.False);
            veil.Step(.1f);
            Assert.That(veil.HasActiveVeil, Is.True);
            for (var i = 0; i < 3; i++) veil.Step(1f);
            Assert.That(source.Heals, Is.EqualTo(new[] { 2f, 2f, 2f }));
            Assert.That(veil.HasActiveVeil, Is.True);
            veil.Step(1f);
            Assert.That(source.Heals.Count, Is.EqualTo(4), "Lv1 = 4 ticks x 2 = 8 HP per cast");
            Assert.That(veil.HasActiveVeil, Is.False);
        }

        [Test] public void LevelTenHealsSixTicksOfFour()
        {
            Own(10);
            veil.Step(12f);
            for (var i = 0; i < 6; i++) veil.Step(1f);
            Assert.That(source.Heals, Is.EqualTo(new[] { 4f, 4f, 4f, 4f, 4f, 4f }));
            Assert.That(veil.HasActiveVeil, Is.False);
        }

        [Test] public void SixtyFpsFramesStillDeliverTheLastTickAtExpiry()
        {
            Own(1);
            veil.Step(15f);
            for (var i = 0; i < 240; i++) veil.Step(1f / 60f);
            Assert.That(source.Heals.Count, Is.EqualTo(4));
            Assert.That(veil.HasActiveVeil, Is.False);
        }

        [Test] public void LongCatchUpFrameHealsOnlyTheRemainingTicks()
        {
            Own(1);
            veil.Step(15f);
            veil.Step(10f);
            Assert.That(source.Heals.Count, Is.EqualTo(4));
            Assert.That(veil.HasActiveVeil, Is.False);
        }

        [Test] public void VeilFollowsOwnerAndVisualMoves()
        {
            Own(1);
            veil.Step(15f);
            Assert.That(veil.VeilPosition, Is.EqualTo(Origin));
            owner.transform.position = Origin + new Vector2(3f, -2f);
            veil.Step(.5f);
            Assert.That(veil.VeilPosition, Is.EqualTo(Origin + new Vector2(3f, -2f)));
        }

        [Test] public void RejectedHealKeepsVeilAndTickSchedule()
        {
            Own(1);
            source.AcceptHeal = false; // 영혼·만피: A Heal이 거부해도 장막은 유지된다.
            veil.Step(15f);
            for (var i = 0; i < 3; i++) veil.Step(1f);
            Assert.That(source.Requests, Is.EqualTo(3));
            Assert.That(veil.HasActiveVeil, Is.True);
            source.AcceptHeal = true;
            veil.Step(1f);
            Assert.That(source.Heals, Is.EqualTo(new[] { 2f }));
            Assert.That(veil.HasActiveVeil, Is.False);
        }

        [Test] public void RecastRefreshesTheSingleVeilWithoutStacking()
        {
            var shortCycle = Custom(interval: 2f, duration: 5f, heal: 1f);
            veil.Configure(inventory, source, shortCycle);
            Assert.That(inventory.TryStore(shortCycle, 1, out _), Is.True);
            veil.Step(2f);
            veil.Step(1f); veil.Step(1f);
            Assert.That(veil.VeilRemaining, Is.EqualTo(5f).Within(.0001), "recast at t=4 refreshes duration");
            Assert.That(source.Heals.Count, Is.EqualTo(2), "refresh must not add a second veil's tick");
            veil.Step(1f);
            Assert.That(source.Heals.Count, Is.EqualTo(3));
        }

        [Test] public void LevelUpChangesValuesOnlyAtNextCast()
        {
            Own(1);
            veil.Step(15f);
            Assert.That(Upgrade(9), Is.True);
            veil.Step(1f);
            Assert.That(source.Heals[0], Is.EqualTo(2f), "existing veil keeps its cast snapshot");
        }

        [Test] public void PauseFreezesVeilAndTicks()
        {
            Own(1);
            veil.Step(15f);
            source.Running = false;
            veil.Step(100f);
            Assert.That(source.Requests, Is.Zero);
            Assert.That(veil.VeilRemaining, Is.EqualTo(4f).Within(.0001));
            source.Running = true;
            veil.Step(1f);
            Assert.That(source.Requests, Is.EqualTo(1));
        }

        [Test] public void NewRunLossAndDisableClearVeilAndVisual()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * .5f, 4f);
            objects.Add(sprite);
            var so = new SerializedObject(veil);
            so.FindProperty("veilSprite").objectReferenceValue = sprite;
            so.ApplyModifiedPropertiesWithoutUndo();

            Own(1); veil.Step(15f);
            var visual = veil.VeilVisual;
            Assert.That(visual, Is.Not.Null);
            Assert.That(visual.transform.localScale.x * sprite.bounds.size.x, Is.EqualTo(3f).Within(.001), "diameter = 2 x radius 1.5");
            source.RequestReset();
            Assert.That(veil.HasActiveVeil, Is.False);
            Assert.That(visual == null, Is.True);

            veil.Step(15f);
            Assert.That(veil.HasActiveVeil, Is.True);
            inventory.ResetInventory();
            Assert.That(veil.HasActiveVeil, Is.False);
            // OnDisable 정리는 EditMode에서 호출되지 않으므로 PlayerHealVeilIntegrationTests(PlayMode)에서 검사한다.
        }

        [Test] public void ResetInsideHealCallbackStopsSafely()
        {
            Own(1);
            veil.Step(15f);
            source.OnHeal = source.RequestReset;
            Assert.DoesNotThrow(() => veil.Step(3f));
            Assert.That(source.Requests, Is.EqualTo(1));
            Assert.That(veil.HasActiveVeil, Is.False);
        }

        [Test] public void EnemyCasterNeverCreatesVeil()
        {
            source.External = true; source.Enemy = true; source.Level = 1;
            veil.Configure(null, source, definition);
            veil.Step(15f); veil.Step(1f);
            Assert.That(veil.HasActiveVeil, Is.False);
            Assert.That(source.Requests, Is.Zero);
        }

        private bool Upgrade(int times)
        {
            for (var i = 0; i < times; i++) if (inventory.Acquire(definition, out _) != SkillAcquisitionResult.LeveledUp) return false;
            return true;
        }

        private void Own(int level) => Assert.That(inventory.TryStore(definition, level, out _), Is.True);

        private SkillDefinition Custom(float interval, float duration, float heal)
        {
            var copy = Object.Instantiate(definition); objects.Add(copy);
            var so = new SerializedObject(copy);
            so.FindProperty("id").stringValue = "test.heal_veil_short";
            var levels = so.FindProperty("levels");
            for (var i = 0; i < levels.arraySize; i++)
            {
                var effects = levels.GetArrayElementAtIndex(i).FindPropertyRelative("effects");
                for (var e = 0; e < effects.arraySize; e++)
                {
                    var effect = effects.GetArrayElementAtIndex(e);
                    var value = effect.FindPropertyRelative("value");
                    switch (effect.FindPropertyRelative("effectId").stringValue)
                    {
                        case "interval": value.floatValue = interval; break;
                        case "duration": value.floatValue = duration; break;
                        case "heal": value.floatValue = heal; break;
                    }
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(copy.IsValid, Is.True);
            return copy;
        }

        private static float Read(SkillDefinition skill, int level, string key)
        {
            Assert.That(skill.TryGetLevelData(level, out var data), Is.True);
            foreach (var effect in data.Effects) if (effect.EffectId == key) return effect.Value;
            Assert.Fail(key); return 0f;
        }
    }

    public sealed class HealVeilTestSource : AutoSkillSource
    {
        public bool Running = true, External, Enemy, AcceptHeal = true;
        public int Level = 1, Requests;
        public Action OnHeal;
        public readonly List<float> Heals = new List<float>();
        public override bool CanSimulate => Running;
        public override bool UsesExternalSkillLevel => External;
        public override bool IsEnemyCaster => Enemy;
        public override bool TryGetSkillLevel(out int level) { level = Level; return level >= 1 && level <= 3; }
        public override bool TryHealOwner(float amount)
        {
            Requests++;
            if (AcceptHeal) Heals.Add(amount);
            OnHeal?.Invoke();
            return AcceptHeal;
        }
    }
}
