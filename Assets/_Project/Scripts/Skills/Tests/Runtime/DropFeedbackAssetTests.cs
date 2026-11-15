#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Skills.Tests
{
    public sealed class DropFeedbackAssetTests
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Drops/DropSystemWithFeedback.prefab";
        private readonly List<GameObject> objects = new List<GameObject>();
        private DropSystem drops;
        private DropCollectionFeedback feedback;
        private DropCollector collector;
        private CoinWallet wallet;
        private FeedbackTestReceiver receiver;
        private ParticleSystem coins, potions;
        private AudioSource audio;
        private DropDefinition coin, potion;
        private float previousScale;

        [SetUp]
        public void Setup()
        {
            previousScale = Time.timeScale;
            Time.timeScale = 1f;
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            objects.Add(root);
            drops = root.GetComponent<DropSystem>();
            feedback = root.GetComponent<DropCollectionFeedback>();
            coins = Reference<ParticleSystem>(feedback, "coinParticles");
            potions = Reference<ParticleSystem>(feedback, "potionParticles");
            audio = Reference<AudioSource>(feedback, "audioSource");
            var owner = New("DropFeedbackAssetCollector");
            wallet = owner.AddComponent<CoinWallet>();
            collector = owner.AddComponent<DropCollector>();
            receiver = owner.AddComponent<FeedbackTestReceiver>();
            Set(collector, "drops", drops);
            Set(collector, "wallet", wallet);
            Set(collector, "source", owner.AddComponent<FeedbackTestSource>());
            Set(collector, "potionReceiver", receiver);
            var data = new SerializedObject(collector);
            data.FindProperty("magnetRadius").floatValue = 3;
            data.FindProperty("magnetSpeed").floatValue = 1;
            data.FindProperty("pickupRadius").floatValue = .1f;
            data.ApplyModifiedPropertiesWithoutUndo();
            coin = AssetDatabase.LoadAssetAtPath<DropDefinition>("Assets/_Project/Data/Drops/Drop_Coin.asset");
            potion = AssetDatabase.LoadAssetAtPath<DropDefinition>("Assets/_Project/Data/Drops/Drop_Potion.asset");
            if (Object.FindAnyObjectByType<AudioListener>() == null) New("DropFeedbackTestListener").AddComponent<AudioListener>();
            audio.Stop();
        }

        [TearDown]
        public void Teardown()
        {
            for (var i = objects.Count - 1; i >= 0; i--)
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            objects.Clear();
            Time.timeScale = previousScale;
        }

        [Test]
        public void VariantKeepsOriginalDropTemplateAndWiresDedicatedPresentation()
        {
            CollectionAssert.Contains(AssetDatabase.GetDependencies(PrefabPath), "Assets/_Project/Prefabs/Drops/DropSystem.prefab");
            Assert.That(Reference<DropSystem>(feedback, "drops"), Is.SameAs(drops));
            var template = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Drops/DropItem.prefab").GetComponent<DropItem>();
            Assert.That(Reference<DropItem>(drops, "itemPrefab"), Is.SameAs(template));
            Assert.That(coins, Is.Not.SameAs(potions));
            foreach (var particles in new[] { coins, potions })
            {
                Assert.That(particles.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.World));
                Assert.That(particles.main.playOnAwake, Is.False);
                Assert.That(particles.emission.enabled, Is.False);
                Assert.That(particles.main.maxParticles, Is.EqualTo(64));
                var material = particles.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                Assert.That(material, Is.Not.Null);
                Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Particles/Unlit"));
                Assert.That(material.renderQueue, Is.EqualTo(3000));
            }
            Assert.That(audio.playOnAwake || audio.loop, Is.False);
            Assert.That(audio.spatialBlend, Is.Zero);
            Assert.That(audio.clip, Is.Null, "Clips are chosen by the accepted reward kind.");
        }

        [TestCase("coinClip", "Coin", .23f)]
        [TestCase("potionClip", "Potion", .38f)]
        public void ImportedClipsAreRealNonClippingMonoSignals(string field, string kind, float duration)
        {
            var clip = Reference<AudioClip>(feedback, field);
            Assert.That(clip, Is.SameAs(AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Audio/Skills/SoulSFX_" + kind + "Pickup_v1.wav")));
            Assert.That(clip.channels, Is.EqualTo(1));
            Assert.That(clip.frequency, Is.EqualTo(44100));
            Assert.That(clip.length, Is.EqualTo(duration).Within(.001f));
            Assert.That(clip.LoadAudioData(), Is.True);
            var samples = new float[clip.samples];
            Assert.That(clip.GetData(samples, 0), Is.True);
            var peak = 0f;
            var energy = 0f;
            foreach (var sample in samples)
            {
                Assert.That(float.IsNaN(sample) || float.IsInfinity(sample), Is.False);
                peak = Mathf.Max(peak, Mathf.Abs(sample));
                energy += sample * sample;
            }
            Assert.That(peak, Is.GreaterThan(.1f).And.LessThan(.5f));
            Assert.That(energy / samples.Length, Is.GreaterThan(.001f));
            Assert.That(samples[0], Is.Zero.Within(.0001f));
            Assert.That(samples[samples.Length - 1], Is.Zero.Within(.0001f));
        }

        [Test]
        public void CoinCollectionEmitsGoldAndPlaysActualClipAfterPoolReturn()
        {
            var item = Collect(coin);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            Assert.That(coins.particleCount, Is.EqualTo(6));
            Assert.That(potions.particleCount, Is.Zero);
            Assert.That(coins.main.startColor.color.r, Is.GreaterThan(coins.main.startColor.color.b));
            Assert.That(audio.isPlaying, Is.True);
        }

        [Test]
        public void RejectedPotionHasNoFeedbackAndAcceptedPotionEmitsTeal()
        {
            receiver.Accept = false;
            Assert.That(drops.TrySpawn(potion, Vector3.zero, out var item), Is.True);
            collector.ProcessDrops(1f);
            Assert.That(item.IsInitialized, Is.True);
            Assert.That(coins.particleCount + potions.particleCount, Is.Zero);
            Assert.That(audio.isPlaying, Is.False);
            receiver.Accept = true;
            collector.ProcessDrops(1f);
            Assert.That(item.IsInitialized, Is.False);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(potions.particleCount, Is.EqualTo(6));
            Assert.That(coins.particleCount, Is.Zero);
            Assert.That(potions.main.startColor.color.g, Is.GreaterThan(potions.main.startColor.color.r));
            Assert.That(audio.isPlaying, Is.True);
        }

        [Test]
        public void RepeatedCollectionUsesBoundedEmittersAndOnePooledItem()
        {
            var emitter = coins.GetInstanceID();
            var sound = audio.GetInstanceID();
            DropItem first = null;
            for (var i = 0; i < 32; i++)
            {
                var item = Collect(coin);
                if (first == null) first = item;
                else Assert.That(item, Is.SameAs(first));
            }
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount * 32));
            Assert.That(coins.GetInstanceID(), Is.EqualTo(emitter));
            Assert.That(audio.GetInstanceID(), Is.EqualTo(sound));
            Assert.That(coins.particleCount, Is.EqualTo(64));
            Assert.That(drops.PooledCount, Is.EqualTo(1));
            Assert.That(drops.GetComponentsInChildren<ParticleSystem>().Length, Is.EqualTo(2));
        }

        [Test]
        public void ResetAndDisableClearPresentationWithoutChangingRewards()
        {
            Collect(coin);
            drops.ResetForNewRun();
            feedback.ResetForNewRun();
            Assert.That(coins.particleCount + potions.particleCount, Is.Zero);
            Assert.That(audio.isPlaying, Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount));
            feedback.enabled = false;
            Collect(coin);
            Assert.That(coins.particleCount, Is.Zero);
            feedback.enabled = true;
            Collect(coin);
            Assert.That(coins.particleCount, Is.EqualTo(6), "Reenable must subscribe only once.");
            Assert.That(wallet.Balance, Is.EqualTo(coin.Amount * 3));
        }

        [UnityTest]
        public IEnumerator ActualParticlesExpireWithoutFurtherEmission()
        {
            Collect(coin);
            Assert.That(coins.particleCount, Is.EqualTo(6));
            yield return new WaitForSeconds(.5f);
            Assert.That(coins.particleCount + potions.particleCount, Is.Zero);
            Assert.That(audio.isPlaying, Is.False);
        }

        private DropItem Collect(DropDefinition definition)
        {
            Assert.That(drops.TrySpawn(definition, Vector3.zero, out var item), Is.True);
            collector.ProcessDrops(1f);
            return item;
        }
        private GameObject New(string name) { var go = new GameObject(name); objects.Add(go); return go; }
        private static T Reference<T>(Object target, string field) where T : Object => (T)new SerializedObject(target).FindProperty(field).objectReferenceValue;
        private static void Set(Object target, string field, Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
