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
    /// <summary>#299: 실제 Player 프리팹으로 구르기 속도·기절 중 정지·직접 빙의 해제를 확인한다.</summary>
    public sealed class PlayerBoulderRampageIntegrationTests
    {
        private GameObject flowObject, player;
        private Component flow, state, movement, status;
        private AutoSkillSource source;
        private GolemBoulderRampageSkill rampage;
        private SkillInventory inventory;

        private static Type TypeOf(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethods()
            .Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(target, args);
        private static T Get<T>(object target, string property) => (T)target.GetType().GetProperty(property).GetValue(target);

        [SetUp] public void SetUp()
        {
            Time.timeScale = 1;
            flowObject = new GameObject("Rampage flow"); flow = flowObject.AddComponent(TypeOf("SoulShift.Core.GameFlow")); Call(flow, "StartGame");
            player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player/Player.prefab"));
            state = player.GetComponent(TypeOf("SoulShift.Player.PlayerStateController"));
            movement = player.GetComponent(TypeOf("SoulShift.Player.PlayerMovement"));
            status = player.GetComponent(TypeOf("SoulShift.Player.PlayerStatusEffects"));
            Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Golem.asset"));
            source = (AutoSkillSource)player.GetComponent(TypeOf("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            if (source == null) source = (AutoSkillSource)player.AddComponent(TypeOf("SoulShift.SkillsIntegration.PlayerAutoSkillSource"));
            Call(source, "Configure", flow);
            inventory = player.AddComponent<SkillInventory>();
            var definition = AssetDatabase.LoadAssetAtPath<SkillDefinition>("Assets/_Project/Scripts/Skills/Automatic/Characters/Golem/Skill_Golem_BoulderRampage.asset");
            Assert.That(inventory.TryStore(definition, 10, out _), Is.True);
            rampage = player.AddComponent<GolemBoulderRampageSkill>();
            rampage.Configure(inventory, source, definition);
        }

        [TearDown] public void TearDown()
        {
            Time.timeScale = 1;
            if (player != null) Object.DestroyImmediate(player);
            if (flowObject != null) Object.DestroyImmediate(flowObject);
        }

        [Test] public void RollUsesCurrentBodySpeedTimesMultiplierAndStunStopsMovementOnly()
        {
            var bodySpeed = Get<float>(movement, "MoveSpeed");
            rampage.Step(30f);
            Assert.That(Get<bool>(movement, "IsRolling"), Is.True);
            Assert.That(Get<Vector2>(movement, "DesiredVelocity").magnitude, Is.EqualTo(bodySpeed * 3f).Within(.01f));
            Call(status, "ApplyStun", 1f);
            Assert.That(Get<Vector2>(movement, "DesiredVelocity"), Is.EqualTo(Vector2.zero));
            rampage.Step(1f);
            Assert.That(rampage.RollRemaining, Is.EqualTo(2f).Within(.001f), "기절 중에도 지속시간은 흐른다");
            Assert.That(Get<bool>(movement, "IsRolling"), Is.True, "기절이 풀리면 남은 시간 동안 다시 구른다");
            rampage.Step(2f);
            Assert.That(Get<bool>(movement, "IsRolling"), Is.False);
        }

        [Test] public void DirectPossessionAndInventoryResetEndRoll()
        {
            rampage.Step(30f);
            Call(state, "EnterBody", AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Data/Enemies/Body_Warrior.asset"));
            Assert.That(Get<bool>(movement, "IsRolling"), Is.False);
            rampage.Step(30f);
            inventory.ResetInventory();
            Assert.That(Get<bool>(movement, "IsRolling"), Is.False);
        }
    }
}
#endif
