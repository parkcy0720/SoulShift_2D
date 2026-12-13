using System;
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    // #298 가시 갑주: Lv1~10 데이터, 15초 주기·5초 지속, 피해 감소, 원래 피해 기준 반사.
    public sealed class GolemThornArmorTests
    {
        private const string Root = "Assets/_Project/Scripts/Skills/Automatic/Characters/";

        private sealed class FakeHost : IPlayerDamageFilterHost
        {
            public readonly List<IPlayerDamageFilter> Filters = new List<IPlayerDamageFilter>();
            public void RegisterDamageFilter(IPlayerDamageFilter filter) { if (!Filters.Contains(filter)) Filters.Add(filter); }
            public void UnregisterDamageFilter(IPlayerDamageFilter filter) => Filters.Remove(filter);
        }

        private sealed class FakeNotifier : IPlayerDamageNotifier
        {
            public event Action<PlayerDamageResult> Damaged;
            public int SubscriberCount => Damaged == null ? 0 : Damaged.GetInvocationList().Length;
            public void Raise(PlayerDamageResult result) => Damaged?.Invoke(result);
        }

        private sealed class FakeSource : AutoSkillSource
        {
            public bool Simulate = true, Enemy;
            public object BodyToken = "body-a";
            public readonly FakeHost Host = new FakeHost();
            public readonly FakeNotifier Notifier = new FakeNotifier();
            public override bool CanSimulate => Simulate;
            public override bool IsEnemyCaster => Enemy;
            public override IPlayerDamageFilterHost DamageFilterHost => Host;
            public override IPlayerDamageNotifier DamageNotifier => Notifier;
            public override object OwnerBodyToken => BodyToken;
        }

        private sealed class FakeTarget : MonoBehaviour, IDamageable
        {
            public bool Alive = true;
            public readonly List<DamageInfo> Hits = new List<DamageInfo>();
            public bool IsAlive => Alive;
            public float CurrentHealth => 100f;
            public float MaxHealth => 100f;
            public bool TryTakeDamage(DamageInfo damage) { Hits.Add(damage); return true; }
        }

        private GameObject owner, attackerObject;
        private FakeSource source;
        private FakeTarget attacker;
        private SkillInventory inventory;
        private GolemThornArmorSkill skill;
        private SkillDefinition definition;

        [SetUp] public void Setup()
        {
            owner = new GameObject("ThornOwner");
            attackerObject = new GameObject("ThornAttacker");
            attacker = attackerObject.AddComponent<FakeTarget>();
            source = owner.AddComponent<FakeSource>();
            inventory = owner.AddComponent<SkillInventory>();
            skill = owner.AddComponent<GolemThornArmorSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(Root + "Golem/Skill_Golem_ThornArmor.asset");
            Assert.That(definition, Is.Not.Null);
            skill.Configure(inventory, source, definition);
            skill.SyncHost();
            skill.SyncNotifier();
        }

        [TearDown] public void Teardown()
        {
            Object.DestroyImmediate(owner);
            Object.DestroyImmediate(attackerObject);
        }

        private void Own(int level) => Assert.That(inventory.TryStore(definition, level, out _), Is.True);

        // 첫 발동은 주기 전체를 기다린다. 15초를 한 번에 흘려 효과를 켠다.
        private void Activate() => skill.Step(15f);

        private float Filter(float amount) => skill.Filter(new PlayerDamageContext(amount, amount, attackerObject));

        private void Hit(float original, float applied, GameObject from) =>
            source.Notifier.Raise(new PlayerDamageResult(original, applied, from));

        [Test] public void DefinitionHasTenLevelsWithFixedCycleAndLinearGrowth()
        {
            Assert.That(definition.IsValid, Is.True);
            Assert.That(definition.Id, Is.EqualTo("golem.thorn_armor"));
            Assert.That(definition.Icon, Is.Not.Null);
            for (var level = 1; level <= 10; level++)
            {
                Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
                Assert.That(string.IsNullOrWhiteSpace(data.Description), Is.False);
                var values = new Dictionary<string, float>();
                foreach (var effect in data.Effects) values[effect.EffectId] = effect.Value;
                Assert.That(values["interval"], Is.EqualTo(15f), "Lv" + level);
                Assert.That(values["duration"], Is.EqualTo(5f), "Lv" + level);
                Assert.That(values["damage_reduction"], Is.EqualTo(0.2f + 0.2f * (level - 1) / 9f).Within(0.0006f), "Lv" + level);
                Assert.That(values["reflect_rate"], Is.EqualTo(0.3f + 0.7f * (level - 1) / 9f).Within(0.0006f), "Lv" + level);
            }
        }

        [Test] public void CatalogsAndPlayerPrefabReferenceTheDefinition()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(Root + "Golem/BodySkillCandidates_Golem.asset");
            Assert.That(catalog.GetCandidates("golem", out var candidates), Is.EqualTo(SkillCandidateLookupResult.Success));
            Assert.That(candidates, Does.Contain(definition));
            var all = AssetDatabase.LoadAssetAtPath<BodySkillCandidateCatalog>(Root + "BodySkillCandidates_All.asset");
            Assert.That(all.GetCandidates("golem", out var allCandidates), Is.EqualTo(SkillCandidateLookupResult.Success));
            Assert.That(allCandidates, Does.Contain(definition));
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "PlayerAutomaticSkills.prefab");
            var component = prefab.transform.Find("PlayerOnlySkills").GetComponent<GolemThornArmorSkill>();
            Assert.That(component, Is.Not.Null);
            Assert.That(component.ConfiguredDefinition, Is.SameAs(definition));
            // 적용 대상은 플레이어뿐이다: 적 공용 프리팹에는 넣지 않는다.
            var golemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Golem/GolemAutomaticSkills.prefab");
            Assert.That(golemPrefab.GetComponent<GolemThornArmorSkill>(), Is.Null);
        }

        [Test] public void DoesNothingBeforeTheFirstCycleCompletes()
        {
            Own(10);
            skill.Step(14.9f);
            Assert.That(skill.IsArmorActive, Is.False);
            Assert.That(Filter(10f), Is.EqualTo(10f));
            Hit(10f, 10f, attackerObject);
            Assert.That(attacker.Hits, Is.Empty);
        }

        [Test] public void ActiveArmorReducesDamageByLevelAndRegistersWithHost()
        {
            Own(1);
            Activate();
            Assert.That(skill.IsArmorActive, Is.True);
            Assert.That(skill.ArmorRemaining, Is.EqualTo(5f).Within(0.0001f));
            Assert.That(Filter(10f), Is.EqualTo(8f).Within(0.0001f), "Lv1 20%");
            Assert.That(source.Host.Filters, Does.Contain(skill));
            Assert.That(skill.Order, Is.EqualTo(0));
        }

        [Test] public void Lv10ReducesFortyPercent()
        {
            Own(10);
            Activate();
            Assert.That(Filter(10f), Is.EqualTo(6f).Within(0.001f));
        }

        [Test] public void ReflectsRateOfOriginalDamageNotTheReducedOne()
        {
            Own(1);
            Activate();
            Hit(10f, 8f, attackerObject);
            Assert.That(attacker.Hits, Has.Count.EqualTo(1));
            Assert.That(attacker.Hits[0].Amount, Is.EqualTo(3f).Within(0.001f), "Lv1 30% of original 10");
            Assert.That(attacker.Hits[0].IsReflected, Is.True);
            Assert.That(attacker.Hits[0].Source, Is.SameAs(owner));
            Assert.That(skill.ReflectCount, Is.EqualTo(1));
            Assert.That(skill.LastReflectedAmount, Is.EqualTo(3f).Within(0.001f));
        }

        // #284: 갑주가 켜질 때 발동음, 실제로 반사했을 때만 명중·효과음을 알린다.
        [Test] public void ReportsActivationCueAndReflectCueOnlyWhenReflecting()
        {
            var cues = new List<string>();
            void Handler(string id, Vector3 position, bool impact) => cues.Add(id + (impact ? ".impact" : ""));
            AutoSkillBehaviour.SoundRequested += Handler;
            try
            {
                Own(1);
                Hit(10f, 10f, attackerObject);
                Assert.That(cues, Is.Empty, "갑주가 꺼져 있으면 소리가 없다");
                Activate();
                Assert.That(cues, Is.EqualTo(new[] { "golem.thorn_armor" }));
                Hit(10f, 0f, attackerObject);
                Hit(10f, 10f, null);
                Assert.That(cues.Count, Is.EqualTo(1), "막힌 피해·공격자 없는 피해는 반사하지 않아 소리가 없다");
                Hit(10f, 8f, attackerObject);
                Assert.That(cues, Is.EqualTo(new[] { "golem.thorn_armor", "golem.thorn_armor.impact" }));
            }
            finally { AutoSkillBehaviour.SoundRequested -= Handler; }
        }

        [Test] public void Lv10ReflectsAllOfTheOriginalDamage()
        {
            Own(10);
            Activate();
            Hit(10f, 6f, attackerObject);
            Assert.That(attacker.Hits[0].Amount, Is.EqualTo(10f).Within(0.001f));
        }

        [Test] public void ReflectsOnlyWhenActualHpDamageWasTaken()
        {
            Own(10);
            Activate();
            Hit(10f, 0f, attackerObject);
            Assert.That(attacker.Hits, Is.Empty, "fully blocked (불굴) → no Damaged applied");
        }

        [Test] public void EnvironmentOrDestroyedAttackerIsNotReflected()
        {
            Own(10);
            Activate();
            Hit(10f, 10f, null);
            var gone = new GameObject("Gone");
            Object.DestroyImmediate(gone);
            Hit(10f, 10f, gone);
            Assert.That(skill.ReflectCount, Is.EqualTo(0));
        }

        [Test] public void DeadOrNonDamageableAttackerIsSkipped()
        {
            Own(10);
            Activate();
            attacker.Alive = false;
            Hit(10f, 10f, attackerObject);
            Assert.That(attacker.Hits, Is.Empty);
            var plain = new GameObject("Plain");
            try { Hit(10f, 10f, plain); Assert.That(skill.ReflectCount, Is.EqualTo(0)); }
            finally { Object.DestroyImmediate(plain); }
        }

        [Test] public void ParentAttackerIsFoundFromChildSource()
        {
            Own(10);
            Activate();
            var child = new GameObject("Hitbox");
            child.transform.SetParent(attackerObject.transform);
            Hit(10f, 10f, child);
            Assert.That(attacker.Hits, Has.Count.EqualTo(1));
        }

        [Test] public void ArmorEndsAfterDurationAndNextCycleStartsFifteenSecondsAfterTheLastStart()
        {
            Own(1);
            Activate();
            skill.Step(4.9f);
            Assert.That(skill.IsArmorActive, Is.True);
            skill.Step(0.2f);
            Assert.That(skill.IsArmorActive, Is.False);
            Assert.That(Filter(10f), Is.EqualTo(10f));
            Hit(10f, 10f, attackerObject);
            Assert.That(attacker.Hits, Is.Empty, "no reflection after expiry");
            skill.Step(9.8f);
            Assert.That(skill.IsArmorActive, Is.False, "15s − 5.1s elapsed so far");
            skill.Step(0.2f);
            Assert.That(skill.IsArmorActive, Is.True, "start-to-start 15s, not duration + 15s");
        }

        [Test] public void PausedSourceFreezesDurationAndStopsFiltering()
        {
            Own(1);
            Activate();
            source.Simulate = false;
            skill.Step(30f);
            Assert.That(skill.ArmorRemaining, Is.EqualTo(5f).Within(0.0001f), "time does not run while paused");
            Assert.That(Filter(10f), Is.EqualTo(10f));
            Hit(10f, 10f, attackerObject);
            Assert.That(attacker.Hits, Is.Empty);
            source.Simulate = true;
            Assert.That(Filter(10f), Is.EqualTo(8f).Within(0.0001f));
        }

        [Test] public void EnemyCasterNeverActivates()
        {
            Own(10);
            source.Enemy = true;
            skill.Step(15f);
            skill.Step(15f);
            Assert.That(skill.IsArmorActive, Is.False);
            Assert.That(Filter(10f), Is.EqualTo(10f));
        }

        [Test] public void LosingTheSkillEndsTheArmorImmediately()
        {
            Own(10);
            Activate();
            Assert.That(skill.IsArmorActive, Is.True);
            var visual = skill.ArmorVisual;
            inventory.ResetInventory();
            skill.Step(0.1f);
            Assert.That(skill.IsArmorActive, Is.False);
            Assert.That(Filter(10f), Is.EqualTo(10f));
            Hit(10f, 10f, attackerObject);
            Assert.That(attacker.Hits, Is.Empty);
            Assert.That(visual == null, Is.True);
        }

        [Test] public void DirectPossessionEndsTheArmorButSoulPossessionDoesNot()
        {
            Own(10);
            Activate();
            // 육체 → 영혼 → 새 육체(영혼에서 빙의)는 종료 사유가 아니다.
            source.BodyToken = null;
            skill.Step(0.1f);
            source.BodyToken = "body-b";
            skill.Step(0.1f);
            Assert.That(skill.IsArmorActive, Is.True);
            // 육체 → 다른 육체(직접 빙의)는 즉시 끝낸다.
            source.BodyToken = "body-c";
            skill.Step(0.1f);
            Assert.That(skill.IsArmorActive, Is.False);
        }

        [Test] public void ActiveArmorKeepsItsSnapshotWhenLevelingUp()
        {
            Own(1);
            Activate();
            inventory.Acquire(definition, out _); // 같은 슬롯에서 Lv2로 성장
            Assert.That(inventory.Slots[0].Level, Is.EqualTo(2));
            Assert.That(skill.ArmorReduction, Is.EqualTo(0.2f).Within(0.0001f));
            Assert.That(Filter(10f), Is.EqualTo(8f).Within(0.0001f));
            Hit(10f, 8f, attackerObject);
            Assert.That(attacker.Hits[0].Amount, Is.EqualTo(3f).Within(0.001f));
        }

        // 해제(OnDisable/OnDestroy)는 EditMode에서 호출되지 않으므로 PlayMode 통합 테스트가 확인한다.
        [Test] public void SubscribesToNotifierOnlyOnce()
        {
            Assert.That(source.Notifier.SubscriberCount, Is.EqualTo(1));
            skill.SyncNotifier();
            Assert.That(source.Notifier.SubscriberCount, Is.EqualTo(1), "repeated sync does not duplicate");
        }
    }
}
