using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.Skills.Tests
{
    public sealed class SkillSelectionCoinLifecycleTests
    {
        private GameObject owner;
        private SkillDefinition skill;
        private BodySkillCandidateCatalog catalog;
        private SkillSelectionSession session;
        private SkillInventory inventory;
        private CoinWallet wallet;

        [SetUp]
        public void SetUp()
        {
            owner = new GameObject("Coin selection lifecycle");
            inventory = owner.AddComponent<SkillInventory>();
            wallet = owner.AddComponent<CoinWallet>();
            skill = ScriptableObject.CreateInstance<SkillDefinition>();
            Set(skill, "id", "max");
            var entry = new BodySkillCandidates();
            Set(entry, "bodyId", "knight");
            Set(entry, "candidates", new[] { skill });
            catalog = ScriptableObject.CreateInstance<BodySkillCandidateCatalog>();
            Set(catalog, "bodies", new[] { entry });
            inventory.TryStore(skill, SkillDefinition.MaxLevel, out _);
            session = new SkillSelectionSession(inventory);
            Assert.That(session.TryBegin("knight", catalog), Is.True);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            session.Dispose();
            Object.Destroy(owner);
            Object.Destroy(skill);
            Object.Destroy(catalog);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RepeatedClickOnLaterFrame_DoesNotPayAgain()
        {
            var id = session.SessionId;
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.True);
            yield return null;
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.False);
            Assert.That(wallet.Balance, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator DisableAndReactivate_PreservesOfferAndBalance()
        {
            var id = session.SessionId;
            owner.SetActive(false);
            yield return null;
            owner.SetActive(true);
            Assert.That(session.SessionId, Is.EqualTo(id));
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.True);
            yield return null;
            Assert.That(wallet.Balance, Is.EqualTo(100));
            Assert.That(session.State, Is.EqualTo(SkillSelectionState.Completed));
        }

        [UnityTest]
        public IEnumerator DestroyedWalletOnNextFrame_PreservesOfferForAnotherWallet()
        {
            Object.Destroy(wallet);
            yield return null;
            Assert.That(session.TrySelectCoinReward(session.SessionId, wallet), Is.False);
            Assert.That(session.HasCoinReward, Is.True);
            wallet = owner.AddComponent<CoinWallet>();
            Assert.That(session.TrySelectCoinReward(session.SessionId, wallet), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(100));
        }

        [UnityTest]
        public IEnumerator NewRunOnNextFrame_RejectsPreviousClick()
        {
            var id = session.SessionId;
            yield return null;
            session.TryResetForNewRun();
            wallet.ResetForNewRun();
            Assert.That(session.TrySelectCoinReward(id, wallet), Is.False);
            Assert.That(wallet.Balance, Is.Zero);
            Assert.That(inventory.Count, Is.Zero);
        }

        private static void Set(object target, string field, object value)
        {
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(target, value);
        }
    }
}
