#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Enemies;
using SoulShift.Skills;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    public sealed class ResetDropsOnSpawn : MonoBehaviour
    {
        private void OnEnable() => GetComponentInParent<DropSystem>().ResetForNewRun();
    }

    // Mobs belongs to Assembly-CSharp. Reflect only that boundary so runtime assemblies
    // need no new dependency or ownership change for these prefab integration checks.
    public sealed class MobShadowDropTests
    {
        private const string SettingsPath = "Assets/_Project/Data/Drops/DropSettings_MobShadowA.asset";
        private const string SystemPath = "Assets/_Project/Prefabs/Drops/DropSystem.prefab";
        private const string ItemPath = "Assets/_Project/Prefabs/Drops/DropItem.prefab";
        private const string MobPath = "Assets/_Project/Prefabs/Enemies/Mob_ShadowA.prefab";
        private readonly List<Object> created = new List<Object>();
        private DropSystem drops;
        private GameObject mob;
        private MonoBehaviour binding;
        private DropSettings settings;
        private float oldTimeScale;

        [SetUp]
        public void SetUp()
        {
            oldTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            settings = Load<DropSettings>(SettingsPath);
            drops = Keep(Object.Instantiate(Load<GameObject>(SystemPath))).GetComponent<DropSystem>();
            mob = Keep(Object.Instantiate(Load<GameObject>(MobPath)));
            mob.transform.position = new Vector3(19000f, 19000f, 0f);
            binding = mob.GetComponents<MonoBehaviour>()
                .Single(component => component.GetType().FullName == "SoulShift.Mobs.MobDropOnDeath");
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
            Time.timeScale = oldTimeScale;
        }

        [Test]
        public void Assets_LinkValidSettingsVisibleRewardsAndInactiveTemplate()
        {
            Assert.That(settings.IsValid, Is.True, "Drop probability and amounts require an explicit policy.");
            Assert.That(new SerializedObject(binding).FindProperty("dropSettings").objectReferenceValue,
                Is.EqualTo(settings));
            var template = Load<GameObject>(ItemPath);
            Assert.That(template.activeSelf, Is.False);
            Assert.That(template.GetComponent<DropItem>(), Is.Not.Null);
            Assert.That(new SerializedObject(drops).FindProperty("itemPrefab").objectReferenceValue,
                Is.EqualTo(template.GetComponent<DropItem>()));
            var data = new SerializedObject(settings);
            Assert.That(data.FindProperty("policy").intValue, Is.EqualTo((int)DropPolicy.CoinAndOptionalPotion));
            foreach (var name in new[] { "coin", "potion" })
            {
                var reward = (DropDefinition)data.FindProperty(name).objectReferenceValue;
                Assert.That(reward.IsValid, Is.True);
                Assert.That(reward.Sprite, Is.Not.Null);
                Assert.That(reward.Sprite.texture.filterMode, Is.EqualTo(FilterMode.Point));
                Assert.That(reward.Sprite.pixelsPerUnit, Is.EqualTo(32f));
            }
        }

        [Test]
        public void Requests_UseLinkedPolicyAtProbabilityBoundary()
        {
            var data = new SerializedObject(settings);
            var probability = data.FindProperty("potionProbability").floatValue;
            Assert.That(probability, Is.EqualTo(0.1f), "The production drop chance must match the agreed 10%.");
            var samples = new[] { 0f, 0.0999f, 0.1f, 0.99999994f };
            foreach (var sample in samples)
            {
                var before = drops.Count;
                Assert.That(RequestDrop(sample), Is.True);
                var items = drops.GetComponentsInChildren<DropItem>().Skip(before).ToArray();
                Assert.That(items.Length, Is.EqualTo(sample < probability ? 2 : 1));
                Assert.That(items.Count(item => item.Kind == DropKind.Coin), Is.EqualTo(1));
                Assert.That(items.Count(item => item.Kind == DropKind.Potion), Is.EqualTo(sample < probability ? 1 : 0));
                foreach (var item in items)
                {
                    var definition = (DropDefinition)data.FindProperty(item.Kind == DropKind.Coin ? "coin" : "potion")
                        .objectReferenceValue;
                    Assert.That(item.Amount, Is.EqualTo(definition.Amount));
                    Assert.That(item.GetComponent<SpriteRenderer>().sprite, Is.EqualTo(definition.Sprite));
                    Assert.That(item.transform.position, Is.EqualTo(mob.transform.position));
                }
            }
        }

        [UnityTest]
        public IEnumerator Death_WithoutBonusKeepsCoinAfterMobRemoval() => CheckDeath(0f, 1);

        [UnityTest]
        public IEnumerator Death_WithBonusKeepsBothRewardsAfterMobRemoval() => CheckDeath(1f, 2);

        private IEnumerator CheckDeath(float potionProbability, int count)
        {
            var policy = Keep(Object.Instantiate(settings));
            SetFloat(policy, "potionProbability", potionProbability);
            SetReference(binding, "dropSettings", policy);
            var lifecycle = mob.GetComponent<EnemyLifecycle2D>();
            Assert.That(lifecycle.Definition.LeavesPossessableCorpse, Is.False);
            Assert.That(lifecycle.ApplyDamage(lifecycle.Health.MaxHealth), Is.True);
            Assert.That(lifecycle.ApplyDamage(1f), Is.False);
            Assert.That(drops.Count, Is.EqualTo(count));
            var rewards = drops.GetComponentsInChildren<DropItem>();
            Assert.That(rewards.Count(item => item.Kind == DropKind.Coin), Is.EqualTo(1));
            Assert.That(rewards.Count(item => item.Kind == DropKind.Potion), Is.EqualTo(count - 1));
            foreach (var reward in rewards)
                Assert.That(reward.transform.position, Is.EqualTo(mob.transform.position));
            yield return null;
            Assert.That(mob == null, Is.True);
            yield return null;
            Assert.That(drops.Count, Is.EqualTo(count));
            foreach (var reward in rewards)
                Assert.That(reward != null && reward.gameObject.activeInHierarchy, Is.True);
        }

        [Test]
        public void NewRun_ReturnsRewardToPoolAndAllowsReuse()
        {
            Assert.That(RequestDrop(0f), Is.True);
            var first = drops.GetComponentsInChildren<DropItem>();
            drops.ResetForNewRun();
            Assert.That(drops.Count, Is.Zero);
            foreach (var reward in first) Assert.That(reward.gameObject.activeSelf, Is.False);
            Assert.That(RequestDrop(0f), Is.True);
            Assert.That(drops.Count, Is.EqualTo(first.Length));
            Assert.That(drops.GetComponentsInChildren<DropItem>(), Is.EquivalentTo(first));
        }

        [TestCase(float.NaN)]
        [TestCase(1f)]
        public void InvalidExplicitSample_DoesNotFallBackToRandomReward(float sample)
        {
            Assert.That(RequestDrop(sample), Is.False);
            Assert.That(drops.Count, Is.Zero);
        }

        [Test]
        public void SpawnCallbackStartingNewRun_DoesNotLeaveOldBonusInNewRun()
        {
            var template = Keep(Object.Instantiate(Load<GameObject>(ItemPath)));
            template.AddComponent<ResetDropsOnSpawn>();
            SetReference(drops, "itemPrefab", template.GetComponent<DropItem>());
            var policy = Keep(Object.Instantiate(settings));
            SetFloat(policy, "potionProbability", 1f);
            Assert.That(drops.SpawnRewardsFromSettings(policy, 0f, Vector3.zero), Is.EqualTo(1));
            Assert.That(drops.Count, Is.Zero);
            Assert.That(drops.GetComponentsInChildren<DropItem>(), Is.Empty);
        }

        private bool RequestDrop(float sample)
        {
            var method = binding.GetType().GetMethod("RequestDrop", BindingFlags.Instance | BindingFlags.Public);
            Assert.That(method, Is.Not.Null);
            return (bool)method.Invoke(binding, new object[] { mob.transform.position, sample });
        }

        private T Keep<T>(T value) where T : Object { created.Add(value); return value; }
        private static void SetReference(Object target, string property, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void SetFloat(Object target, string property, float value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(property).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static T Load<T>(string path) where T : Object
        {
            var value = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(value, Is.Not.Null, path);
            return value;
        }
    }
}
#endif
