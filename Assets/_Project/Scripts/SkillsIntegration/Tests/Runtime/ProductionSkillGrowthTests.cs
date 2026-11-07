#if UNITY_EDITOR
using System.Collections.Generic;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;

namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class RuntimeGrowthSource : AutoSkillSource
    {
        public bool Enemy;
        public bool Playing = true;
        public int Level;
        public override bool CanSimulate => Playing;
        public override bool IsEnemyCaster => Enemy;
        public override bool UsesExternalSkillLevel => Enemy;
        public override bool TryGetSkillLevel(out int level) { level = Level; return true; }
    }

    public sealed class RuntimeGrowthTarget : MonoBehaviour, IDamageable
    {
        public readonly List<float> Hits = new List<float>();
        public bool IsAlive => true;
        public float CurrentHealth => 10000f;
        public float MaxHealth => 10000f;
        public bool TryTakeDamage(DamageInfo info) { Hits.Add(info.Amount); return true; }
    }

    public sealed class ProductionSkillGrowthTests
    {
        [TestCase(false, 10, 6.25f, 44.8f)]
        [TestCase(true, 3, 5f, 30f)]
        public void RealPulseUsesPlayerLevelTenOrPreservedEnemyProfile_AndClearsOnReset(
            bool enemy, int level, float interval, float damage)
        {
            var root = new GameObject("Growth pulse owner");
            var targetObject = new GameObject("Growth pulse recipient");
            var previousScale = Time.timeScale;
            try
            {
                // Isolated world location/layer prevents interaction with the active test scene.
                root.transform.position = new Vector3(25000f, 25000f);
                targetObject.transform.position = root.transform.position + Vector3.right;
                targetObject.layer = 29;
                targetObject.AddComponent<CircleCollider2D>().radius = 0.05f;
                var target = targetObject.AddComponent<RuntimeGrowthTarget>();
                var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(
                    "Assets/_Project/Scripts/Skills/Automatic/Characters/Golem/Skill_GolemEarthPulse.asset");
                var inventory = root.AddComponent<SkillInventory>();
                if (!enemy) Assert.That(inventory.TryStore(definition, level, out _), Is.True);
                var source = root.AddComponent<RuntimeGrowthSource>(); source.Enemy = enemy; source.Level = level;
                var skill = root.AddComponent<GolemPulseSkill>(); skill.Configure(inventory, source, definition);
                skill.SetTargetLayers(1 << 29);
                Physics2D.SyncTransforms();
                skill.Step(interval - 0.01f); Assert.That(target.Hits, Is.Empty);
                source.Playing = false; skill.Step(20f); Assert.That(target.Hits, Is.Empty);
                source.Playing = true; skill.Step(0.02f);
                if (enemy)
                {
                    Assert.That(target.Hits, Is.Empty, "Enemy telegraph must precede damage.");
                    skill.Step(0.81f);
                }
                Assert.That(target.Hits.Count, Is.EqualTo(1));
                Assert.That(target.Hits[0], Is.EqualTo(damage).Within(0.001f));
                source.RequestReset();
                var count = target.Hits.Count;
                skill.Step(0.41f);
                Assert.That(target.Hits.Count, Is.EqualTo(count), "Reset must clear pending extra pulses.");
                if (!enemy)
                {
                    inventory.ResetInventory();
                    skill.Step(interval + 1f);
                    Assert.That(target.Hits.Count, Is.EqualTo(count), "Lost skill must not cast again.");
                }
            }
            finally
            {
                Object.DestroyImmediate(root); Object.DestroyImmediate(targetObject); Time.timeScale = previousScale;
            }
        }
    }
}
#endif
