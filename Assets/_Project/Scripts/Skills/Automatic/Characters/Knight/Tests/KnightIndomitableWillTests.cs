using System;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    // #292 불굴의 의지: Lv1~10 데이터와 피해 필터 동작(난수 주입).
    public sealed class KnightIndomitableWillTests
    {
        private const string Root = "Assets/_Project/Scripts/Skills/Automatic/Characters/";

        private sealed class FakeHost : IPlayerDamageFilterHost
        {
            public readonly System.Collections.Generic.List<IPlayerDamageFilter> Filters = new System.Collections.Generic.List<IPlayerDamageFilter>();
            public void RegisterDamageFilter(IPlayerDamageFilter filter) { if (!Filters.Contains(filter)) Filters.Add(filter); }
            public void UnregisterDamageFilter(IPlayerDamageFilter filter) => Filters.Remove(filter);
        }

        private sealed class FakeSource : AutoSkillSource
        {
            public bool Simulate = true, Enemy;
            public FakeHost Host = new FakeHost();
            public override bool CanSimulate => Simulate;
            public override bool IsEnemyCaster => Enemy;
            public override IPlayerDamageFilterHost DamageFilterHost => Host;
        }

        private GameObject owner, attacker;
        private FakeSource source;
        private SkillInventory inventory;
        private KnightIndomitableWillSkill skill;
        private SkillDefinition definition;

        [SetUp] public void Setup()
        {
            owner = new GameObject("IndomitableOwner");
            attacker = new GameObject("IndomitableAttacker");
            source = owner.AddComponent<FakeSource>();
            inventory = owner.AddComponent<SkillInventory>();
            skill = owner.AddComponent<KnightIndomitableWillSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(Root + "Knight/Skill_Knight_IndomitableWill.asset");
            Assert.That(definition, Is.Not.Null);
            skill.Configure(inventory, source, definition);
        }

        [TearDown] public void Teardown()
        {
            UnityEngine.Object.DestroyImmediate(owner);
            UnityEngine.Object.DestroyImmediate(attacker);
        }

        private float Run(float amount, float roll)
        {
            skill.SetRandomSource(() => roll);
            return skill.Filter(new PlayerDamageContext(amount, amount, attacker));
        }

        [Test] public void DefinitionHasTenLevelsFivePercentToTwentyPercent()
        {
            Assert.That(definition.IsValid, Is.True);
            Assert.That(definition.Id, Is.EqualTo("knight.indomitable_will"));
            for (var level = 1; level <= 10; level++)
            {
                Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
                Assert.That(data.Effects.Count, Is.EqualTo(1));
                Assert.That(data.Effects[0].EffectId, Is.EqualTo("block_chance"));
                Assert.That(data.Effects[0].Value, Is.EqualTo(0.05f + 0.15f * (level - 1) / 9f).Within(0.0006f), "Lv" + level);
                Assert.That(string.IsNullOrWhiteSpace(data.Description), Is.False);
            }
        }

        [Test] public void CatalogAndPlayerPrefabReferenceTheDefinition()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(Root + "Knight/BodySkillCandidates_Knight.asset");
            Assert.That(catalog.GetCandidates("knight", out var candidates), Is.EqualTo(SkillCandidateLookupResult.Success));
            Assert.That(candidates, Does.Contain(definition));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "PlayerAutomaticSkills.prefab");
            var component = prefab.transform.Find("PlayerOnlySkills").GetComponent<KnightIndomitableWillSkill>();
            Assert.That(component, Is.Not.Null);
            Assert.That(component.ConfiguredDefinition, Is.SameAs(definition));
        }

        [Test] public void Lv1BlocksOnlyBelowFivePercentRoll()
        {
            Assert.That(inventory.TryStore(definition, 1, out _), Is.True);
            Assert.That(Run(10f, 0.049f), Is.EqualTo(0f));
            Assert.That(Run(10f, 0.051f), Is.EqualTo(10f));
            Assert.That(skill.BlockedCount, Is.EqualTo(1));
        }

        [Test] public void Lv10BlocksBelowTwentyPercentAndKeepsOriginalAmountForNotification()
        {
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            float notified = 0f;
            GameObject notifiedSource = null;
            skill.Blocked += (amount, who) => { notified = amount; notifiedSource = who; };
            Assert.That(Run(7f, 0.199f), Is.EqualTo(0f));
            Assert.That(notified, Is.EqualTo(7f));
            Assert.That(notifiedSource, Is.SameAs(attacker));
            Assert.That(Run(7f, 0.201f), Is.EqualTo(7f));
        }

        // #284: 막은 순간에만 발동·명중 효과음을 알린다. 막지 못한 피해는 소리가 없다.
        [Test] public void ReportsTheCuesOnlyWhenADamageIsBlocked()
        {
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            var cues = new System.Collections.Generic.List<string>();
            void Handler(string id, Vector3 position, bool impact) => cues.Add(id + (impact ? ".impact" : ""));
            AutoSkillBehaviour.SoundRequested += Handler;
            try
            {
                Assert.That(Run(7f, 0.9f), Is.EqualTo(7f));
                Assert.That(cues, Is.Empty);
                Assert.That(Run(7f, 0.1f), Is.EqualTo(0f));
                Assert.That(cues, Is.EqualTo(new[] { "knight.indomitable_will", "knight.indomitable_will.impact" }));
            }
            finally { AutoSkillBehaviour.SoundRequested -= Handler; }
        }

        [Test] public void EveryHitRollsIndependentlyWithoutCooldown()
        {
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            for (var i = 0; i < 5; i++) Assert.That(Run(3f, 0.0f), Is.EqualTo(0f));
            Assert.That(skill.BlockedCount, Is.EqualTo(5));
        }

        [Test] public void BlocksAnyAmountNotOnlyLethal()
        {
            Assert.That(inventory.TryStore(definition, 5, out _), Is.True);
            Assert.That(Run(0.5f, 0f), Is.EqualTo(0f));
            Assert.That(Run(100000f, 0f), Is.EqualTo(0f));
        }

        [Test] public void NotOwnedLostPausedOrEnemyCasterDoesNothing()
        {
            Assert.That(Run(10f, 0f), Is.EqualTo(10f), "not owned");
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            source.Simulate = false;
            Assert.That(Run(10f, 0f), Is.EqualTo(10f), "paused / not simulating");
            source.Simulate = true;
            source.Enemy = true;
            Assert.That(Run(10f, 0f), Is.EqualTo(10f), "enemy caster");
            source.Enemy = false;
            Assert.That(Run(10f, 0f), Is.EqualTo(0f));
            inventory.ResetInventory();
            Assert.That(Run(10f, 0f), Is.EqualTo(10f), "after reset");
        }

        [Test] public void OrderPrecedesReductionAndRegistersWithHost()
        {
            Assert.That(skill.Order, Is.LessThan(0));
            // EditMode에는 OnEnable/OnDisable이 없으므로 명시 등록만 확인한다. 해제는 PlayMode 통합 테스트가 본다.
            skill.SyncHost();
            Assert.That(source.Host.Filters.Contains(skill), Is.True);
        }
    }
}
