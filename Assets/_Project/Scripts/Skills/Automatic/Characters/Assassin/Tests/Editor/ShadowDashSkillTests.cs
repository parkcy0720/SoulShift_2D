using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    // #297 그림자 질주: 15초 주기/3초 지속, 이동 속도 +30%→+60%, 적 통과(무적 아님). 2026-11-10 결정.
    public sealed class ShadowDashSkillTests
    {
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Assassin/Skill_Assassin_ShadowDash.asset";
        private readonly List<Object> objects = new List<Object>();
        private SkillInventory inventory;
        private DashTestSource source;
        private AssassinShadowDashSkill dash;
        private SkillDefinition definition;

        [SetUp] public void SetUp()
        {
            var owner = new GameObject("DashOwner"); objects.Add(owner);
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<DashTestSource>();
            dash = owner.AddComponent<AssassinShadowDashSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath);
            Assert.That(definition != null && definition.IsValid, Is.True);
            dash.Configure(inventory, source, definition);
        }

        [TearDown] public void TearDown()
        {
            for (var i = objects.Count - 1; i >= 0; i--) if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [TestCase(1, 1.3f)] [TestCase(5, 1.433f)] [TestCase(10, 1.6f)]
        public void AssetUsesDecidedProfile(int level, float multiplier)
        {
            Assert.That(definition.Id, Is.EqualTo("assassin.shadow_dash"));
            Assert.That(definition.Icon, Is.Not.Null);
            Assert.That(Read(level, "interval"), Is.EqualTo(15f));
            Assert.That(Read(level, "duration"), Is.EqualTo(3f));
            Assert.That(Read(level, "speed_multiplier"), Is.EqualTo(multiplier).Within(.001f));
        }

        [Test] public void MultiplierGrowsEveryLevelWithoutDamageKey()
        {
            for (var level = 2; level <= SkillDefinition.MaxLevel; level++)
                Assert.That(Read(level, "speed_multiplier"), Is.GreaterThan(Read(level - 1, "speed_multiplier")));
            Assert.That(definition.TryGetLevelData(1, out var data), Is.True);
            foreach (var effect in data.Effects) Assert.That(effect.EffectId, Is.Not.EqualTo("damage"));
        }

        [Test] public void FirstCastWaitsFullIntervalThenDashesForThreeSeconds()
        {
            Own(1);
            dash.Step(14.9f);
            Assert.That(dash.IsDashing, Is.False);
            dash.Step(.1f);
            Assert.That(dash.IsDashing, Is.True);
            Assert.That(source.Active, Is.True);
            Assert.That(source.Multiplier, Is.EqualTo(1.3f).Within(.001f));
            dash.Step(2.9f);
            Assert.That(dash.IsDashing, Is.True);
            dash.Step(.1f);
            Assert.That(dash.IsDashing, Is.False);
            Assert.That(source.Active, Is.False, "속도·통과가 종료 즉시 해제된다");
            Assert.That(source.Begins, Is.EqualTo(1));
            Assert.That(source.Ends, Is.EqualTo(1));
        }

        [Test] public void LevelUpAppliesAtNextCastOnly()
        {
            Own(1);
            dash.Step(15f);
            for (var i = 0; i < 9; i++) Assert.That(inventory.Acquire(definition, out _), Is.EqualTo(SkillAcquisitionResult.LeveledUp));
            Assert.That(source.Multiplier, Is.EqualTo(1.3f).Within(.001f));
        }

        [Test] public void PauseFreezesDuration()
        {
            Own(1); dash.Step(15f);
            source.Running = false;
            dash.Step(100f);
            Assert.That(dash.DashRemaining, Is.EqualTo(3f).Within(.0001f));
            Assert.That(dash.IsDashing, Is.True);
            source.Running = true;
            dash.Step(3f);
            Assert.That(dash.IsDashing, Is.False);
        }

        [Test] public void FormChangeLossNewRunAndInventoryResetEndDashImmediately()
        {
            Own(1); dash.Step(15f);
            source.ChangeForm();
            Assert.That(dash.IsDashing, Is.False);
            Assert.That(source.Active, Is.False);

            dash.Step(15f);
            Assert.That(source.Active, Is.True);
            source.RequestReset();
            Assert.That(source.Active, Is.False);

            dash.Step(15f);
            Assert.That(source.Active, Is.True);
            inventory.ResetInventory();
            Assert.That(dash.IsDashing, Is.False);
            Assert.That(source.Active, Is.False);
        }

        [Test] public void FormChangeSubscriptionIsReleasedAfterEnd()
        {
            Own(1); dash.Step(15f); dash.Step(3f);
            source.ChangeForm();
            Assert.That(source.Ends, Is.EqualTo(1), "이미 끝난 질주에는 다시 해제를 요청하지 않는다");
        }

        // #284: 질주가 실제로 시작된 때만 발동음을 알린다. 거부된 요청은 소리가 없다.
        [Test] public void ReportsTheCueOnlyWhenTheDashActuallyStarts()
        {
            var cues = new List<string>();
            void Handler(string id, Vector3 position, bool impact) => cues.Add(id + (impact ? ".impact" : ""));
            AutoSkillBehaviour.SoundRequested += Handler;
            try
            {
                Own(1); source.Accept = false;
                dash.Step(15f);
                Assert.That(cues, Is.Empty, "거부된 요청은 소리가 없다");
                source.Accept = true;
                dash.Step(15f);
                Assert.That(cues, Is.EqualTo(new[] { "assassin.shadow_dash" }));
            }
            finally { AutoSkillBehaviour.SoundRequested -= Handler; }
        }

        [Test] public void RejectedRequestDoesNotStartDash()
        {
            Own(1); source.Accept = false;
            dash.Step(15f);
            Assert.That(dash.IsDashing, Is.False);
            Assert.That(source.Active, Is.False);
        }

        [Test] public void EnemyCasterNeverDashes()
        {
            source.External = true; source.Enemy = true; source.Level = 1;
            dash.Configure(null, source, definition);
            dash.Step(15f); dash.Step(1f);
            Assert.That(dash.IsDashing, Is.False);
            Assert.That(source.Begins, Is.Zero);
        }

        private void Own(int level) => Assert.That(inventory.TryStore(definition, level, out _), Is.True);

        private float Read(int level, string key)
        {
            Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
            foreach (var effect in data.Effects) if (effect.EffectId == key) return effect.Value;
            Assert.Fail(key); return 0f;
        }
    }

    public sealed class DashTestSource : AutoSkillSource
    {
        public bool Running = true, External, Enemy, Accept = true, Active;
        public int Level = 1, Begins, Ends;
        public float Multiplier = 1f;
        public override bool CanSimulate => Running;
        public override bool UsesExternalSkillLevel => External;
        public override bool IsEnemyCaster => Enemy;
        public override bool TryGetSkillLevel(out int level) { level = Level; return true; }
        public override bool TryBeginPhaseDash(object owner, float speedMultiplier)
        {
            if (!Accept) return false;
            Begins++; Active = true; Multiplier = speedMultiplier; return true;
        }
        public override void EndPhaseDash(object owner) { Ends++; Active = false; Multiplier = 1f; }
        public void ChangeForm() => RaiseOwnerFormChanged();
    }
}
