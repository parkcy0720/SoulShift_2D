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
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1.6f).Within(.001f));
            Assert.That(collider.excludeLayers.value & enemyMask, Is.EqualTo(enemyMask));
            dash.Step(3f);
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(collider.excludeLayers.value & enemyMask, Is.EqualTo(0));
        }

        [Test] public void DirectPossessionEndsDashImmediately()
        {
            dash.Step(15f);
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.GreaterThan(1f));
            Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset"));
            Assert.That(dash.IsDashing, Is.False);
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(Get<bool>(collision, "IsPassingEnemiesBySkill"), Is.False);
        }

        [Test] public void InventoryResetClearsMovementState()
        {
            dash.Step(15f);
            inventory.ResetInventory();
            Assert.That(Get<float>(movement, "SkillSpeedMultiplier"), Is.EqualTo(1f));
            Assert.That(Get<bool>(collision, "IsPassingEnemiesBySkill"), Is.False);
        }
    }
}
#endif
