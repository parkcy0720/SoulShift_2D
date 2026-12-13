using System;
using System.Reflection;
using NUnit.Framework;
using SoulShift.Skills.Automatic;
#if UNITY_EDITOR
using SoulShift.Combat;
using SoulShift.Skills;
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.TestTools;

namespace SoulShift.SkillsIntegration.Tests
{
    // Gameplay lives in Assembly-CSharp; a test asmdef cannot directly reference it.
    // Resolve the production components without introducing references into A/D assemblies.
    public sealed class PlayerAutoSkillSourceTests
    {
        private GameObject owner;
        private GameObject flowObject;
        private Component flow;
        private AutoSkillSource source;

        [SetUp] public void Setup()
        {
            flowObject = new GameObject("SkillSourceTestFlow");
            flow = flowObject.AddComponent(GameType("SoulShift.Core.GameFlow"));
            owner = new GameObject("SkillSourceTestPlayer");
            LogAssert.Expect(LogType.Error, "SkillSourceTestPlayer: PlayerMovement의 Move Action이 비어 있습니다.");
            source = (AutoSkillSource)owner.AddComponent(GameType("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            source.GetType().GetMethod("Configure").Invoke(source, new object[] { flow });
        }

        [TearDown] public void Teardown()
        {
            UnityEngine.Object.DestroyImmediate(owner);
            UnityEngine.Object.DestroyImmediate(flowObject);
            Time.timeScale = 1f;
        }

        [Test] public void SoulCanCastOnlyDuringPlayAndPositiveTimeScale()
        {
            Assert.IsFalse(source.CanSimulate);
            InvokeFlow("StartGame");
            Assert.IsTrue(source.CanSimulate, "Soul is a valid casting form.");
            Time.timeScale = 0f;
            Assert.IsFalse(source.CanSimulate);
            Time.timeScale = 1f;
            InvokeFlow("GameOver");
            Assert.IsFalse(source.CanSimulate);
        }

        [Test] public void DisabledSourceStillReceivesNewRunResetExactlyOnce()
        {
            var resets = 0;
            source.ResetRequested += () => resets++;
            source.enabled = false;
            InvokeFlow("StartGame");
            Assert.AreEqual(1, resets);
            source.enabled = true;
            Assert.AreEqual(1, resets);
            InvokeFlow("GameOver");
            InvokeFlow("StartGame");
            Assert.AreEqual(2, resets);
        }

        [Test] public void PauseResumeDoesNotResetRuntime()
        {
            InvokeFlow("StartGame");
            var resets = 0;
            source.ResetRequested += () => resets++;
            InvokeFlow("Pause");
            Assert.IsFalse(source.CanSimulate);
            InvokeFlow("Resume");
            Assert.IsTrue(source.CanSimulate);
            Assert.AreEqual(0, resets);
        }

        [Test] public void UnwiredOrDisabledPlayerCannotSimulate()
        {
            InvokeFlow("StartGame");
            var player = (Behaviour)owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            player.enabled = false;
            Assert.IsFalse(source.CanSimulate);
            player.enabled = true;
            source.GetType().GetMethod("Configure").Invoke(source, new object[] { null });
            Assert.IsFalse(source.CanSimulate);
        }

        [Test] public void BodyChangesAndSoulReturnKeepSourceRunningWithoutNewRunReset()
        {
            InvokeFlow("StartGame");
            var resets = 0;
            source.ResetRequested += () => resets++;
            var body = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            try
            {
                var player = owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
                var enter = player.GetType().GetMethod("EnterBody");
                Assert.IsTrue((bool)enter.Invoke(player, new object[] { body }));
                Assert.IsTrue(source.CanSimulate);
                Assert.IsTrue((bool)enter.Invoke(player, new object[] { body }));
                var reason = Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Voluntary");
                Assert.IsTrue((bool)player.GetType().GetMethod("LeaveBody").Invoke(player, new[] { reason }));
                Assert.IsTrue(source.CanSimulate);
                Assert.AreEqual(0, resets);
            }
            finally { UnityEngine.Object.DestroyImmediate(body); }
        }

#if UNITY_EDITOR
        [TestCase(true)]
        [TestCase(false)]
        public void DeadFootstepsEndsAtBodyChangeWithoutResettingCooldown(bool directPossession)
        {
            InvokeFlow("StartGame");
            var player = owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
            var enter = player.GetType().GetMethod("EnterBody");
            var golem = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset");
            var warrior = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset");
            Assert.That(enter.Invoke(player, new object[] { golem }), Is.True);

            var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>(
                "Assets/_Project/Scripts/Skills/Automatic/Characters/Assassin/Skill_Assassin_DeadFootsteps.asset");
            var inventory = owner.AddComponent<SkillInventory>();
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            var skill = owner.AddComponent<AssassinDeadFootstepsSkill>();
            skill.Configure(inventory, source, definition);
            skill.SetTargetLayers(LayerMask.GetMask("Enemy"));

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Warrior.prefab");
            var enemy = UnityEngine.Object.Instantiate(prefab, new Vector3(3f, 0f), Quaternion.identity);
            try
            {
                var chaseBlock = enemy.GetComponent<IEnemyChaseBlock>();
                Assert.That(chaseBlock, Is.Not.Null);
                Physics2D.SyncTransforms();
                skill.Step(15f);
                skill.Step(.5f);
                Assert.That(skill.IsActive, Is.True);
                Assert.That(chaseBlock.IsChaseBlocked, Is.True);

                if (directPossession)
                {
                    Assert.That(enter.Invoke(player, new object[] { warrior }), Is.True);
                }
                else
                {
                    var reason = Enum.Parse(GameType("SoulShift.Player.BodyLeaveReason"), "Voluntary");
                    Assert.That(player.GetType().GetMethod("LeaveBody").Invoke(player, new[] { reason }), Is.True);
                }

                Assert.That(skill.IsActive, Is.False);
                Assert.That(skill.BlockedCount, Is.Zero);
                Assert.That(chaseBlock.IsChaseBlocked, Is.False);

                skill.Step(14.5f);
                Assert.That(skill.IsActive, Is.True, "The cooldown continues from before the change.");
                Assert.That(chaseBlock.IsChaseBlocked, Is.True);
            }
            finally
            {
                skill.ResetRuntime();
                UnityEngine.Object.DestroyImmediate(enemy);
            }
        }
#endif

        [Test] public void DeadBodyReturnsToSoulAndKeepsCasting()
        {
            InvokeFlow("StartGame");
            var body = ScriptableObject.CreateInstance(GameType("SoulShift.Player.BodyDefinition"));
            try
            {
                var player = owner.GetComponent(GameType("SoulShift.Player.PlayerStateController"));
                Assert.IsTrue((bool)player.GetType().GetMethod("EnterBody").Invoke(player, new object[] { body }));
                Assert.IsTrue(source.CanSimulate);
                Assert.IsTrue((bool)player.GetType().GetMethod("TakeDamage", new[] { typeof(float) }).Invoke(player, new object[] { 100000f }));
                Assert.AreEqual("Soul", player.GetType().GetProperty("Form").GetValue(player).ToString());
                Assert.IsTrue(source.CanSimulate, "HP 0 뒤 영혼은 스킬을 계속 쓴다(#620).");
            }
            finally { UnityEngine.Object.DestroyImmediate(body); }
        }

        [Test] public void PlayableAreaReadsSameSceneMapBoundsAndTracksMapOffset()
        {
            var map = new GameObject("SkillSourceTestMap");
            try
            {
                var bounds = map.AddComponent(GameType("SoulShift.Core.MapBounds"));
                bounds.GetType().GetMethod("Configure").Invoke(bounds,
                    new object[] { new Rect(-10, -10, 20, 20), new Rect(-5, -5, 10, 10) });
                map.transform.position = new Vector3(15000, 15000, 0);
                Assert.IsTrue(source.TryGetPlayableArea(out var area));
                Assert.AreEqual(new Rect(14995, 14995, 10, 10), area);
                using (var runner = new SkillProjectileRunner(source.transform, 1))
                {
                    runner.Launch(new Vector2(15004, 15000), Vector2.right, 10, 5, 6, 0.2f, 0);
                    runner.Step(0.4f);
                    Assert.AreEqual(0, runner.ActiveCount);
                }
                map.transform.position += Vector3.right;
                Assert.IsTrue(source.TryGetPlayableArea(out area));
                Assert.AreEqual(14996, area.xMin);
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }

        [Test] public void MissingMapLookup_IsCachedUntilRefreshOrNewRun()
        {
            Assert.IsFalse(source.TryGetPlayableArea(out _));
            var map = new GameObject("Late map");
            try
            {
                map.AddComponent(GameType("SoulShift.Core.MapBounds"));
                Assert.IsFalse(source.TryGetPlayableArea(out _), "Cache a failed search too.");
                source.GetType().GetMethod("RefreshMapBounds").Invoke(source, null);
                Assert.IsTrue(source.TryGetPlayableArea(out _));
                UnityEngine.Object.DestroyImmediate(map);
                Assert.IsFalse(source.TryGetPlayableArea(out _));
                map = new GameObject("New-run map");
                map.AddComponent(GameType("SoulShift.Core.MapBounds"));
                Assert.IsFalse(source.TryGetPlayableArea(out _));
                InvokeFlow("StartGame");
                Assert.IsTrue(source.TryGetPlayableArea(out _), "A new run must invalidate cached misses.");
            }
            finally { UnityEngine.Object.DestroyImmediate(map); }
        }

        private static Type GameType(string name)
        {
            var type = Type.GetType(name + ", Assembly-CSharp");
            Assert.IsNotNull(type, name);
            return type;
        }
        private void InvokeFlow(string method)
        {
            var target = flow.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public,
                null, Type.EmptyTypes, null);
            Assert.IsNotNull(target);
            Assert.IsTrue((bool)target.Invoke(flow, null));
        }
    }
}
