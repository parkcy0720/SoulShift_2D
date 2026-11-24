#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Combat;
using SoulShift.ShopShield;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests.Debuff
{
    public sealed class InputReversalIndicatorTests
    {
        private GameObject player, flow;
        private Component state, indicator;
        private float now;

        [UnitySetUp]
        public IEnumerator Prepare()
        {
            Time.timeScale = 1f;
            PlayerInputReversal.ResetAllForTests();
            flow = new GameObject("Reversal Indicator Flow");
            Call(flow.AddComponent(TypeOf("SoulShift.Core.GameFlow")), "StartGame");
            MakePlayer();
            yield return null;
            PlayerInputReversal.Clock = () => now;
            now = 10f;
        }

        private void MakePlayer()
        {
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            state = player.GetComponent(TypeOf("SoulShift.Player.PlayerStateController"));
            indicator = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusIndicator"));
            Call(state, "EnterBody", Body("Mage"));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = 1f;
            Object.Destroy(player);
            Object.Destroy(flow);
            yield return null;
            PlayerInputReversal.ResetAllForTests();
        }

        [UnityTest]
        public IEnumerator ActualThreeSecondStateControlsMarkerAndClearHidesIt()
        {
            Assert.That(PlayerInputReversal.TryApply(3f), Is.True);
            yield return null;
            Assert.That(Shown, Is.True);
            now += 2.99f;
            yield return null;
            Assert.That(Shown, Is.True);
            now += .02f;
            yield return null;
            Assert.That(Shown, Is.False);
            PlayerInputReversal.TryApply(3f);
            yield return null;
            PlayerInputReversal.Clear();
            yield return null;
            Assert.That(Shown, Is.False);
        }

        [UnityTest]
        public IEnumerator BodySwapSoulExitAndNewPlayerObjectKeepRemainingTimeAndIndicator()
        {
            PlayerInputReversal.TryApply(3f);
            yield return null;
            float remaining = PlayerInputReversal.Remaining;
            Call(state, "EnterBody", Body("Golem"));
            yield return null;
            Assert.That(Shown, Is.True);
            Call(state, "EnterSoul");
            yield return null;
            Assert.That(Shown, Is.True);
            Assert.That(PlayerInputReversal.Remaining, Is.EqualTo(remaining));
            Object.Destroy(player);
            yield return null;
            MakePlayer();
            yield return null;
            Assert.That(Shown, Is.True);
            Assert.That(PlayerInputReversal.Remaining, Is.EqualTo(remaining));
        }

        [UnityTest]
        public IEnumerator RealShopShieldClearsMarkerAndBlocksNewReversal()
        {
            PlayerInputReversal.TryApply(3f);
            yield return null;
            Assert.That(Shown, Is.True);
            var shield = player.GetComponent<ShopShieldEffect>();
            if (shield == null) shield = player.AddComponent<ShopShieldEffect>();
            shield.Bind((IPlayerShieldHost)state);
            Assert.That(shield.Use(), Is.True);
            yield return null;
            Assert.That(Shown, Is.False);
            Assert.That(PlayerInputReversal.IsActive, Is.False);
            Assert.That(PlayerInputReversal.TryApply(3f), Is.False);
        }

        [UnityTest]
        public IEnumerator GameOverClearAndNewRunHideMarkerThroughExistingRunBinding()
        {
            var gameFlow = flow.GetComponent(TypeOf("SoulShift.Core.GameFlow"));
            foreach (string end in new[] { "GameOver", "Clear" })
            {
                PlayerInputReversal.TryApply(3f);
                yield return null;
                Assert.That(Shown, Is.True);
                Call(gameFlow, end);
                yield return null;
                Assert.That(Shown, Is.False);
                Assert.That(PlayerInputReversal.IsActive, Is.False);
                Call(gameFlow, "StartGame");
                yield return null;
            }
            PlayerInputReversal.TryApply(3f);
            Call(gameFlow, "BackToStart");
            Call(gameFlow, "StartGame");
            yield return null;
            Assert.That(Shown, Is.False);
            Assert.That(PlayerInputReversal.IsActive, Is.False);
        }

        [UnityTest]
        public IEnumerator PauseFreezesTimerAndAnimationAndStunDoesNotOverlap()
        {
            PlayerInputReversal.Clock = null;
            PlayerInputReversal.TryApply(3f);
            yield return new WaitForSeconds(.18f);
            Time.timeScale = 0f;
            yield return null;
            var animator = player.transform.Find("StatusInputReversal").GetComponent<Animator>();
            float remaining = PlayerInputReversal.Remaining;
            float animation = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(animator.speed, Is.Zero);
            Assert.That(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, Is.EqualTo(animation).Within(.001f));
            Assert.That(PlayerInputReversal.Remaining, Is.EqualTo(remaining).Within(.001f));
            Time.timeScale = 1f;
            var status = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusEffects"));
            Call(status, "ApplyStun", 5f);
            yield return null;
            var marker = animator.GetComponent<SpriteRenderer>();
            var stun = player.transform.Find("StatusStun").GetComponentInChildren<SpriteRenderer>();
            Assert.That(marker.bounds.Intersects(stun.bounds), Is.False);
            yield return new WaitForSeconds(.18f);
            Assert.That(animator.speed, Is.EqualTo(1f));
            Assert.That(PlayerInputReversal.Remaining, Is.LessThan(remaining));
        }

        private bool Shown => (bool)indicator.GetType().GetProperty("IsReversalShown").GetValue(indicator);
        private static Type TypeOf(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static Object Body(string name) => AssetDatabase.LoadMainAssetAtPath("Assets/_Project/Data/Enemies/Body_" + name + ".asset");
        private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Invoke(owner, args);
    }
}
#endif
