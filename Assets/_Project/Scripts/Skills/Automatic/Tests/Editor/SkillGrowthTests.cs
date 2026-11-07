using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace SoulShift.Skills.Automatic.Tests
{
    public sealed class GrowthSource : AutoSkillSource
    {
        public bool Enemy;
        public int Level = 1;
        public override bool IsEnemyCaster => Enemy;
        public override bool UsesExternalSkillLevel => true;
        public override bool TryGetSkillLevel(out int level) { level = Level; return true; }
        public override bool CanSimulate => true;
    }

    public sealed class GrowthProbe : AutoSkillBehaviour
    {
        public int Casts;
        public float Damage;
        public bool Read(int level, string key, out float value) => TryRead(level, key, out value);
        protected override void Cast(int level) { Casts++; TryRead(level, "damage", out Damage); }
    }

    public sealed class SkillGrowthTests
    {
        private static GrowthProfiles Expected => JsonUtility.FromJson<GrowthProfiles>(
            AssetDatabase.LoadAssetAtPath<TextAsset>(SkillMechanicsFixture.Folder + "ApprovedSkillGrowthProfiles.json").text);

        private static IEnumerable Profiles()
        {
            foreach (var profile in Expected.profiles)
            {
                for (var level = 1; level <= 10; level++)
                    yield return new TestCaseData(profile.path, level, false).SetName(profile.id + "_Player_Lv" + level);
                for (var level = 1; level <= 3; level++)
                    yield return new TestCaseData(profile.path, level, true).SetName(profile.id + "_EnemyPreserved_Lv" + level);
            }
        }

        [TestCaseSource(nameof(Profiles))]
        public void ProductionProfileAndRuntimeReadsMatchApprovedValues(string path, int level, bool enemy)
        {
            var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(path);
            Assert.That(definition, Is.Not.Null);
            Assert.That(definition.IsValid, Is.True);
            var expected = System.Array.Find(Expected.profiles, x => x.path == path);
            var data = enemy ? expected.enemyLevels[level - 1] : expected.levels[level - 1];
            var owner = new GameObject("Growth profile");
            try
            {
                var source = owner.AddComponent<GrowthSource>(); source.Enemy = enemy; source.Level = level;
                var probe = owner.AddComponent<GrowthProbe>(); probe.Configure(null, source, definition);
                foreach (var effect in data.effects)
                {
                    Assert.That(probe.Read(level, effect.effectId, out var actual), Is.True, effect.effectId);
                    var expectedValue = enemy && effect.effectId == "damage"
                        ? System.Array.Find(data.effects, x => x.effectId == "enemy_damage").value : effect.value;
                    Assert.That(actual, Is.EqualTo(expectedValue).Within(0.0001f), effect.effectId);
                }
                Assert.That(enemy ? definition.TryGetEnemyLevelData(level, out var current)
                    : definition.TryGetLevelData(level, out current), Is.True);
                Assert.That(current.Effects.Count, Is.EqualTo(data.effects.Length));
                Assert.That(current.Description, Is.Not.Null.And.Not.Empty);
                var interval = System.Array.Find(data.effects, x => x.effectId == "interval").value;
                probe.Step(interval - 0.01f); Assert.That(probe.Casts, Is.Zero);
                probe.Step(0.02f); Assert.That(probe.Casts, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [Test]
        public void EnemyProfileDoesNotFallBackToPlayerAboveEnemyLevelThree()
        {
            var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(Expected.profiles[0].path);
            Assert.That(definition.TryGetEnemyLevelData(0, out _), Is.False);
            Assert.That(definition.TryGetEnemyLevelData(4, out _), Is.False);
            Assert.That(definition.TryGetLevelData(10, out _), Is.True);
            Assert.That(definition.TryGetLevelData(11, out _), Is.False);
        }
    }
}
