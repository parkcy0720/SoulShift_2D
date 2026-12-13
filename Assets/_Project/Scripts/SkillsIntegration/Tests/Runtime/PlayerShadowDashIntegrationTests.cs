#if UNITY_EDITOR
using System;
using System.Linq;
using NUnit.Framework;
using SoulShift.Skills;
using SoulShift.Skills.Automatic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SoulShift.SkillsIntegration.Tests
{
    /// <summary>#297: 실제 Player 프리팹·PlayerAutoSkillSource로 질주의 속도·통과·직접 빙의 해제를 확인한다.</summary>
    public sealed class PlayerShadowDashIntegrationTests
    {
        private GameObject flowObject, player;
        private Component flow, state, movement, collision;
        private AutoSkillSource source;
        private AssassinShadowDashSkill dash;
        private SkillInventory inventory;
        private SkillDefinition definition;

        private static Type TypeOf(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods()
            .Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static T Get<T>(object target, string property) => (T)target.GetType().GetProperty(property).GetValue(target);

        private Component Visual => player.GetComponent(TypeOf("SoulShift.Player.PlayerShadowDashVisual"));

        [SetUp] public void SetUp()
        {
            Time.timeScale = 1;
            flowObject = new GameObject("Dash flow"); flow = flowObject.AddComponent(TypeOf("SoulShift.Core.GameFlow")); Call(flow, "StartGame");
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            state = player.GetComponent(TypeOf("SoulShift.Player.PlayerStateController"));
            movement = player.GetComponent(TypeOf("SoulShift.Player.PlayerMovement"));
            collision = player.GetComponent(TypeOf("SoulShift.Player.PlayerCollisionByForm"));
            Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Assassin.asset"));
            source = (AutoSkillSource)player.GetComponent(TypeOf("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            if (source == null) source = (AutoSkillSource)player.AddComponent(TypeOf("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            Call(source, "Configure", flow);
            inventory = player.AddComponent<SkillInventory>();
            definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>("Assets/_Project/Scripts/Skills/Automatic/Characters/Assassin/Skill_Assassin_ShadowDash.asset");
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            dash = player.AddComponent<AssassinShadowDashSkill>();
            dash.Configure(inventory, source, definition);
        }

        [TearDown] public void TearDown()
        {
            Time.timeScale = 1;
            if (player != null) Object.DestroyImmediate(player);
            if (flowObject != null) Object.DestroyImmediate(flowObject);
        }

        [Test] public void DashRaisesSpeedAndPassesEnemiesThenRestoresOnExpiry()
        {
            var enemyMask = LayerMask.GetMask("Enemy");
            var collider = player.GetComponent<Collider2D>();
            dash.Step(15f);
            Assert.That(dash.IsDashing, Is.True);
            Assert.That(Visual, Is.Not.Null);
            Assert.That(Get<int>(Visual, "ActiveSpriteCount"), Is.GreaterThan(0));
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1.6f).Within(.001f));
            Assert.That(collider.excludeLayers.value & enemyMask, Is.EqualTo(enemyMask));
            dash.Step(3f);
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(Get<bool>(Visual, "IsPlaying"), Is.False);
            Assert.That(Get<int>(Visual, "ActiveSpriteCount"), Is.Zero);
            Assert.That(collider.excludeLayers.value & enemyMask, Is.EqualTo(0));
        }

        [Test] public void DirectPossessionEndsDashImmediately()
        {
            dash.Step(15f);
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.GreaterThan(1f));
            Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset"));
            Assert.That(dash.IsDashing, Is.False);
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(Get<bool>(Visual, "IsPlaying"), Is.False);
            Assert.That(Get<int>(Visual, "ActiveSpriteCount"), Is.Zero);
            Assert.That(Get<bool>(collision, "IsPassingEnemiesBySkill"), Is.False);
        }

        [Test] public void InventoryResetClearsMovementState()
        {
            dash.Step(15f);
            inventory.ResetInventory();
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(Get<bool>(Visual, "IsPlaying"), Is.False);
            Assert.That(Get<int>(Visual, "ActiveSpriteCount"), Is.Zero);
            Assert.That(Get<bool>(collision, "IsPassingEnemiesBySkill"), Is.False);
        }

        [Test] public void DashUsesOriginalRedSpriteAndReusesBoundedRendererPool()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/SkillVfx/Assassin_ShadowDash/Assassin_ShadowDash_v1.png");
            Assert.That(sprite, Is.Not.Null);
            for (var cycle = 0; cycle < 6; cycle++)
            {
                dash.Step(15f);
                Assert.That(Visual, Is.Not.Null);
                for (var i = 0; i < 16; i++)
                {
                    player.transform.position += Vector3.right * 0.1f;
                    Call(Visual, "StepVisual", 0.06f);
                }
                var renderers = player.GetComponentsInChildren<SpriteRenderer>(true)
                    .Where(r => r.name.StartsWith("ShadowDashTrail_", StringComparison.Ordinal)).ToArray();
                Assert.That(renderers.Length, Is.EqualTo(8));
                Assert.That(renderers.Any(r => r.enabled && r.sprite == sprite), Is.True);
                Assert.That(renderers.All(r => r.GetComponent<Collider2D>() == null), Is.True);
                dash.ResetRuntime();
                Assert.That(Get<int>(Visual, "ActiveSpriteCount"), Is.Zero);
            }
        }

        [Test] public void DashTrailFreezesOnPauseAndClearsWhenSkillIsDisabled()
        {
            dash.Step(15f);
            var renderer = player.GetComponentsInChildren<SpriteRenderer>(true)
                .Single(r => r.name.StartsWith("ShadowDashTrail_", StringComparison.Ordinal) && r.enabled);
            var alpha = renderer.color.a;
            Time.timeScale = 0f;
            Call(Visual, "StepVisual", 1f);
            Assert.That(renderer.color.a, Is.EqualTo(alpha));
            Assert.That(renderer.enabled, Is.True);
            dash.enabled = false;
            Assert.That(Get<int>(Visual, "ActiveSpriteCount"), Is.Zero);
            Assert.That(Get<bool>(Visual, "IsPlaying"), Is.False);
        }
    }
}
#endif
