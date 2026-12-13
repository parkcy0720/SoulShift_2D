using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;
using UnityEngine;

namespace SoulShift.Skills.Tests
{
    public sealed class FeedbackTestSource : DropCollectionSource
    {
        public override bool CanCollect => true;
    }

    public sealed class FeedbackTestReceiver : PotionReceiver
    {
        public bool Accept = true;
        public override bool TryReceivePotion(int amount) => Accept;
    }

    public sealed class DropCollectionFeedbackTests
    {
        private readonly List<Object> created = new List<Object>();
        private DropSystem drops;
        private DropCollector collector;
        private CoinWallet wallet;
        private DropDefinition coin;
        private DropDefinition potion;
        private float oldTimeScale;

        [SetUp]
        public void SetUp()
        {
            oldTimeScale = Time.timeScale;
            Time.timeScale = 1f;
            drops = Keep(new GameObject("Drops")).AddComponent<DropSystem>();
            var template = Keep(new GameObject("Template"));
            template.SetActive(false);
            Set(drops, "itemPrefab", template.AddComponent<DropItem>());
            wallet = Keep(new GameObject("Wallet")).AddComponent<CoinWallet>();
            collector = Keep(new GameObject("Collector")).AddComponent<DropCollector>();
            Set(collector, "drops", drops);
            Set(collector, "wallet", wallet);
            Set(collector, "source", Keep(new GameObject("Source")).AddComponent<FeedbackTestSource>());
            Set(collector, "magnetRadius", 3f);
            Set(collector, "magnetSpeed", 1f);
            Set(collector, "pickupRadius", 0.1f);
            coin = Definition(DropKind.Coin, 7);
            potion = Definition(DropKind.Potion, 3);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i] != null) Object.DestroyImmediate(created[i]);
            created.Clear();
            Time.timeScale = oldTimeScale;
        }

        private DropDefinition Definition(DropKind kind, int amount)
        {
            var definition = Keep(ScriptableObject.CreateInstance<DropDefinition>());
            Set(definition, "kind", kind);
            Set(definition, "amount", amount);
            return definition;
        }

        private FeedbackTestReceiver ConfigurePotion()
        {
            var receiver = Keep(new GameObject("Receiver")).AddComponent<FeedbackTestReceiver>();
            Set(collector, "potionReceiver", receiver);
            return receiver;
        }

        private void Spawn(DropDefinition definition, Vector3 position)
        {
            Assert.That(drops.TrySpawn(definition, position, out _), Is.True);
        }

        private T Keep<T>(T value) where T : Object { created.Add(value); return value; }
        private static void Set(Object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(target, value);

        [UnityTest]
        public IEnumerator AudioAndParticleLifetime_PlayStopAndResumeAfterReset()
        {
            var feedback = CreateFeedback(out var coins, out _);
            var sound = Keep(new GameObject("CollectionAudio")).AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.Stop();
            Assert.That(sound.isPlaying, Is.False);
            Set(feedback, "audioSource", sound);
            var clip = Keep(AudioClip.Create("CollectionTest", 44100, 1, 44100, false));
            Set(feedback, "coinClip", clip);
            var main = coins.main;
            main.startLifetime = 0.1f;
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(sound.isPlaying, Is.True);
            Assert.That(coins.particleCount, Is.EqualTo(2));
            yield return new WaitForSeconds(0.25f);
            Assert.That(coins.particleCount, Is.Zero, "Emitted particles must advance and expire.");
            feedback.ResetForNewRun();
            Assert.That(sound.isPlaying, Is.False);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(sound.isPlaying, Is.True);
            feedback.enabled = false;
            Assert.That(sound.isPlaying, Is.False);
            Assert.That(coins.particleCount, Is.Zero);
        }

        [TestCase(DropKind.Coin)]
        [TestCase(DropKind.Potion)]
        public void Feedback_AudioUsesOnlyMatchingClip_AndSkipsDisabledSource(DropKind kind)
        {
            var feedback = CreateFeedback(out var coins, out var potions);
            ConfigurePotion();
            var sound = Keep(new GameObject("Audio")).AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.Stop();
            Assert.That(sound.isPlaying, Is.False);
            Set(feedback, "audioSource", sound);
            var clip = Keep(AudioClip.Create("Feedback", 44100, 1, 44100, false));
            var matchingField = kind == DropKind.Coin ? "coinClip" : "potionClip";
            var otherField = kind == DropKind.Coin ? "potionClip" : "coinClip";
            var definition = kind == DropKind.Coin ? coin : potion;
            Set(feedback, otherField, clip);
            Spawn(definition, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(sound.isPlaying, Is.False, "The other kind's clip must not play.");
            Set(feedback, matchingField, clip);
            Spawn(definition, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(sound.isPlaying, Is.True);
            feedback.ResetForNewRun();
            sound.enabled = false;
            Spawn(definition, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(sound.isPlaying, Is.False);
            Assert.That(coins.particleCount + potions.particleCount, Is.EqualTo(2));
            Assert.That(drops.Count, Is.Zero);
        }

        [Test]
        public void Feedback_CoinAndPotionEmitOnlyTheirOwnParticlesAtCopiedPosition()
        {
            var feedback = CreateFeedback(out var coins, out var potions);
            ConfigurePotion();
            var position = new Vector3(0f, 0f, 4f);
            Spawn(coin, position);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.EqualTo(2));
            Assert.That(potions.particleCount, Is.Zero);
            var values = new ParticleSystem.Particle[2];
            coins.GetParticles(values);
            Assert.That(values[0].position, Is.EqualTo(position));
            Assert.That(coins.transform.position, Is.EqualTo(Vector3.one * 20f));
            Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.EqualTo(2));
            Assert.That(potions.particleCount, Is.EqualTo(2));
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.Zero);
            Assert.That(feedback.enabled, Is.True);
        }

        [Test]
        public void Feedback_SecondCollectionDoesNotMovePreviousParticlesOrCreateObjects()
        {
            CreateFeedback(out var coins, out _);
            var children = drops.transform.childCount;
            Spawn(coin, new Vector3(0f, 0f, 4f));
            collector.ProcessDrops(1f);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            var values = new ParticleSystem.Particle[4];
            Assert.That(coins.GetParticles(values), Is.EqualTo(4));
            Assert.That(values[0].position, Is.EqualTo(new Vector3(0f, 0f, 4f)));
            Assert.That(values[2].position, Is.EqualTo(Vector3.zero));
            Assert.That(drops.transform.childCount, Is.EqualTo(children + 1)); // one reused drop
        }

        [Test]
        public void Feedback_DisableClearsAndUnsubscribes_ReenableSubscribesOnce()
        {
            var feedback = CreateFeedback(out var coins, out _);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            feedback.enabled = false;
            Assert.That(coins.particleCount, Is.Zero);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.Zero);
            feedback.enabled = true;
            feedback.enabled = false;
            feedback.enabled = true;
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.EqualTo(2));
            Object.DestroyImmediate(feedback);
            Assert.That(coins.particleCount, Is.Zero);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.Zero);
        }

        [Test]
        public void Feedback_ResetClearsBothEmittersAndKeepsSubscription()
        {
            var feedback = CreateFeedback(out var coins, out var potions);
            ConfigurePotion();
            Spawn(coin, Vector3.zero);
            Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            feedback.ResetForNewRun();
            feedback.ResetForNewRun();
            Assert.That(coins.particleCount, Is.Zero);
            Assert.That(potions.particleCount, Is.Zero);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.EqualTo(2));
            Assert.That(wallet.Balance, Is.EqualTo(14)); // presentation reset owns no rewards
        }

        [Test]
        public void Feedback_RejectedPotionAndCoinOverflowDoNotEmit()
        {
            CreateFeedback(out var coins, out var potions);
            ConfigurePotion().Accept = false;
            wallet.TryAdd(int.MaxValue);
            Spawn(coin, Vector3.zero);
            Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.Zero);
            Assert.That(potions.particleCount, Is.Zero);
            Assert.That(drops.Count, Is.EqualTo(2));
        }

        [Test]
        public void Feedback_ResetDuringPayoutDoesNotEmitOldRun()
        {
            var feedback = CreateFeedback(out var coins, out _);
            wallet.Changed += () => { drops.ResetForNewRun(); feedback.ResetForNewRun(); };
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.Zero);
        }

        [Test]
        public void Feedback_MissingOptionalReferencesDoesNotBlockPayment()
        {
            var feedback = CreateFeedback(out var coins, out var potions);
            Set(feedback, "coinParticles", null);
            Set(feedback, "potionParticles", null);
            ConfigurePotion();
            Spawn(coin, Vector3.zero);
            Spawn(potion, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(wallet.Balance, Is.EqualTo(7));
            Assert.That(drops.Count, Is.Zero);
            Assert.That(coins.particleCount + potions.particleCount, Is.Zero);
            feedback.ResetForNewRun();
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void Feedback_NonpositiveCountDoesNotEmitOrBlockPayment(int count)
        {
            var feedback = CreateFeedback(out var coins, out _);
            Set(feedback, "particlesPerCollection", count);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.Zero);
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [TestCase(ParticleSystemSimulationSpace.Local)]
        [TestCase(ParticleSystemSimulationSpace.Custom)]
        public void Feedback_UnsupportedSpaceIsSkippedWithoutMutatingConfiguration(
            ParticleSystemSimulationSpace space)
        {
            CreateFeedback(out var coins, out _);
            var main = coins.main;
            main.simulationSpace = space;
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.Zero);
            Assert.That(coins.main.simulationSpace, Is.EqualTo(space));
            Assert.That(wallet.Balance, Is.EqualTo(7));
        }

        [Test]
        public void Feedback_InactiveEmitterIsSkipped_AndCapacityIsRespected()
        {
            CreateFeedback(out var coins, out _);
            coins.gameObject.SetActive(false);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.Zero);
            coins.gameObject.SetActive(true);
            var main = coins.main;
            main.maxParticles = 3;
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.EqualTo(3));
        }

        [Test]
        public void Feedback_ChangedSourceRequiresReenable_ThenOldSourceIsIgnored()
        {
            var feedback = CreateFeedback(out var coins, out _);
            Set(feedback, "drops", null);
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.Zero);
            feedback.enabled = false;
            feedback.enabled = true;
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.Zero);
            feedback.enabled = false;
            Set(feedback, "drops", drops);
            feedback.enabled = true;
            Spawn(coin, Vector3.zero);
            collector.ProcessDrops(1f);
            Assert.That(coins.particleCount, Is.EqualTo(2));
        }

        private DropCollectionFeedback CreateFeedback(out ParticleSystem coins,
            out ParticleSystem potions)
        {
            coins = CreateFeedbackParticles();
            potions = CreateFeedbackParticles();
            var owner = Keep(new GameObject("Feedback"));
            owner.SetActive(false);
            var feedback = owner.AddComponent<DropCollectionFeedback>();
            Set(feedback, "drops", drops);
            Set(feedback, "coinParticles", coins);
            Set(feedback, "potionParticles", potions);
            Set(feedback, "particlesPerCollection", 2);
            owner.SetActive(true);
            return feedback;
        }

        private ParticleSystem CreateFeedbackParticles()
        {
            var particles = Keep(new GameObject("CollectionParticles")).AddComponent<ParticleSystem>();
            particles.transform.position = Vector3.one * 20f;
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            main.startLifetime = 10f;
            var emission = particles.emission;
            emission.enabled = false;
            return particles;
        }
    }
}
