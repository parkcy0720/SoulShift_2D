#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace SoulShift.Player.Tests
{
    public sealed class PossessionSequencePlayModeTests
    {
        private const string PlayerPrefab = "Assets/_Project/Prefabs/Player/Player.prefab";
        private const string CorpsePrefab = "Assets/_Project/Prefabs/Player/PlayerTestCorpse.prefab";
        private GameObject player, corpse, flow, enemy, view;
        private float priorScale;

        [SetUp]
        public void SetUp()
        {
            priorScale = Time.timeScale;
            flow = new GameObject("Possession Test Flow");
            Call(flow.AddComponent(GameType("SoulShift.Core.GameFlow")), "StartGame");
            var setup = new GameObject("Possession Test Setup");
            setup.SetActive(false);
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab), setup.transform);
            var binding = player.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerSkillSelectionBinding"));
            var catalog = AssetDatabase.LoadMainAssetAtPath(
                "Assets/_Project/Scripts/Skills/Automatic/Characters/BodySkillCandidates_All.asset");
            binding.GetType().GetField("catalog", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(binding, catalog);
            player.transform.position = new Vector3(50f, 50f);
            player.transform.SetParent(null);
            Object.DestroyImmediate(setup);
            view = new GameObject("Possession Test Camera");
            view.tag = "MainCamera";
            view.transform.position = player.transform.position + Vector3.back * 10f;
            view.AddComponent<Camera>().orthographic = true;
        }

        [TearDown]
        public void TearDown()
        {
            if (view != null) Object.DestroyImmediate(view);
            if (enemy != null) Object.DestroyImmediate(enemy);
            if (corpse != null) Object.DestroyImmediate(corpse);
            if (player != null) Object.DestroyImmediate(player);
            if (flow != null) Object.DestroyImmediate(flow);
            Time.timeScale = priorScale;
        }

        [UnityTest]
        public IEnumerator DirectPossessionHoldsSpiritAndWaitsForRiseBeforeSkillSelection()
        {
            var start = player.transform.position;
            var destination = start + Vector3.right * 1.5f;
            var state = PlayerComponent("SoulShift.Player.PlayerStateController");
            Call(state, "EnterBody", Body("Mage"));
            yield return null;

            var effect = PlayerComponent("SoulShift.Player.PossessionEffect");
            // Stretch only the hold for this integration check so frame rate cannot skip the sampling window.
            var hold = effect.GetType().GetField("hoverSeconds", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(hold.GetValue(effect), Is.EqualTo(0.15f));
            hold.SetValue(effect, 0.45f);
            var possession = PlayerComponent("SoulShift.Player.PossessionSystem");
            var binding = PlayerComponent("SoulShift.SkillsIntegration.PlayerSkillSelectionBinding");
            var session = Property(binding, "Session");
            StartPossession(destination);
            Assert.That(Property(effect, "IsPlaying"), Is.True);
            Assert.That(Property(state, "IsInvincible"), Is.True);
            Assert.That(Call(possession, "HandleInteract"), Is.False, "E must not interrupt the sequence.");
            Assert.That(Property(session, "BodyId"), Is.Not.EqualTo("knight"));
            Assert.That(player.transform.position.x, Is.EqualTo(start.x).Within(0.01f));

            yield return new WaitForSeconds(0.48f);
            var soul = player.transform.Find("PossessionSpirit");
            var sprite = soul.GetComponent<SpriteRenderer>();
            Assert.That(sprite.enabled, Is.True);
            var atmosphere = player.transform.Find("PossessionAtmosphere").GetComponent<SpriteRenderer>();
            Assert.That(atmosphere.enabled, Is.True);
            Assert.That(atmosphere.sharedMaterial.shader.name, Is.EqualTo("SoulShift/Player/PossessionAtmosphere"));
            Assert.That(atmosphere.sharedMaterial.GetVector("_Intensity").x, Is.GreaterThan(0f));
            Assert.That(sprite.sprite.name, Does.StartWith("soul_walk_8dir"));
            var peak = soul.position;
            yield return new WaitForSeconds(0.09f);
            Assert.That(Vector3.Distance(soul.position, peak), Is.LessThan(0.01f));
            Assert.That(player.transform.position.x, Is.EqualTo(start.x).Within(0.01f));
            Assert.That(Property(session, "BodyId"), Is.Not.EqualTo("knight"));

            float deadline = Time.realtimeSinceStartup + 4f;
            while ((bool)Property(effect, "IsPlaying") && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Property(effect, "IsPlaying"), Is.False);
            Assert.That(player.transform.position.x, Is.EqualTo(destination.x).Within(0.02f));
            Assert.That(atmosphere.enabled, Is.False);
            Assert.That(Property(session, "BodyId"), Is.EqualTo("knight"));
            Assert.That(Property(state, "IsInvincible"), Is.False);
        }

        [UnityTest]
        public IEnumerator RunResetCancelsTransferAndDoesNotOpenSkillSelection()
        {
            var start = player.transform.position;
            StartPossession(start + Vector3.right * 1.5f);
            yield return new WaitForSeconds(0.17f);
            var state = PlayerComponent("SoulShift.Player.PlayerStateController");
            Call(state, "ResetForNewRun");
            yield return null;
            var effect = PlayerComponent("SoulShift.Player.PossessionEffect");
            var binding = PlayerComponent("SoulShift.SkillsIntegration.PlayerSkillSelectionBinding");
            Assert.That(Property(effect, "IsPlaying"), Is.False);
            Assert.That(player.GetComponent<SpriteRenderer>().enabled, Is.True);
            Assert.That(player.transform.Find("PossessionSpirit").GetComponent<SpriteRenderer>().enabled, Is.False);
            Assert.That(Property(Property(binding, "Session"), "BodyId"), Is.Not.EqualTo("knight"));
            Assert.That(player.transform.position.x, Is.EqualTo(start.x).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator ShadowKeepsMovingAtThirtyPercentAndRecoversWhenCancelled()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Mob_ShadowA.prefab");
            enemy = Object.Instantiate(prefab, player.transform.position + Vector3.left * 6f, Quaternion.identity);
            var lifecycle = enemy.GetComponent(Type.GetType("SoulShift.Enemies.EnemyLifecycle2D, SoulShift.Enemies", true));
            Call(lifecycle, "SetTarget", player.transform);
            var rb = enemy.GetComponent<Rigidbody2D>();
            var animator = enemy.GetComponentInChildren<Animator>();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            var normalSpeed = rb.linearVelocity.magnitude;
            var normalAnimationSpeed = animator.speed;
            Assert.That(normalSpeed, Is.GreaterThan(0.1f));

            StartPossession(player.transform.position + Vector3.right);
            yield return new WaitForSeconds(0.22f);
            yield return new WaitForFixedUpdate();
            Assert.That(rb.linearVelocity.magnitude, Is.EqualTo(normalSpeed * 0.30f).Within(0.03f));
            Assert.That(animator.speed, Is.EqualTo(normalAnimationSpeed * 0.30f).Within(0.01f));
            var brain = Property(lifecycle, "Brain");
            var attackDeadline = brain.GetType().GetField("nextAttackAt", BindingFlags.Instance | BindingFlags.NonPublic);
            // Move the mob into attack range. Its pending attack should still run on the slow clock.
            rb.position = player.transform.position - Vector3.right * 0.5f;
            Physics2D.SyncTransforms();
            float normalDeadline = Time.time + 0.15f;
            attackDeadline.SetValue(brain, normalDeadline);
            yield return new WaitForSeconds(0.24f);
            Assert.That(Property(brain, "State").ToString(), Is.EqualTo("Attacking"));
            Assert.That(animator.speed, Is.EqualTo(normalAnimationSpeed * 0.30f).Within(0.01f));
            Assert.That((float)attackDeadline.GetValue(brain), Is.InRange(Time.time, normalDeadline + 0.23f));

            enemy.transform.position = player.transform.position - Vector3.right * 6f;
            Physics2D.SyncTransforms();
            Call(PlayerComponent("SoulShift.Player.PlayerStateController"), "ResetForNewRun");
            Assert.That(Property(brain, "ActionTimeScale"), Is.EqualTo(1f));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(rb.linearVelocity.magnitude, Is.EqualTo(normalSpeed).Within(0.03f));
            Assert.That(animator.speed, Is.EqualTo(normalAnimationSpeed).Within(0.01f));
        }

        private void StartPossession(Vector3 position)
        {
            corpse = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CorpsePrefab), position, Quaternion.identity);
            Call(corpse.GetComponent(GameType("SoulShift.Player.PlayerTestCorpse")), "SetBody", Body("Warrior"));
            Physics2D.SyncTransforms();
            Assert.That(Call(PlayerComponent("SoulShift.Player.PossessionSystem"), "TryPossess"), Is.True);
        }

        private Component PlayerComponent(string name) => player.GetComponent(GameType(name));
        private static Type GameType(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static Object Body(string name) => AssetDatabase.LoadAssetAtPath<Object>("Assets/_Project/Data/Enemies/Body_" + name + ".asset");
        private static object Property(object owner, string name) => owner.GetType().GetProperty(name).GetValue(owner);
        private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name).Invoke(owner, args);
    }
}
#endif
