using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Automatic.Tests
{
    // #293 전장의 포효: 기본 공격·공격 스킬 배율 1개 갱신·중첩 없음·영혼 중 유지·01 §16 Lv1~10 (20→15초/5초, +10%→+30%).
    public sealed class KnightBattleRoarTests
    {
        private const string AssetPath = "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_BattleRoar.asset";
        private readonly List<Object> objects = new List<Object>();
        private GameObject owner;
        private SkillInventory inventory;
        private BattleRoarTestSource source;
        private KnightBattleRoarSkill roar;
        private SkillDefinition definition;

        [SetUp] public void SetUp()
        {
            owner = new GameObject("BattleRoarOwner"); objects.Add(owner);
            inventory = owner.AddComponent<SkillInventory>();
            source = owner.AddComponent<BattleRoarTestSource>();
            roar = owner.AddComponent<KnightBattleRoarSkill>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(AssetPath);
            Assert.That(definition != null && definition.IsValid, Is.True);
            roar.Configure(inventory, source, definition);
        }

        [TearDown] public void TearDown()
        {
            for (var i = objects.Count - 1; i >= 0; i--) if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [TestCase(1, 20f, 5f, .1f)]
        [TestCase(5, 17.778f, 5f, .1889f)]
        [TestCase(10, 15f, 5f, .3f)]
        public void AssetFollowsSection16Profile(int level, float interval, float duration, float bonus)
        {
            Assert.That(definition.Id, Is.EqualTo("knight.battle_roar"));
            Assert.That(definition.Icon, Is.Not.Null);
            Assert.That(Read(definition, level, "interval"), Is.EqualTo(interval).Within(.0006));
            Assert.That(Read(definition, level, "duration"), Is.EqualTo(duration).Within(.0001));
            Assert.That(Read(definition, level, "attack_bonus"), Is.EqualTo(bonus).Within(.0001));
            Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
            Assert.That(data.Description, Does.Contain("기본 공격·공격 스킬 피해 +"));
        }

        [Test] public void LevelsStepEvenlyAndHaveNoDamage()
        {
            for (var level = 2; level <= SkillDefinition.MaxLevel; level++)
            {
                Assert.That(Read(definition, level, "interval"), Is.LessThan(Read(definition, level - 1, "interval")));
                Assert.That(Read(definition, level, "duration"), Is.EqualTo(5f), "지속 5초 고정");
                Assert.That(Read(definition, level, "attack_bonus"), Is.GreaterThan(Read(definition, level - 1, "attack_bonus")));
                Assert.That(definition.TryGetLevelData(level, out var data), Is.True);
                foreach (var effect in data.Effects) Assert.That(effect.EffectId, Is.Not.EqualTo("damage"));
            }
        }

        [Test] public void FirstCastWaitsFullIntervalThenRaisesAttackUntilExpiry()
        {
            Own(1);
            roar.Step(19.9f);
            Assert.That(roar.HasActiveBuff, Is.False);
            Assert.That(source.Multiplier, Is.EqualTo(1f));
            roar.Step(.1f);
            Assert.That(roar.HasActiveBuff, Is.True);
            Assert.That(source.Multiplier, Is.EqualTo(1.1f).Within(.0001));
            roar.Step(4.9f);
            Assert.That(source.Multiplier, Is.EqualTo(1.1f).Within(.0001));
            roar.Step(.1f);
            Assert.That(roar.HasActiveBuff, Is.False);
            Assert.That(source.Multiplier, Is.EqualTo(1f), "expiry restores the base attack");
        }

        [Test] public void SixtyFpsFramesExpireAtTheConfiguredDuration()
        {
            Own(10);
            roar.Step(15f);
            for (var i = 0; i < 299; i++) roar.Step(1f / 60f);
            Assert.That(roar.HasActiveBuff, Is.True);
            Assert.That(source.Multiplier, Is.EqualTo(1.3f).Within(.0001));
            roar.Step(1f / 60f);
            Assert.That(roar.HasActiveBuff, Is.False);
            Assert.That(source.Multiplier, Is.EqualTo(1f));
        }

        [Test] public void RecastRefreshesTheSingleBuffWithoutStacking()
        {
            var shortCycle = Custom(interval: 2f, duration: 5f);
            roar.Configure(inventory, source, shortCycle);
            Assert.That(inventory.TryStore(shortCycle, 1, out _), Is.True);
            for (var i = 0; i < 10; i++) roar.Step(2f);
            Assert.That(roar.BuffRemaining, Is.EqualTo(5f).Within(.0001), "each recast refreshes the duration");
            Assert.That(source.Multiplier, Is.EqualTo(1.1f).Within(.0001), "repeated casts never multiply again");
            Assert.That(source.OwnerCount, Is.EqualTo(1));
        }

        [Test] public void LevelUpChangesTheBonusOnlyAtNextCast()
        {
            Own(1);
            roar.Step(20f);
            Assert.That(Upgrade(9), Is.True);
            roar.Step(1f);
            Assert.That(source.Multiplier, Is.EqualTo(1.1f).Within(.0001), "active buff keeps its cast value");
            roar.Step(4f);
            Assert.That(source.Multiplier, Is.EqualTo(1f));
            roar.Step(10f);
            Assert.That(source.Multiplier, Is.EqualTo(1.3f).Within(.0001), "Lv10 interval 15 after the previous cast");
        }

        [Test] public void PauseFreezesTheBuffWithoutRemovingIt()
        {
            Own(1);
            roar.Step(20f);
            source.Running = false;
            roar.Step(100f);
            Assert.That(roar.BuffRemaining, Is.EqualTo(5f).Within(.0001));
            Assert.That(source.Multiplier, Is.EqualTo(1.1f).Within(.0001));
            source.Running = true;
            roar.Step(5f);
            Assert.That(source.Multiplier, Is.EqualTo(1f));
        }

        [Test] public void NewRunLossAndDestroyRestoreTheBaseAttack()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * .5f, 4f);
            objects.Add(sprite);
            var so = new SerializedObject(roar);
            so.FindProperty("auraSprite").objectReferenceValue = sprite;
            so.ApplyModifiedPropertiesWithoutUndo();

            Own(1); roar.Step(20f);
            var visual = roar.AuraVisual;
            Assert.That(visual, Is.Not.Null);
            Assert.That(visual.transform.localScale.x * sprite.bounds.size.x, Is.EqualTo(2f).Within(.001));
            source.RequestReset();
            Assert.That(roar.HasActiveBuff, Is.False);
            Assert.That(source.Multiplier, Is.EqualTo(1f));
            Assert.That(visual == null, Is.True);

            roar.Step(20f);
            Assert.That(source.Multiplier, Is.EqualTo(1.1f).Within(.0001));
            inventory.ResetInventory();
            Assert.That(roar.HasActiveBuff, Is.False);
            Assert.That(source.Multiplier, Is.EqualTo(1f), "skill loss restores the base attack");
            // OnDisable/OnDestroy 정리는 EditMode에서 호출되지 않으므로 PlayerBattleRoarIntegrationTests(PlayMode)에서 검사한다.
        }

        [Test] public void AuraFollowsOwner()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.one * .5f, 4f);
            objects.Add(sprite);
            var so = new SerializedObject(roar);
            so.FindProperty("auraSprite").objectReferenceValue = sprite;
            so.ApplyModifiedPropertiesWithoutUndo();
            Own(1); roar.Step(20f);
            owner.transform.position = new Vector3(3f, -2f, 0f);
            roar.Step(.5f);
            Assert.That((Vector2)roar.AuraVisual.transform.position, Is.EqualTo(new Vector2(3f, -2f)));
        }

        // #284: 효과음은 실제로 버프가 걸린 시점에만 알린다. 빈 쿨타임 시도·거부된 요청·적 시전자는 알리지 않는다.
        [Test] public void ReportsTheCueOnlyWhenTheBuffActuallyStarts()
        {
            var cues = new List<string>();
            void Handler(string id, Vector3 position, bool impact) => cues.Add(id + (impact ? ".impact" : ""));
            AutoSkillBehaviour.SoundRequested += Handler;
            try
            {
                Own(1);
                roar.Step(19.9f);
                Assert.That(cues, Is.Empty, "쿨타임 중에는 소리가 없다");
                roar.Step(.1f);
                Assert.That(cues, Is.EqualTo(new[] { "knight.battle_roar" }));
                source.Accept = false;
                roar.Step(20f);
                Assert.That(cues.Count, Is.EqualTo(1), "거부된 요청은 소리를 내지 않는다");
            }
            finally { AutoSkillBehaviour.SoundRequested -= Handler; }
        }

        [Test] public void RejectedRequestDoesNotStartABuff()
        {
            Own(1);
            source.Accept = false;
            roar.Step(20f);
            Assert.That(roar.HasActiveBuff, Is.False);
            Assert.That(source.Multiplier, Is.EqualTo(1f));
        }

        [Test] public void EnemyCasterNeverRequestsAMultiplier()
        {
            source.External = true; source.Enemy = true; source.Level = 1;
            roar.Configure(null, source, definition);
            roar.Step(20f); roar.Step(1f);
            Assert.That(roar.HasActiveBuff, Is.False);
            Assert.That(source.Requests, Is.Zero, "only clean-up releases may reach the source");
        }

        [Test] public void AttackSkillDamageReadsTheRoarMultiplierAndEnemyCastersDoNot()
        {
            var wave = AssetDatabase.LoadAssetAtPath<SkillDefinition>(
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Knight/Skill_Knight_SwordWave.asset");
            Assert.That(wave.TryGetLevelData(1, out var data), Is.True);
            var baseDamage = 0f;
            foreach (var effect in data.Effects) if (effect.EffectId == "damage") baseDamage = effect.Value;
            Assert.That(baseDamage, Is.GreaterThan(0f));

            var probeOwner = new GameObject("DamageProbe"); objects.Add(probeOwner);
            var probeInventory = probeOwner.AddComponent<SkillInventory>();
            var probeSource = probeOwner.AddComponent<BattleRoarTestSource>();
            var probe = probeOwner.AddComponent<DamageProbeSkill>();
            probe.Configure(probeInventory, probeSource, wave);
            Assert.That(probeInventory.TryStore(wave, 1, out _), Is.True);

            Assert.That(probe.ReadDamage(1), Is.EqualTo(baseDamage).Within(.0001), "배율 없음");
            Assert.That(probeSource.TrySetOwnerAttackMultiplier(roar, 1.1f), Is.True);
            Assert.That(probe.ReadDamage(1), Is.EqualTo(baseDamage * 1.1f).Within(.0001), "공격 스킬 피해 +10%");
            probeSource.TrySetOwnerAttackMultiplier(roar, 1f);
            Assert.That(probe.ReadDamage(1), Is.EqualTo(baseDamage).Within(.0001), "종료되면 원복");

            probeSource.TrySetOwnerAttackMultiplier(roar, 1.1f);
            probeSource.External = true; probeSource.Enemy = true; probeSource.Level = 1;
            probe.Configure(null, probeSource, wave);
            Assert.That(wave.TryGetEnemyLevelData(1, out var enemyData), Is.True);
            var enemyDamage = 0f;
            foreach (var effect in enemyData.Effects) if (effect.EffectId == "enemy_damage") enemyDamage = effect.Value;
            Assert.That(enemyDamage, Is.GreaterThan(0f));
            Assert.That(probe.ReadDamage(1), Is.EqualTo(enemyDamage).Within(.0001), "적 시전자는 배율을 받지 않는다");
        }

        private bool Upgrade(int times)
        {
            for (var i = 0; i < times; i++) if (inventory.Acquire(definition, out _) != SkillAcquisitionResult.LeveledUp) return false;
            return true;
        }

        private void Own(int level) => Assert.That(inventory.TryStore(definition, level, out _), Is.True);

        private SkillDefinition Custom(float interval, float duration)
        {
            var copy = Object.Instantiate(definition); objects.Add(copy);
            var so = new SerializedObject(copy);
            so.FindProperty("id").stringValue = "test.battle_roar_short";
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

    public sealed class DamageProbeSkill : AutoSkillBehaviour
    {
        public float ReadDamage(int level) => TryRead(level, "damage", out var value) ? value : -1f;
        protected override void Cast(int level) { }
    }

    public sealed class BattleRoarTestSource : AutoSkillSource
    {
        public bool Running = true, External, Enemy, Accept = true;
        public int Level = 1, Requests;
        private readonly Dictionary<Object, float> multipliers = new Dictionary<Object, float>();
        public override bool CanSimulate => Running;
        public override bool UsesExternalSkillLevel => External;
        public override bool IsEnemyCaster => Enemy;
        public override bool TryGetSkillLevel(out int level) { level = Level; return level >= 1 && level <= 3; }
        public int OwnerCount => multipliers.Count;
        public float Multiplier
        {
            get { var m = 1f; foreach (var value in multipliers.Values) m *= value; return m; }
        }
        public override float OwnerSkillDamageMultiplier => Multiplier;
        public override bool TrySetOwnerAttackMultiplier(Object effectOwner, float multiplier)
        {
            if (multiplier > 1f) Requests++;
            if (!Accept && multiplier > 1f) return false;
            if (multiplier > 1f) multipliers[effectOwner] = multiplier; else multipliers.Remove(effectOwner);
            return true;
        }
    }
}
